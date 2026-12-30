<#
.SYNOPSIS
    Cleanly stops and uninstalls WhatsAppVDFix from the current user profile.
.DESCRIPTION
    Works both locally and via:
      irm https://raw.githubusercontent.com/pcdelcampon/whatsapp-vd-fix/main/uninstall.ps1 | iex
#>

$ErrorActionPreference = 'SilentlyContinue'

$installDir = Join-Path $env:LOCALAPPDATA 'Programs\WhatsAppVDFix'

Write-Host 'Uninstalling WhatsAppVDFix...' -ForegroundColor Cyan

# 1. Stop running WhatsAppVDFix process
$procs = Get-Process -Name 'WhatsAppVDFix' -ErrorAction SilentlyContinue
if ($procs) {
    $procs | Stop-Process -Force
    Start-Sleep -Milliseconds 400
    Write-Host '  Stopped WhatsAppVDFix process.'
}

# 2. Ensure WS_EX_TRANSPARENT (0x20) is cleared on any active WhatsApp WebView2 host window
try {
    Add-Type -TypeDefinition @"
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

public static class WhatsAppVDFixCleanup {
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder cls, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder txt, int max);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    public static void ClearClickThrough() {
        EnumWindows((h, lp) => {
            int ex = GetWindowLong(h, -20);
            if ((ex & 0x000800A0) == 0x000800A0) { // WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT
                var cls = new StringBuilder(64);
                var txt = new StringBuilder(128);
                GetClassName(h, cls, cls.Capacity);
                GetWindowText(h, txt, txt.Capacity);
                if (cls.ToString() == "Chrome_WidgetWin_1" && txt.ToString().IndexOf("WhatsApp", StringComparison.OrdinalIgnoreCase) >= 0) {
                    uint pid; GetWindowThreadProcessId(h, out pid);
                    try {
                        using (var p = Process.GetProcessById((int)pid)) {
                            if (string.Equals(p.ProcessName, "msedgewebview2", StringComparison.OrdinalIgnoreCase)) {
                                SetWindowLong(h, -20, ex & ~0x20);
                                SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 0x0037); // NOMOVE|NOSIZE|NOZORDER|NOACTIVATE|FRAMECHANGED
                            }
                        }
                    } catch { }
                }
            }
            return true;
        }, IntPtr.Zero);
    }
}
"@
    [WhatsAppVDFixCleanup]::ClearClickThrough()
} catch { }

# 3. Remove current-user startup entry
Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'WhatsAppVDFix' -ErrorAction SilentlyContinue
Write-Host '  Removed startup registry entry.'

# 4. Remove installation folder
if (Test-Path $installDir) {
    Remove-Item -Path $installDir -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "  Removed folder: $installDir"
}

Write-Host ''
Write-Host 'WhatsAppVDFix has been completely uninstalled.' -ForegroundColor Green
