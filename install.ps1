<#
.SYNOPSIS
    Compiles and installs WhatsAppVDFix locally using the built-in Windows C# compiler (csc.exe).
.DESCRIPTION
    Works both when run locally inside a cloned/downloaded folder and via:
      irm https://raw.githubusercontent.com/pcdelcampon/whatsapp-vd-fix/main/install.ps1 | iex
#>

$ErrorActionPreference = 'Stop'

$repoRawBase = 'https://raw.githubusercontent.com/pcdelcampon/whatsapp-vd-fix/main'
$installDir  = Join-Path $env:LOCALAPPDATA 'Programs\WhatsAppVDFix'
$csPath      = Join-Path $installDir 'WhatsAppVDFix.cs'
$exePath     = Join-Path $installDir 'WhatsAppVDFix.exe'
$uninstPath  = Join-Path $installDir 'uninstall.ps1'

Write-Host 'Installing WhatsAppVDFix...' -ForegroundColor Cyan
New-Item -ItemType Directory -Path $installDir -Force | Out-Null

# Locate source locally if running from repo folder; otherwise download from GitHub
$localCs = if ($PSScriptRoot) { Join-Path $PSScriptRoot 'WhatsAppVDFix.cs' } else { '' }
if ($localCs -and (Test-Path $localCs)) {
    Copy-Item -Path $localCs -Destination $csPath -Force
} else {
    Write-Host 'Downloading WhatsAppVDFix.cs from GitHub...'
    Invoke-WebRequest -Uri "$repoRawBase/WhatsAppVDFix.cs" -OutFile $csPath -UseBasicParsing
}

$localUninst = if ($PSScriptRoot) { Join-Path $PSScriptRoot 'uninstall.ps1' } else { '' }
if ($localUninst -and (Test-Path $localUninst)) {
    Copy-Item -Path $localUninst -Destination $uninstPath -Force
} else {
    try {
        Invoke-WebRequest -Uri "$repoRawBase/uninstall.ps1" -OutFile $uninstPath -UseBasicParsing
    } catch { }
}

# Stop existing instance if already running
$existing = Get-Process -Name 'WhatsAppVDFix' -ErrorAction SilentlyContinue
if ($existing) {
    Write-Host 'Stopping previous WhatsAppVDFix instance...'
    $existing | Stop-Process -Force
    Start-Sleep -Milliseconds 400
}

# Locate built-in Windows .NET Framework C# compiler (no SDK install required)
$cscCandidates = @(
    'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe',
    'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
)
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) {
    throw 'Could not find Windows built-in csc.exe (.NET Framework 4.x).'
}

Write-Host "Compiling locally with $csc..."
& $csc /nologo /warn:4 /target:winexe /optimize+ "/out:$exePath" /reference:System.Windows.Forms.dll "$csPath"
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE."
}

# Register current-user autostart (reversible in Settings -> Apps -> Startup)
Set-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'WhatsAppVDFix' -Value "`"$exePath`""

# Start the background patch
Start-Process -FilePath $exePath
Start-Sleep -Seconds 1

$proc = Get-Process -Name 'WhatsAppVDFix' -ErrorAction SilentlyContinue
if ($proc) {
    Write-Host ''
    Write-Host "WhatsAppVDFix installed and running (PID $($proc.Id))!" -ForegroundColor Green
    Write-Host "  Installed to: $installDir"
    Write-Host '  Startup entry: HKCU\Software\Microsoft\Windows\CurrentVersion\Run\WhatsAppVDFix'
    Write-Host "  To uninstall anytime, run: & `"$uninstPath`""
} else {
    Write-Warning 'WhatsAppVDFix compiled and installed, but could not verify the running process.'
}
