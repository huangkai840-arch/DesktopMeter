param([Parameter(Mandatory=$true)][string]$SourcePath,[string]$OutputPath='./coverage')
$ErrorActionPreference='Stop'
$hw=Join-Path $SourcePath 'LibreHardwareMonitorLib\Hardware'
$OutputPath=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
[void][IO.Directory]::CreateDirectory($OutputPath)
$dll=Join-Path $PSScriptRoot 'lib\LibreHardwareMonitorLib.dll'
if((Get-FileHash $dll).Hash -ne '6EBC194316536BA61AF5BE24508AD9FCBB2ECC685E716C12E787C79530F66BF0'){throw 'Unexpected LHM build'}
$lib=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
$identify=$lib.GetType('LibreHardwareMonitor.Hardware.Motherboard.Identification',$true).GetMethod('GetModel')
$makers=@{}
foreach($line in Get-Content "$hw\Motherboard\Model.cs"){
    if($line -cmatch '^    //\s*(.+?)\s*$'){$maker=$Matches[1]}
    elseif($line -cmatch '^    (\w+),'){$makers[$Matches[1]]=$maker}
}
$mapping=Get-Content -Raw "$hw\Motherboard\Identification.cs"
$mapping=$mapping.Substring($mapping.IndexOf('static Model GetModel('))
$rules=Get-Content -Raw "$hw\Motherboard\SuperIOHardware.cs"
$rules=[regex]::Replace($rules,'(?s)/\*.*?\*/|//[^\r\n]*','')
$names=[regex]::Matches($mapping,'name\.Equals\("([^"]+)"') | ForEach-Object {$_.Groups[1].Value} | Sort-Object -Unique
$identified=foreach($n in $names){
    $m=$identify.Invoke($null,[object[]]@([string]$n)).ToString()
    if($m -eq 'Unknown'){continue}
    if(!$makers.ContainsKey($m)){throw "Missing manufacturer $m"}
    [pscustomobject]@{Brand=$makers[$m];Name=$n;Key=$m;ExplicitSuperIO=[regex]::IsMatch($rules,'\bModel\.'+[regex]::Escape($m)+'\b')}
}
$groups=@($identified|Group-Object Key)
$boards=foreach($g in $groups){
    $a=$g.Group[0]
    [pscustomobject]@{Brand=$a.Brand;Model=($g.Group.Name -join ' / ');Key=$a.Key;ExplicitSuperIO=$a.ExplicitSuperIO}
}
$boards=$boards|Sort-Object Brand,Model
$boards|Export-Csv -LiteralPath "$OutputPath\boards.csv" -NoTypeInformation -Encoding UTF8
$boards|Group-Object Brand|Sort-Object Count -Descending |Select-Object Name,Count|Format-Table
"Tested strings: $($names.Count) / known: $($identified.Count) / distinct: $($boards.Count) / SuperIO: $(@($boards|Where-Object ExplicitSuperIO).Count) / enum: $($makers.Count)"
$unmatched=@($makers.Keys|Where-Object {$_ -notin $boards.Key}); "Unmatched enum: $($unmatched -join ', ')"
$intel=Get-Content -Raw "$hw\Cpu\IntelCpu.cs"
$start=$intel.IndexOf('switch (_family)')
$section=$intel.Substring($start,$intel.IndexOf('// set timeStampCounterMultiplier',$start)-$start)
$cpus=foreach($line in ($section -split '\r?\n')){
    if($line -match '^ {12}case (0x[0-9A-F]+):'){$family=$Matches[1];$models=@()}
    elseif($line -match '^ {20,24}case (0x[0-9A-F]+):'){$models+=$Matches[1]}
    elseif($line -match '_microArchitecture = MicroArchitecture\.(\w+);'){
        if($Matches[1] -ne 'Unknown'){
            foreach($model in $models){[pscustomobject]@{Brand='Intel';Family=$family;Model=$model;Path=$Matches[1]}}
        }
        $models=@()
    }
}
$amd=Get-Content -Raw "$hw\Cpu\CpuGroup.cs"
$fams=@()
$cpus+=foreach($line in ($amd -split '\r?\n')){
    if($line -match 'case (0x[0-9A-F]+):'){$fams+=$Matches[1]}
    if($line -match '^\s*_hardware.Add\(new (Amd\w+Cpu)\('){
        foreach($family in $fams){[pscustomobject]@{Brand='AMD';Family=$family;Model='*';Path=$Matches[1]}}
    }
    if($line -match '^\s*break;'){$fams=@()}
}
$cpus |Export-Csv -LiteralPath "$OutputPath\cpu.csv" -NoTypeInformation -Encoding UTF8
"Intel model IDs: $(@($cpus|Where-Object Brand -eq 'Intel').Count); Intel architecture cases: $(@($cpus|Where-Object Brand -eq 'Intel' |Group-Object Path).Count)"
"AMD family IDs: $((($cpus |Where-Object Brand -eq 'AMD').Family) -join ', ')"
$gpu=@('NvidiaGpu','AmdGpu','IntelDiscreteGpu','IntelIntegratedGpu')
foreach($gpuClass in $gpu){
    if(!$lib.GetType("LibreHardwareMonitor.Hardware.Gpu.$gpuClass")){throw "GPU type not found $gpuClass"}
}
"GPU implementations: $($gpu -join ', ')"
