// WhatsAppVDFix - Lightweight Windows 11 Virtual Desktop Click-Blocking Patch for WhatsApp Desktop (WebView2)
// License: MIT (Copyright (c) 2026 pcdelcampon)
// Repository: https://github.com/pcdelcampon/whatsapp-vd-fix
//
// Root cause addressed:
//   When WhatsApp Desktop (Microsoft Store / WebView2) is left open on one Windows 11 Virtual Desktop
//   and you switch to another Virtual Desktop, Windows cloaks WhatsApp.Root (DWMWA_CLOAKED = 2),
//   but its companion msedgewebview2.exe layered host window (Chrome_WidgetWin_1) stays uncloaked
//   (DWMWA_CLOAKED = 0) without WS_EX_TRANSPARENT, silently swallowing all mouse clicks on the desktop
//   region underneath it.
//
// Fix:
//   Pure event-driven Win32 hook (0% CPU idle). Never minimizes, moves, resizes, focuses, or alters
//   Z-order of WhatsApp.Root. Simply toggles WS_EX_TRANSPARENT (click-through) on WhatsApp's layered
//   msedgewebview2.exe host window while WhatsApp.Root is shell-cloaked on another Virtual Desktop,
//   and clears WS_EX_TRANSPARENT immediately upon returning to WhatsApp's Virtual Desktop.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    const uint EVENT_OBJECT_SHOW = 0x8002;
    const uint EVENT_OBJECT_CLOAKED = 0x8017;
    const uint EVENT_OBJECT_UNCLOAKED = 0x8018;
    const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

    const int DWMWA_CLOAKED = 14;
    const int DWM_CLOAKED_SHELL = 2;
    const int OBJID_WINDOW = 0;

    const uint GW_OWNER = 4;
    const int GWL_STYLE = -16;
    const int GWL_EXSTYLE = -20;
    const int WS_CAPTION = 0x00C00000;
    const int WS_SYSMENU = 0x00080000;
    const int WS_EX_TRANSPARENT = 0x00000020;
    const int WS_EX_TOOLWINDOW = 0x00000080;
    const int WS_EX_LAYERED = 0x00080000;

    const uint SWP_NOSIZE = 0x0001;
    const uint SWP_NOMOVE = 0x0002;
    const uint SWP_NOZORDER = 0x0004;
    const uint SWP_NOACTIVATE = 0x0010;
    const uint SWP_FRAMECHANGED = 0x0020;

    delegate void WinEventDelegate(
        IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern IntPtr SetWinEventHook(
        uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [DllImport("user32.dll")]
    static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    static WinEventDelegate _cloakDelegate;
    static WinEventDelegate _fgDelegate;
    static WinEventDelegate _showDelegate;
    static IntPtr _cloakHook = IntPtr.Zero;
    static IntPtr _fgHook = IntPtr.Zero;
    static IntPtr _showHook = IntPtr.Zero;

    static readonly HashSet<IntPtr> _patchedWebViews = new HashSet<IntPtr>();

    static string GetProcessNameForWindow(IntPtr hwnd)
    {
        uint pid;
        GetWindowThreadProcessId(hwnd, out pid);
        if (pid == 0) return null;
        try
        {
            using (var proc = Process.GetProcessById((int)pid))
            {
                return proc.ProcessName;
            }
        }
        catch { return null; }
    }

    static bool IsMainWhatsAppHost(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd)) return false;
        if (GetWindow(hwnd, GW_OWNER) != IntPtr.Zero) return false;

        int style = GetWindowLong(hwnd, GWL_STYLE);
        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        if ((style & (WS_CAPTION | WS_SYSMENU)) != (WS_CAPTION | WS_SYSMENU)) return false;
        if ((exStyle & WS_EX_TOOLWINDOW) != 0) return false;

        var cls = new StringBuilder(64);
        if (GetClassName(hwnd, cls, cls.Capacity) <= 0) return false;
        if (!string.Equals(cls.ToString(), "WinUIDesktopWin32WindowClass", StringComparison.Ordinal)) return false;

        return string.Equals(GetProcessNameForWindow(hwnd), "WhatsApp.Root", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsWhatsAppWebViewHost(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        if ((exStyle & (WS_EX_LAYERED | WS_EX_TOOLWINDOW)) != (WS_EX_LAYERED | WS_EX_TOOLWINDOW)) return false;

        var cls = new StringBuilder(64);
        if (GetClassName(hwnd, cls, cls.Capacity) <= 0) return false;
        if (!string.Equals(cls.ToString(), "Chrome_WidgetWin_1", StringComparison.Ordinal)) return false;

        var title = new StringBuilder(128);
        if (GetWindowText(hwnd, title, title.Capacity) <= 0) return false;
        if (title.ToString().IndexOf("WhatsApp", StringComparison.OrdinalIgnoreCase) < 0) return false;

        return string.Equals(GetProcessNameForWindow(hwnd), "msedgewebview2", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsShellCloaked(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        int cloaked = 0;
        if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out cloaked, sizeof(int)) != 0) return false;
        return (cloaked & DWM_CLOAKED_SHELL) != 0;
    }

    static void SetClickThrough(IntPtr wvHwnd, bool enable)
    {
        if (!IsWindow(wvHwnd)) return;
        int ex = GetWindowLong(wvHwnd, GWL_EXSTYLE);
        bool currently = (ex & WS_EX_TRANSPARENT) != 0;
        if (enable == currently) return;

        int next = enable ? (ex | WS_EX_TRANSPARENT) : (ex & ~WS_EX_TRANSPARENT);
        SetWindowLong(wvHwnd, GWL_EXSTYLE, next);
        SetWindowPos(
            wvHwnd, IntPtr.Zero, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);

        if (enable) _patchedWebViews.Add(wvHwnd);
        else _patchedWebViews.Remove(wvHwnd);
    }

    static void SyncWebViewClickThrough()
    {
        bool foundHost = false;
        bool anyHostUncloaked = false;
        var wvWindows = new List<IntPtr>();

        EnumWindows((h, lp) =>
        {
            if (IsMainWhatsAppHost(h))
            {
                foundHost = true;
                if (!IsShellCloaked(h)) anyHostUncloaked = true;
            }
            else if (IsWhatsAppWebViewHost(h))
            {
                wvWindows.Add(h);
            }
            return true;
        }, IntPtr.Zero);

        _patchedWebViews.RemoveWhere(h => !IsWindow(h));

        if (!foundHost || wvWindows.Count == 0) return;

        bool shouldBeClickThrough = !anyHostUncloaked;
        foreach (IntPtr wv in wvWindows)
        {
            SetClickThrough(wv, shouldBeClickThrough);
        }
    }

    static void RestoreAllPatchedWebViews()
    {
        var copy = new List<IntPtr>(_patchedWebViews);
        foreach (IntPtr wv in copy)
        {
            SetClickThrough(wv, false);
        }
    }

    static void OnWinEvent(
        IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (idObject != OBJID_WINDOW || idChild != 0) return;
        SyncWebViewClickThrough();
    }

    static void OnForegroundEvent(
        IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        SyncWebViewClickThrough();
    }

    [STAThread]
    static void Main()
    {
        bool createdNew;
        using (var mutex = new Mutex(true, "Local\\WhatsAppVDFix_SingleInstance", out createdNew))
        {
            if (!createdNew) return;

            SyncWebViewClickThrough();

            _cloakDelegate = new WinEventDelegate(OnWinEvent);
            _cloakHook = SetWinEventHook(
                EVENT_OBJECT_CLOAKED, EVENT_OBJECT_UNCLOAKED,
                IntPtr.Zero, _cloakDelegate, 0, 0,
                WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);

            _showDelegate = new WinEventDelegate(OnWinEvent);
            _showHook = SetWinEventHook(
                EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW,
                IntPtr.Zero, _showDelegate, 0, 0,
                WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);

            _fgDelegate = new WinEventDelegate(OnForegroundEvent);
            _fgHook = SetWinEventHook(
                EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, _fgDelegate, 0, 0,
                WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);

            try
            {
                Application.Run();
            }
            finally
            {
                RestoreAllPatchedWebViews();
                if (_cloakHook != IntPtr.Zero) UnhookWinEvent(_cloakHook);
                if (_showHook != IntPtr.Zero) UnhookWinEvent(_showHook);
                if (_fgHook != IntPtr.Zero) UnhookWinEvent(_fgHook);
            }
        }
    }
}
