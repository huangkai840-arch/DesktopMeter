param([string]$Cache)
$ErrorActionPreference='Stop'
$dep=Join-Path $PSScriptRoot 'lib'
[void][IO.Directory]::CreateDirectory($dep)
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Restore-MeterLibrary([string]$name,[string]$version,[string]$folder,[string]$hash) {
    $file=Join-Path $dep "$name.dll"
    if((Test-Path -LiteralPath $file) -and (Get-FileHash -LiteralPath $file).Hash -eq $hash){return}
    $id=$name.ToLowerInvariant()
    $package="$id.$version.nupkg"
    if($Cache){$path=Join-Path $Cache $package}
    else{
        $path=Join-Path $dep $package
        Invoke-WebRequest -UseBasicParsing -Uri "https://api.nuget.org/v3-flatcontainer/$id/$version/$package" -OutFile $path
    }
    $archive=[IO.Compression.ZipFile]::OpenRead($path)
    try {
        $entry=$archive.GetEntry("$folder/$name.dll")
        $stream=$entry.Open()
        try {$actual=(Get-FileHash -InputStream $stream).Hash} finally {$stream.Dispose()}
        if($actual -ne $hash){throw "Unexpected hash for $name"}
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$file,$true)
    } finally {$archive.Dispose()}
}
Restore-MeterLibrary LibreHardwareMonitorLib 0.9.6 runtimes/win-x64/lib/net472 6EBC194316536BA61AF5BE24508AD9FCBB2ECC685E716C12E787C79530F66BF0
Restore-MeterLibrary System.Memory 4.6.3 lib/net462 D5E8E4866F9CFA66F7765660F84B210198893E55335487AFE5EBDA342C0E913D
Restore-MeterLibrary System.Buffers 4.6.1 lib/net462 2D78D770C9CB997199154AE8C018B9F1D1EFBC86729F7264DDE6DBAD2A12CAC3
Restore-MeterLibrary System.Numerics.Vectors 4.6.1 lib/net462 20C2FA81B8C70D651099D762954F285FD4F942E63B2D7217C145DAB8D4B2F4C9
Restore-MeterLibrary System.Runtime.CompilerServices.Unsafe 6.1.2 lib/net462 08CBD7278B66F1E68425A82D4B97181A4130D93E3DD91831407ABA7212CCDACF
