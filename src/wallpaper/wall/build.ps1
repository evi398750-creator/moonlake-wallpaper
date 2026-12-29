param([switch]$Tests)
$ErrorActionPreference="Stop"
Push-Location -LiteralPath $PSScriptRoot
try {
    $csc=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $csc /nologo /codepage:65001 /optimize+ /r:System.Drawing.dll /out:MoonIcon.exe MoonIcon.cs
    if($LASTEXITCODE -ne 0) { throw "Icon builder compile failed" }
    & .\MoonIcon.exe
    if($LASTEXITCODE -ne 0) { throw "Icon builder failed" }
    $out=-join @([char]0x6708,[char]0x591c,[char]0x58c1,[char]0x7eb8,'.exe')
    & $csc /nologo /codepage:65001 /optimize+ /target:winexe /platform:x64 /warn:4 /win32manifest:app.manifest /win32icon:Moon.ico "/out:$out" /r:System.Drawing.dll /r:System.Windows.Forms.dll Controller.cs Policy.cs Render.cs DesktopHost.cs Startup.cs Panel.cs
    if($LASTEXITCODE -ne 0) { throw "Player compile failed" }
    Get-Item -LiteralPath $out | Select-Object FullName,Length
    if($Tests) {
        & $csc /nologo /codepage:65001 /optimize+ /target:exe /platform:x64 /warn:4 /out:PolicyTests.exe Policy.cs PolicyTests.cs
        if($LASTEXITCODE -ne 0){ throw "Policy test compilation failed" }
        & .\PolicyTests.exe
        if($LASTEXITCODE -ne 0){ throw "Policy tests failed" }
        & $csc /nologo /codepage:65001 /optimize+ /target:exe /platform:x64 /warn:4 /main:Moonlake.RecoveryTests /out:RecoveryTests.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll Controller.cs Policy.cs Render.cs DesktopHost.cs Startup.cs Panel.cs RecoveryTests.cs
        if($LASTEXITCODE -ne 0){ throw "Recovery test compilation failed" }
        & .\RecoveryTests.exe
        if($LASTEXITCODE -ne 0){ throw "Recovery tests failed" }
    }
} finally { Pop-Location }
