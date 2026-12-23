#requires -Version 7.0
param([switch]$AppOnly, [switch]$Test)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Path build,dist -Force | Out-Null
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$sdk = (dotnet --version).Trim()
$csc = Join-Path (Split-Path (Get-Command dotnet).Source) "sdk\$sdk\Roslyn\bincore\csc.dll"
$refs = @('mscorlib','System','System.Core','System.Xaml','System.Xml','System.Drawing','System.IO.Compression','System.Windows.Forms','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase') | ForEach-Object {"/r:$fx\$_.dll"}
function Invoke-Compiler {
    dotnet $csc /nologo /noconfig /nostdlib /langversion:latest /codepage:65001 /optimize+ /deterministic+ @refs @args
    if ($LASTEXITCODE) {throw "Compilation error"}
}
Invoke-Compiler /out:build/Art.exe src/Art.cs
& .\build\Art.exe
if ($LASTEXITCODE) {throw "Asset generation failed"}
Invoke-Compiler /target:winexe /win32manifest:src/app.manifest /win32icon:build/mark.ico /platform:x64 /out:dist/Wense.exe "/resource:src/Main.xaml,Main.xaml" "/resource:build/mark.png,mark.png" "/resource:build/sample.png,sample.png" src/Analysis.cs src/App.cs src/Reports.cs src/Checks.cs src/Charts.cs src/ChartWindow.cs src/ShareCharts.cs
if($Test){
    $folder = Join-Path 'build' ('checks-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $folder | Out-Null
    $log = Join-Path $folder 'errors.log'
    $process = Start-Process -FilePath (Resolve-Path 'dist/Wense.exe').Path -WindowStyle Hidden -Wait -PassThru -RedirectStandardError $log -ArgumentList "--self-test $folder build/sample.png"
    if($process.ExitCode -ne 0 -or !(Test-Path "$folder/passed.txt")){
        Get-Content $log
        throw "Self-test failed. See $folder"
    }
    Write-Host "Self-test passed. Output in $folder"
}
if($AppOnly){return}
if(!(Test-Path 'build/nsis/Bin/makensis.exe')){
    curl.exe -fLsS --max-time 90 https://github.com/electron-userland/electron-builder-binaries/releases/download/nsis-3.0.4.1/nsis-3.0.4.1.7z -o build/nsis.7z
    if($LASTEXITCODE){throw "NSIS download failed"}
    $digest=[Convert]::ToBase64String([System.Security.Cryptography.SHA512]::Create().ComputeHash([IO.File]::ReadAllBytes((Resolve-Path build/nsis.7z))))
    if($digest -cne 'VKMiizYdmNdJOWpRGz4trl4lD++BvYP2irAXpMilheUP0pc93iKlWAoP843Vlraj8YG19CVn0j+dCo/hURz9+Q=='){throw "Invalid NSIS package"}
    New-Item -ItemType Directory -Path build/nsis -Force | Out-Null
    tar.exe -xf build/nsis.7z -C build/nsis
    if($LASTEXITCODE){throw "NSIS extraction failed"}
}
& .\build\nsis\Bin\makensis.exe /V2 /INPUTCHARSET UTF8 setup.nsi
if($LASTEXITCODE){throw "NSIS compilation error"}
Get-ChildItem dist
