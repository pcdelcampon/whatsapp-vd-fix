<p align="center">
  <img src="assets/desc_03.jpeg" alt="WhatsAppVDFix — Zero-flash Windows 11 patch for WhatsApp Desktop (WebView2) invisible overlays across Virtual Desktops" width="100%" />
</p>

<h1 align="center">WhatsAppVDFix</h1>

<p align="center">
  <img src="https://img.shields.io/badge/OS-Windows%2011-0078D6?style=flat-square&logo=windows11&logoColor=white" alt="Windows 11" />
  <img src="https://img.shields.io/badge/C%23-Win32%20%2F%20DWM-512BD4?style=flat-square" alt="C# Win32 DWM" />
  <img src="https://img.shields.io/badge/Idle%20CPU-0%25-25D366?style=flat-square" alt="0% Idle CPU" />
  <img src="https://img.shields.io/badge/Binary-~9.5%20KB-1E293B?style=flat-square" alt="~9.5 KB" />
  <img src="https://img.shields.io/badge/License-MIT-green?style=flat-square" alt="MIT License" />
</p>

<p align="center">
  <strong>English</strong> · <a href="README.es.md">Español</a>
</p>

A tiny, zero-dependency, event-driven Windows 11 patch (~220 lines of C#, compiles to ~9.5 KB) that fixes the **invisible click-blocking overlay bug** caused by **WhatsApp Desktop (Microsoft Store / WebView2)** when switching between **Windows 11 Virtual Desktops**.

---

## What Is This?

**WhatsAppVDFix** is a minimal, headless background patch for Windows 11 — not a heavy app, not a UI tool, and not a tray utility. It runs silently at **0% idle CPU**, requires **no administrator privileges**, makes **no network calls**, and exists solely to fix one specific Win32/DWM window-cloaking bug in the WebView2 version of WhatsApp Desktop until Meta/Microsoft patches it upstream.

<p align="center">
  <img src="assets/desc_01.jpeg" alt="Before vs. After comparison showing the invisible msedgewebview2.exe ghost overlay blocking desktop clicks and how WhatsAppVDFix restores click-through" width="100%" />
  <br />
  <sub><em>Example shown with WhatsApp snapped to the left half; the bug (and fix) applies to whatever size, position, or monitor WhatsApp occupies.</em></sub>
</p>

### Key Characteristics
- **Works on any display setup**: Completely independent of how many monitors you use (single or multi-monitor, standard or mixed-DPI) and independent of where or how large the WhatsApp window is (floating, snapped, or maximized).
- **Root-cause fix, not a minimize workaround**: Never minimizes, moves, resizes, activates, or changes the Z-order of your WhatsApp window.
- **Zero visual flash**: No flicker when switching back to a workspace where another window is stacked on top of WhatsApp.
- **Exact layout & focus preservation**: Keeps window position, Aero Snap geometry, stacking order (Z-order), and keyboard cursor focus completely untouched.
- **0% CPU at idle**: Pure Win32 `SetWinEventHook` message loop — no polling timers or background loops.
- **Locally compiled & auditable**: Built on your own machine from a single readable C# source file using the `csc.exe` compiler already built into Windows — no external runtimes, no precompiled untrusted binaries, and no Windows SmartScreen warnings.

---

## Why Does This Patch Exist? (The Bug & Technical Root Cause)

### The Symptom
This bug affects **any Windows 11 setup** (single-monitor or multi-monitor) whenever you use **Windows 11 Virtual Desktops** (`Win + Ctrl + Left/Right`) and leave the Microsoft Store **WhatsApp Desktop** app open (unminimized) on one Virtual Desktop:

- When you switch to **any other Virtual Desktop**, the **exact screen region occupied by WhatsApp** on its original workspace — wherever you placed it (floating, snapped, maximized, or on any monitor) — becomes **completely dead to mouse input**.
- Left-clicks, right-clicks, and desktop icons (such as the Recycle Bin or shortcuts) inside that exact rectangle stop responding, even though WhatsApp is not visible on the current Virtual Desktop.
- Any area outside WhatsApp's window rectangle continues to work normally.

### Technical Root Cause (Verified via Win32 & DWM)

<p align="center">
  <img src="assets/desc_02.jpeg" alt="Exploded 3D layer analysis of Windows 11 Virtual Desktop cloaking: WhatsApp.Root, msedgewebview2.exe, and Program Manager" width="100%" />
</p>

The modern WhatsApp Desktop app for Windows wraps WhatsApp Web inside a **Microsoft Edge WebView2** layered host window. When you switch away from WhatsApp's Virtual Desktop:

1. Windows correctly cloaks the main WhatsApp host window:
   - Process: `WhatsApp.Root` (`WinUIDesktopWin32WindowClass`)
   - DWM attribute: `DWMWA_CLOAKED = 2` (`DWM_CLOAKED_SHELL`)
2. However, its companion WebView2 rendering window **remains uncloaked directly above `Program Manager` (`Progman`)**:
   - Process: `msedgewebview2.exe` (`Chrome_WidgetWin_1`, title containing `WhatsApp`)
   - Extended style: `0x08280080` (`WS_EX_NOACTIVATE | WS_EX_NOREDIRECTIONBITMAP | WS_EX_LAYERED | WS_EX_TOOLWINDOW`)
   - `IsWindowVisible = True`, `DWMWA_CLOAKED = 0`, and **`WS_EX_TRANSPARENT` (`0x20`) is NOT set**

Because it is an uncloaked, visible, non-click-through layered window sitting above `Progman`, Windows routes all mouse hit-testing inside WhatsApp's exact window bounds to that invisible WebView2 surface instead of the desktop or underlying icons — regardless of display configuration or window placement.

### How WhatsAppVDFix Solves It
Instead of minimizing and restoring `WhatsApp.Root` (which causes 1-frame flashes, Aero Snap shifts, focus stealing, and Z-order jumps), **WhatsAppVDFix** hooks Windows DWM shell events (`EVENT_OBJECT_CLOAKED`, `EVENT_OBJECT_UNCLOAKED`, `EVENT_OBJECT_SHOW`, `EVENT_SYSTEM_FOREGROUND`) and maintains one simple invariant:

- When `WhatsApp.Root` is **shell-cloaked** (`DWM_CLOAKED_SHELL`, meaning you are on another Virtual Desktop) → sets **`WS_EX_TRANSPARENT` (`0x20`)** on WhatsApp's companion layered `msedgewebview2.exe` window so all mouse clicks pass straight through to the desktop and apps underneath.
- When `WhatsApp.Root` is **uncloaked** (you return to WhatsApp's Virtual Desktop) → clears **`WS_EX_TRANSPARENT`** immediately so WhatsApp receives clicks normally again.
- On clean exit, any modified `WS_EX_TRANSPARENT` flag is automatically restored.
- **Safe scoping**: Only targets `msedgewebview2.exe` windows with `Chrome_WidgetWin_1`, `WS_EX_LAYERED | WS_EX_TOOLWINDOW`, and `WhatsApp` in the title — it **never** touches regular Microsoft Edge browser windows (including WhatsApp Web tabs in Edge).

---

## Requirements

- **Windows 11** (single-monitor or multi-monitor; verified on Windows 11 Home Build `26300`)
- **WhatsApp Desktop** from Microsoft Store (`5319275A.WhatsAppDesktop`, verified on `2.2649.103.0` with WebView2 Runtime `159.0.4402.78`)
- Built-in Windows **.NET Framework 4.x `csc.exe`** (preinstalled on all Windows 10/11 systems — no additional downloads needed)

---

## How to Install

### Option 1 — Quick One-Line Install (Recommended)
Open **PowerShell** (standard user, **no Administrator required**) and run:

```powershell
irm https://raw.githubusercontent.com/pcdelcampon/whatsapp-vd-fix/main/install.ps1 | iex
```

What `install.ps1` does:
1. Downloads `WhatsAppVDFix.cs` and `uninstall.ps1` into `%LOCALAPPDATA%\Programs\WhatsAppVDFix`.
2. Compiles `WhatsAppVDFix.cs` locally into `WhatsAppVDFix.exe` using `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.
3. Adds a current-user autostart entry at `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\WhatsAppVDFix`.
4. Starts `WhatsAppVDFix.exe` immediately in the background.

### Option 2 — Manual / Local Build (Inspect Before Running)
1. Click **Code → Download ZIP** (or clone this repository) and extract it.
2. Review `WhatsAppVDFix.cs` and `install.ps1` in any text editor.
3. Open **PowerShell** inside the extracted folder and run (`-ExecutionPolicy Bypass` only applies to this single command so unsigned local scripts can execute):

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

---

## How to Verify or Temporarily Disable

- **Check that the patch is running**:
  ```powershell
  Get-Process WhatsAppVDFix
  ```
- **Temporarily disable auto-start** (for example, to test whether a future WhatsApp update has officially fixed the bug):
  Open **Windows Settings → Apps → Startup** and toggle **WhatsAppVDFix** to **Off**, and stop the active session with:
  ```powershell
  Stop-Process -Name WhatsAppVDFix
  ```

---

## How to Uninstall

Whenever Meta/Microsoft fixes this bug upstream—or anytime you want to remove the patch completely—use either method below:

### Option 1 — Quick One-Line Uninstall
Open **PowerShell** and run:

```powershell
irm https://raw.githubusercontent.com/pcdelcampon/whatsapp-vd-fix/main/uninstall.ps1 | iex
```

### Option 2 — Local Uninstaller Script
If already installed, `uninstall.ps1` is saved in your installation folder:

```powershell
powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Programs\WhatsAppVDFix\uninstall.ps1"
```

What `uninstall.ps1` does:
1. Stops the running `WhatsAppVDFix` process.
2. Explicitly clears `WS_EX_TRANSPARENT` on any active WhatsApp WebView2 host window so WhatsApp remains immediately clickable.
3. Removes the `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\WhatsAppVDFix` registry entry.
4. Deletes `%LOCALAPPDATA%\Programs\WhatsAppVDFix`.

---

## FAQ & Troubleshooting

- **Does this affect Microsoft Edge or WhatsApp Web tabs?**
  No. The patch strictly checks that the process name is `msedgewebview2` (never `msedge`), with `WS_EX_LAYERED | WS_EX_TOOLWINDOW` and `Chrome_WidgetWin_1`. Regular Edge windows and PWAs are untouched.
- **Do I need to restart Windows or WhatsApp after installing?**
  No — it takes effect immediately. If WhatsApp was already open on another Virtual Desktop when you installed it, switching Virtual Desktops once triggers synchronization.
- **How do I check if Meta has officially fixed the bug?**
  Run `Stop-Process -Name WhatsAppVDFix`, switch away from WhatsApp's Virtual Desktop, and click inside the region where WhatsApp sits. If clicks work normally without the patch running, Meta has fixed it and you can run `uninstall.ps1`.

---

## Security & Privacy

- **Zero network activity** at runtime (`WhatsAppVDFix.exe` never opens sockets or contacts any server).
- **Zero telemetry, logging, or file writes** at runtime.
- **No Administrator rights required** — runs strictly at standard user level (`HKCU` + `%LOCALAPPDATA%`).
- **Single-file source** (`WhatsAppVDFix.cs`) so every Win32 API call can be audited in under 2 minutes.

---

## Reporting Issues

If a future Windows 11 or WhatsApp Desktop update changes window class names or breaks behavior, please open an issue and include:
1. Your **Windows 11 Build** (`winver`)
2. Your **WhatsApp Desktop** version (`Get-AppxPackage *WhatsApp* | Select Version`)
3. Your **WebView2 Runtime** version and a brief description of what happened.

---

## License

Released under the [MIT License](LICENSE).
