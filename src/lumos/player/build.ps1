param(
    [string]$Cover = "",
    [switch]$Tests
)
$ErrorActionPreference = "Stop"
if ($Cover) { $Cover = (Resolve-Path -LiteralPath $Cover).Path }
Push-Location -LiteralPath $PSScriptRoot
try {
    $framework = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
    if (-not (Test-Path -LiteralPath $framework)) {
        $framework = Join-Path $env:SystemRoot 'Microsoft.NET\Framework\v4.0.30319'
    }
    $compiler = Join-Path $framework 'csc.exe'
    $refs = @('/nologo','/codepage:65001','/optimize+','/platform:anycpu','/warn:4','/r:Microsoft.CSharp.dll','/r:System.Xml.dll',
              "/r:$framework\WPF\PresentationCore.dll","/r:$framework\WPF\PresentationFramework.dll",
              "/r:$framework\WPF\WindowsBase.dll","/r:$framework\System.Xaml.dll")
    if ($Cover) { $refs += "/resource:$Cover,Lumos.cover" }
    $refs += '/resource:SafetyReel.bin,Lumos.reel'
    & $compiler /nologo /optimize+ /r:System.Drawing.dll /out:IconBuilder.exe IconBuilder.cs
    if ($LASTEXITCODE -ne 0) { throw 'Icon builder failed.' }
    & .\IconBuilder.exe
    if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed.' }
    $target = -join @([char]0x9b54, [char]0x6cd5, [char]0x5f00, [char]0x573a, '.exe')
    & $compiler @refs /target:winexe /win32manifest:app.manifest /win32icon:Lumos.ico "/out:$target" App.cs Login.cs Playback.cs LoginView.cs
    if ($LASTEXITCODE -ne 0) { throw 'Player build failed.' }
    Get-Item -LiteralPath $target | Select-Object Name, Length
    if ($Tests) {
        & $compiler @refs /target:exe /out:Tests.exe /main:Lumos.Tests Tests.cs Login.cs App.cs Playback.cs LoginView.cs
        if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
        & .\Tests.exe
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    }
} finally { Pop-Location }
