#requires -Version 7.0
param(
    [switch]$Test,
    [switch]$InputTest,
    [switch]$Package
)
<#
  YawLab build (.NET 10 SDK).

  ./build.ps1              Build the app (Release) into release\YawLab.exe (framework-dependent single file)
  ./build.ps1 -Test        Also run the unit tests (dotnet test)
  ./build.ps1 -Package     Also produce the portable zips + SHA256SUMS.txt:
                             YawLab-<ver>-win-x64.zip               needs the .NET 10 Desktop Runtime
                             YawLab-<ver>-win-x64-selfcontained.zip runs without any runtime installed
  ./build.ps1 -InputTest   Run the SendInput/Raw Input smoke test (needs an interactive desktop)

  The version comes from version.txt (maintained by release-please; see AGENTS.md).
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

function Invoke-Dotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($args -join ' ') failed with exit code $LASTEXITCODE" }
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'dotnet was not found. Install the .NET 10 SDK: https://dotnet.microsoft.com/download/dotnet/10.0'
}

$version = (Get-Content -LiteralPath (Join-Path $root 'version.txt') -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') {
    throw "version.txt must hold a SemVer version like 1.2.3, got '$version'"
}

$release = Join-Path $root 'release'
$build = Join-Path $root '.build'
New-Item -ItemType Directory -Force -Path $release, $build | Out-Null

$app = Join-Path $root 'src\YawLab.App\YawLab.App.csproj'
$publishCommon = @('-c', 'Release', '-r', 'win-x64', '-p:PublishSingleFile=true', '-p:DebugType=none')

Write-Host "Building YawLab $version ..."
$fdOut = Join-Path $build 'publish-fd'
if (Test-Path -LiteralPath $fdOut) { Remove-Item -LiteralPath $fdOut -Recurse -Force }
Invoke-Dotnet publish $app @publishCommon '-p:SelfContained=false' '-o' $fdOut
$exe = Join-Path $release 'YawLab.exe'
Copy-Item -LiteralPath (Join-Path $fdOut 'YawLab.exe') -Destination $exe -Force
$item = Get-Item -LiteralPath $exe
Write-Host ("Built: {0} ({1:N0} bytes)" -f $item.FullName, $item.Length)

if ($Test) {
    Write-Host 'Running unit tests ...'
    Invoke-Dotnet test (Join-Path $root 'tests\YawLab.Core.Tests\YawLab.Core.Tests.csproj') -c Release
}

if ($Package) {
    $scOut = Join-Path $build 'publish-sc'
    if (Test-Path -LiteralPath $scOut) { Remove-Item -LiteralPath $scOut -Recurse -Force }
    Invoke-Dotnet publish $app @publishCommon '-p:SelfContained=true' `
        '-p:IncludeNativeLibrariesForSelfExtract=true' '-p:EnableCompressionInSingleFile=true' '-o' $scOut

    $sums = New-Object System.Collections.Generic.List[string]
    $variants = @(
        @{ Name = "YawLab-$version-win-x64"; Exe = (Join-Path $fdOut 'YawLab.exe') },
        @{ Name = "YawLab-$version-win-x64-selfcontained"; Exe = (Join-Path $scOut 'YawLab.exe') }
    )
    foreach ($variant in $variants) {
        $stage = Join-Path $build ("package\" + $variant.Name + "\YawLab")
        if (Test-Path -LiteralPath (Split-Path -Parent $stage)) {
            Remove-Item -LiteralPath (Split-Path -Parent $stage) -Recurse -Force
        }
        New-Item -ItemType Directory -Force -Path (Join-Path $stage 'docs'), (Join-Path $stage 'screenshots') | Out-Null

        Copy-Item -LiteralPath $variant.Exe -Destination $stage -Force
        Copy-Item -LiteralPath (Join-Path $root 'assets\portable.txt') -Destination $stage -Force
        foreach ($file in 'README.md', 'LICENSE', 'CHANGELOG.md') {
            Copy-Item -LiteralPath (Join-Path $root $file) -Destination $stage -Force
        }
        foreach ($file in 'CALIBRATION.md', 'DATA_SOURCES.md', 'RELEASE_NOTES.md') {
            Copy-Item -LiteralPath (Join-Path $root "docs\$file") -Destination (Join-Path $stage 'docs') -Force
        }
        foreach ($file in 'measure.png', 'convert.png', 'hud.png') {
            Copy-Item -LiteralPath (Join-Path $root "screenshots\$file") -Destination (Join-Path $stage 'screenshots') -Force
        }

        $zipPath = Join-Path $release ($variant.Name + '.zip')
        if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
        Compress-Archive -Path $stage -DestinationPath $zipPath -CompressionLevel Optimal
        $hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash
        $sums.Add("$hash  $($variant.Name).zip")
        Write-Host "Package: $zipPath"
    }
    $sums | Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Encoding ASCII
    Get-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt')
}

if ($InputTest) {
    Write-Host 'Running SendInput smoke test ...'
    Invoke-Dotnet run --project (Join-Path $root 'tests\InputSmoke\InputSmoke.csproj') -c Release
}
