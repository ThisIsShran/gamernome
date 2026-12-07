# Builds Gamernome.exe with the C# compiler that ships with Windows. No installs needed.
#   powershell -NoProfile -ExecutionPolicy Bypass -File Build.ps1             (run the tests, then build dist\Gamernome.exe)
#   powershell -NoProfile -ExecutionPolicy Bypass -File Build.ps1 -TestOnly   (run the tests only)
#   powershell -NoProfile -ExecutionPolicy Bypass -File Build.ps1 -Icon       (redraw logo\Gamernome.ico first)
param([switch]$TestOnly, [switch]$Icon)
$ErrorActionPreference = 'Stop'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $compilerPath)) { $compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
$speechPath = (Get-ChildItem -LiteralPath (Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\System.Speech') -Recurse -Filter System.Speech.dll -File | Select-Object -First 1).FullName
$src = Join-Path $PSScriptRoot 'src'
$logo = Join-Path $PSScriptRoot 'logo'
$build = Join-Path $PSScriptRoot 'build'
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $build, $dist | Out-Null

& $compilerPath /nologo /warnaserror /target:exe "/out:$build\Tests.exe" "$src\Core.cs" "$src\Tests.cs"
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& "$build\Tests.exe"
if ($LASTEXITCODE -ne 0) { throw 'Core tests failed.' }
if ($TestOnly) { return }

if ($Icon -or !(Test-Path "$logo\Gamernome.ico")) {
    & $compilerPath /nologo /warnaserror /target:exe "/out:$build\IconBuild.exe" /reference:System.Drawing.dll "$src\IconBuild.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Icon generator compilation failed.' }
    Push-Location $logo
    try { & "$build\IconBuild.exe"; if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed.' } } finally { Pop-Location }
}

$out = Join-Path $dist 'Gamernome.exe'
& $compilerPath /nologo /warnaserror /target:winexe /optimize+ "/win32icon:$logo\Gamernome.ico" "/out:$out" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/reference:$speechPath" "$src\Core.cs" "$src\Services.cs" "$src\App.cs"
if ($LASTEXITCODE -ne 0) { throw 'App compilation failed.' }
Write-Output "Built $out with installed Windows libraries only."
