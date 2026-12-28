param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $fx 'csc.exe'
    $options = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Xaml.dll',
        "/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll")
    $options += @('/r:System.Management.dll','/r:System.Runtime.Serialization.dll')
    $sources = @('Design.cs','Traffic.cs','Sensors.cs','Monitor.cs','NetworkMeter.cs','Widget.cs','Options.cs','Window.cs','Displays.cs','Start.cs',
        'SensorMap.cs','SensorSources.cs','SharedSensors.cs','SensorPanel.cs')
    & $compiler @options /out:MakeIcon.exe Design.cs MakeIcon.cs
    if ($LASTEXITCODE -ne 0) { throw "Icon compilation failed" }
    & .\MakeIcon.exe
    if ($LASTEXITCODE -ne 0) { throw "Icon generation failed" }
    & $compiler @options /target:winexe /win32manifest:Panel.manifest /win32icon:DesktopMeter.ico /out:DesktopMeter.exe @sources
    if ($LASTEXITCODE -ne 0) { throw "App compilation failed" }
    if ($Test) {
        & $compiler @options /target:exe /win32manifest:Panel.manifest /win32icon:DesktopMeter.ico /main:HardwarePanel.Tests /out:Tests.exe @sources MakeIcon.cs NetworkTests.cs DisplayTests.cs SensorTests.cs Tests.cs
        if ($LASTEXITCODE -ne 0) { throw "Test compilation failed" }
    }
} finally {
    Pop-Location
}
