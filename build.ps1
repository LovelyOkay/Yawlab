#requires -Version 5.1
param([switch]$Test, [switch]$InputTest)
<#
  YawLab offline build.

  Why this build script exists:
  - The development machine has the .NET 8 SDK but no .NET Framework reference
    assemblies directory and no MSBuild / Visual Studio.
  - The app targets .NET Framework 4.8, which is present on Windows 10/11, so the
    result is a single portable exe with no installer and no NuGet packages.
  - Roslyn csc from the .NET SDK is used directly; WPF XAML is loaded from an
    embedded resource at runtime (loose XAML), so no BAML/MSBuild step is needed.
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$sdkRoot = 'C:\Program Files\dotnet\sdk'
$csc = Get-ChildItem -LiteralPath $sdkRoot -Directory -ErrorAction SilentlyContinue |
    Sort-Object Name -Descending |
    ForEach-Object { Join-Path $_.FullName 'Roslyn\bincore\csc.dll' } |
    Where-Object { Test-Path -LiteralPath $_ } |
    Select-Object -First 1
$dotnet = 'C:\Program Files\dotnet\dotnet.exe'
$fx = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$gacMsil = 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL'
$gac64 = 'C:\Windows\Microsoft.NET\assembly\GAC_64'

$refs = @(
    (Join-Path $fx 'mscorlib.dll'),
    (Join-Path $fx 'System.dll'),
    (Join-Path $fx 'System.Core.dll'),
    (Join-Path $fx 'System.Xml.dll'),
    (Join-Path $fx 'System.Drawing.dll'),
    (Join-Path $gacMsil 'PresentationFramework\v4.0_4.0.0.0__31bf3856ad364e35\PresentationFramework.dll'),
    (Join-Path $gacMsil 'WindowsBase\v4.0_4.0.0.0__31bf3856ad364e35\WindowsBase.dll'),
    (Join-Path $gac64 'PresentationCore\v4.0_4.0.0.0__31bf3856ad364e35\PresentationCore.dll'),
    (Join-Path $gacMsil 'System.Xaml\v4.0_4.0.0.0__b77a5c561934e089\System.Xaml.dll'),
    (Join-Path $gacMsil 'System.Web.Extensions\v4.0_4.0.0.0__31bf3856ad364e35\System.Web.Extensions.dll')
)

if (-not $csc) { throw "Roslyn csc.dll not found; install .NET SDK 8 or newer." }
foreach ($path in @($csc, $dotnet) + $refs) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing build dependency: $path" }
}

$sources = @()
$sources += Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' -Recurse |
    Sort-Object FullName | ForEach-Object { $_.FullName }
$sources += Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.xaml' -Recurse |
    Sort-Object FullName | ForEach-Object { $_.FullName }

$release = Join-Path $root 'release'
$build = Join-Path $root '.build'
New-Item -ItemType Directory -Force -Path $release | Out-Null
New-Item -ItemType Directory -Force -Path $build | Out-Null
$exe = Join-Path $release 'YawLab.exe'
if (Test-Path -LiteralPath $exe) { Remove-Item -LiteralPath $exe -Force }

$rsp = Join-Path $build 'yawlab.rsp'
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('/nologo')
$lines.Add('/nostdlib+')
$lines.Add('/target:winexe')
$lines.Add('/platform:x64')
$lines.Add('/main:YawLab.App')
$lines.Add('/langversion:latest')
$lines.Add('/codepage:65001')
$lines.Add('/optimize+')
$lines.Add('/debug-')
$lines.Add('/warn:4')
$lines.Add('/utf8output')
$lines.Add('/out:"' + $exe + '"')
$lines.Add('/win32manifest:"' + (Join-Path $root 'src\app.manifest') + '"')
$lines.Add('/win32icon:"' + (Join-Path $root 'assets\yawlab.ico') + '"')
foreach ($r in $refs) { $lines.Add('/reference:"' + $r + '"') }
$lines.Add('/resource:"' + (Join-Path $root 'src\UI\MainWindow.xaml') + '",YawLab.UI.MainWindow.xaml')
$lines.Add('/resource:"' + (Join-Path $root 'src\UI\HudWindow.xaml') + '",YawLab.UI.HudWindow.xaml')
$lines.Add('/resource:"' + (Join-Path $root 'assets\games.json') + '",YawLab.assets.games.json')
$lines.Add('/resource:"' + (Join-Path $root 'assets\yawlab.ico') + '",YawLab.assets.yawlab.ico')
foreach ($source in $sources) {
    if ($source.EndsWith('.xaml', [System.StringComparison]::OrdinalIgnoreCase)) { continue }
    $lines.Add('"' + $source + '"')
}
Set-Content -LiteralPath $rsp -Value $lines -Encoding UTF8

$env:DOTNET_CLI_HOME = Join-Path $build 'dotnet-home'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
New-Item -ItemType Directory -Force -Path $env:DOTNET_CLI_HOME | Out-Null

Write-Host "Compiling $($sources.Count) source/resource files ..."
& $dotnet exec $csc ("@" + $rsp)
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
if (-not (Test-Path -LiteralPath $exe)) { throw "csc did not produce $exe" }

$item = Get-Item -LiteralPath $exe
Write-Host ("Built: {0} ({1:N0} bytes)" -f $item.FullName, $item.Length)
Write-Host "Run:   $exe"

if ($Test) {
    $testExe = Join-Path $build 'SelfTest.exe'
    if (Test-Path -LiteralPath $testExe) { Remove-Item -LiteralPath $testExe -Force }

    $testSources = @(
        (Join-Path $root 'src\Core\Models.cs'),
        (Join-Path $root 'src\Core\SensitivityMath.cs'),
        (Join-Path $root 'src\Core\MeasurementState.cs'),
        (Join-Path $root 'src\Core\GameCatalog.cs'),
        (Join-Path $root 'tests\SelfTest.cs')
    )
    $testRefs = @(
        (Join-Path $fx 'mscorlib.dll'),
        (Join-Path $fx 'System.dll'),
        (Join-Path $fx 'System.Core.dll'),
        (Join-Path $gacMsil 'System.Web.Extensions\v4.0_4.0.0.0__31bf3856ad364e35\System.Web.Extensions.dll')
    )
    $testRsp = Join-Path $build 'selftest.rsp'
    $testLines = New-Object System.Collections.Generic.List[string]
    $testLines.Add('/nologo')
    $testLines.Add('/nostdlib+')
    $testLines.Add('/target:exe')
    $testLines.Add('/platform:x64')
    $testLines.Add('/main:YawLab.Tests.Program')
    $testLines.Add('/langversion:latest')
    $testLines.Add('/codepage:65001')
    $testLines.Add('/optimize+')
    $testLines.Add('/debug-')
    $testLines.Add('/utf8output')
    $testLines.Add('/out:"' + $testExe + '"')
    foreach ($r in $testRefs) { $testLines.Add('/reference:"' + $r + '"') }
    foreach ($source in $testSources) { $testLines.Add('"' + $source + '"') }
    Set-Content -LiteralPath $testRsp -Value $testLines -Encoding UTF8

    Write-Host "Compiling self-test ..."
    & $dotnet exec $csc ("@" + $testRsp)
    if ($LASTEXITCODE -ne 0) { throw "self-test compile failed with exit code $LASTEXITCODE" }

    & $testExe (Join-Path $root 'assets\games.json')
    if ($LASTEXITCODE -ne 0) { throw "self-test failed with exit code $LASTEXITCODE" }
}

if ($InputTest) {
    $smokeExe = Join-Path $build 'InputSmoke.exe'
    if (Test-Path -LiteralPath $smokeExe) { Remove-Item -LiteralPath $smokeExe -Force }
    $smokeSources = @(
        (Join-Path $root 'src\Services\NativeMethods.cs'),
        (Join-Path $root 'src\Services\MouseInjector.cs'),
        (Join-Path $root 'src\Services\RawMouseRecorder.cs'),
        (Join-Path $root 'tests\InputSmoke.cs')
    )
    $smokeRefs = @(
        (Join-Path $fx 'mscorlib.dll'),
        (Join-Path $fx 'System.dll'),
        (Join-Path $fx 'System.Core.dll'),
        (Join-Path $gacMsil 'PresentationFramework\v4.0_4.0.0.0__31bf3856ad364e35\PresentationFramework.dll'),
        (Join-Path $gacMsil 'WindowsBase\v4.0_4.0.0.0__31bf3856ad364e35\WindowsBase.dll'),
        (Join-Path $gac64 'PresentationCore\v4.0_4.0.0.0__31bf3856ad364e35\PresentationCore.dll'),
        (Join-Path $gacMsil 'System.Xaml\v4.0_4.0.0.0__b77a5c561934e089\System.Xaml.dll')
    )
    $smokeRsp = Join-Path $build 'inputsmoke.rsp'
    $smokeLines = New-Object System.Collections.Generic.List[string]
    $smokeLines.Add('/nologo')
    $smokeLines.Add('/nostdlib+')
    $smokeLines.Add('/target:exe')
    $smokeLines.Add('/platform:x64')
    $smokeLines.Add('/main:YawLab.Tests.InputSmoke')
    $smokeLines.Add('/langversion:latest')
    $smokeLines.Add('/codepage:65001')
    $smokeLines.Add('/optimize+')
    $smokeLines.Add('/debug-')
    $smokeLines.Add('/utf8output')
    $smokeLines.Add('/out:"' + $smokeExe + '"')
    foreach ($r in $smokeRefs) { $smokeLines.Add('/reference:"' + $r + '"') }
    foreach ($source in $smokeSources) { $smokeLines.Add('"' + $source + '"') }
    Set-Content -LiteralPath $smokeRsp -Value $smokeLines -Encoding UTF8

    Write-Host "Compiling SendInput smoke test ..."
    & $dotnet exec $csc ("@" + $smokeRsp)
    if ($LASTEXITCODE -ne 0) { throw "input smoke compile failed with exit code $LASTEXITCODE" }
    & $smokeExe
    if ($LASTEXITCODE -ne 0) { throw "input smoke test failed with exit code $LASTEXITCODE" }
}
