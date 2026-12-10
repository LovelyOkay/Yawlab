#requires -Version 7.0
<#
  Render YawLab documentation screenshots (every page and the overlay) for each language and theme.
  The app renders its own window with RenderTargetBitmap (--screenshots), so the result does not
  depend on the runner's screen size. Nothing is sent to the system.
  Usage: ./tools/screenshot.ps1 -Exe .build/publish-sc/YawLab.exe -OutDir screenshots-ci
#>
param(
    [Parameter(Mandatory)] [string]$Exe,
    [Parameter(Mandatory)] [string]$OutDir,
    [string[]]$Languages = @('zh-Hans', 'en'),
    [string[]]$Themes = @('dark', 'light'),
    [int]$TimeoutSeconds = 120
)
$ErrorActionPreference = 'Stop'

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$out = (Resolve-Path $OutDir).Path
# Portable mode keeps the run from touching %LocalAppData%.
$dir = Split-Path -Parent (Resolve-Path $Exe)
Set-Content -LiteralPath (Join-Path $dir 'portable.txt') -Value 'ci'
$errorLog = Join-Path $dir 'YawLabData\error.log'
if (Test-Path $errorLog) { Remove-Item $errorLog }

$failed = $false
foreach ($lang in $Languages) {
    foreach ($theme in $Themes) {
        $proc = Start-Process -FilePath $Exe -PassThru `
            -ArgumentList @('--screenshots', "`"$out`"", '--lang', $lang, '--theme', $theme)
        if (-not $proc.WaitForExit($TimeoutSeconds * 1000)) {
            $proc.Kill()
            Write-Warning "Timed out: $lang $theme"
            $failed = $true
            continue
        }
        if ($proc.ExitCode -ne 0) { Write-Warning "Exit code $($proc.ExitCode): $lang $theme"; $failed = $true }
        else { Write-Host "Rendered $lang $theme" }
    }
}

Get-ChildItem $out -Filter *.png | ForEach-Object { Write-Host ("{0}  {1:N0} bytes" -f $_.Name, $_.Length) }
if (Test-Path $errorLog) { Write-Warning 'error.log written during the run:'; Get-Content $errorLog; $failed = $true }
if ($failed) { exit 1 }
