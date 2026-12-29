$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
    $csc=Join-Path $fx 'csc.exe'
    $out=-join @([char]0x58c1,[char]0x7eb8,[char]0x5bf9,[char]0x6bd4,'.exe')
    $refs=@('/nologo','/codepage:65001','/platform:x64','/optimize+',"/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\WindowsBase.dll","/r:$fx\System.Xaml.dll")
    & $csc @refs /target:winexe /win32icon:Moon.ico /win32manifest:app.manifest "/out:$out" Picker.cs Apply.cs
    if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
    Get-Item -LiteralPath $out | Select-Object Name, Length
    if(Test-Path -LiteralPath Tests.cs){
        & $csc @refs /out:Tests.exe /main:LakePicker.Tests Tests.cs Apply.cs Picker.cs
        if($LASTEXITCODE -ne 0){throw 'Test build failed'}
        & .\Tests.exe
        if($LASTEXITCODE -ne 0){throw 'Tests failed'}
    }
} finally {Pop-Location}
