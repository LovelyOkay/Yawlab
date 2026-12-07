#requires -Version 7.0
<#
  Launch YawLab and save a screenshot of its main window (CI preview of UI changes).
  Usage: ./tools/screenshot.ps1 -Exe .build/publish-sc/YawLab.exe -Out screenshots-ci/main.png
#>
param(
    [Parameter(Mandatory)] [string]$Exe,
    [Parameter(Mandatory)] [string]$Out,
    [int]$WaitSeconds = 6
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class Win {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hh, bool repaint);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
}
'@
[Win]::SetProcessDPIAware() | Out-Null

New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Out) | Out-Null
# Portable mode keeps the run from touching %LocalAppData%.
$dir = Split-Path -Parent (Resolve-Path $Exe)
Set-Content -LiteralPath (Join-Path $dir 'portable.txt') -Value 'ci'

$proc = Start-Process -FilePath $Exe -PassThru
try {
    $deadline = (Get-Date).AddSeconds(30)
    while ($proc.MainWindowHandle -eq 0 -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 300
        $proc.Refresh()
        if ($proc.HasExited) { throw "YawLab exited early with code $($proc.ExitCode)" }
    }
    if ($proc.MainWindowHandle -eq 0) { throw 'YawLab main window did not appear' }
    [Win]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
    # The runner's screen can be smaller than the default window; fit the window to the screen
    # so the capture is not cropped.
    $screenW = [Win]::GetSystemMetrics(0); $screenH = [Win]::GetSystemMetrics(1)
    $r0 = New-Object Win+RECT
    [Win]::GetWindowRect($proc.MainWindowHandle, [ref]$r0) | Out-Null
    $fitW = [Math]::Min($r0.Right - $r0.Left, $screenW); $fitH = [Math]::Min($r0.Bottom - $r0.Top, $screenH)
    [Win]::MoveWindow($proc.MainWindowHandle, 0, 0, $fitW, $fitH, $true) | Out-Null
    Start-Sleep -Seconds $WaitSeconds

    $r = New-Object Win+RECT
    [Win]::GetWindowRect($proc.MainWindowHandle, [ref]$r) | Out-Null
    $w = [Math]::Max(1, $r.Right - $r.Left); $h = [Math]::Max(1, $r.Bottom - $r.Top)
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.Left, $r.Top, 0, 0, $bmp.Size)
    $bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Host "Saved $Out ($w x $h)"

    $errorLog = Join-Path $dir 'YawLabData\error.log'
    if (Test-Path $errorLog) { Write-Warning 'error.log written during startup:'; Get-Content $errorLog }
}
finally {
    if (-not $proc.HasExited) { $proc.Kill() }
}
