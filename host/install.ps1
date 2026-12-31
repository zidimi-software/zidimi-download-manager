# Registers the Zidimi browser-bridge (native messaging host) for Chrome,
# Edge and Firefox under HKCU - no admin rights needed.
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File install.ps1
#   powershell -ExecutionPolicy Bypass -File install.ps1 -ExePath "C:\path\Zidimi.DownloadManager.exe"
#
# After this, load the extension:
#   Chrome/Edge : chrome://extensions or edge://extensions -> Load unpacked -> <repo>\extension
#   Firefox     : about:debugging#/runtime/this-firefox   -> Load Temporary Add-on -> extension\manifest.json

param(
    [string]$ExePath = ""
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$templatePath = Join-Path $scriptDir "com.zidimi.downloadmanager.json"
$hostName = "com.zidimi.downloadmanager"

if (-not (Test-Path $templatePath)) {
    throw "Manifest template not found: $templatePath"
}

# 1. Locate the app executable (explicit argument wins).
$candidates = @()
if ($ExePath -ne "") { $candidates += $ExePath }
$candidates += @(
    (Join-Path $scriptDir "Zidimi.DownloadManager.exe"),
    (Join-Path $scriptDir "..\zidimi-download-manager\bin\Release\net10.0-windows\Zidimi.DownloadManager.exe"),
    (Join-Path $scriptDir "..\zidimi-download-manager\bin\Debug\net10.0-windows\Zidimi.DownloadManager.exe")
)

$exe = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1

if (-not $exe) {
    throw "Zidimi.DownloadManager.exe not found. Run install.ps1 -ExePath <full path to the exe>."
}

$exe = (Resolve-Path $exe).Path

# 2. Write the resolved manifest next to nothing but user data.
$manifestDir = Join-Path $env:LOCALAPPDATA "Zidimi\NativeMessaging"
New-Item -ItemType Directory -Path $manifestDir -Force | Out-Null
$manifestPath = Join-Path $manifestDir "$hostName.json"

$manifest = (Get-Content $templatePath -Raw).Replace("ZIDIMI_EXE_PATH", $exe.Replace("\", "\\"))
Set-Content -Path $manifestPath -Value $manifest -Encoding ASCII

# 3. Point each browser family at the manifest (HKCU; Chromium browsers other
#    than Chrome fall back to the Google key automatically).
$regKeys = @(
    "HKCU\Software\Google\Chrome\NativeMessagingHosts\$hostName",
    "HKCU\Software\Microsoft\Edge\NativeMessagingHosts\$hostName",
    "HKCU\Software\Mozilla\NativeMessagingHosts\$hostName"
)

foreach ($key in $regKeys) {
    New-Item -Path ($key -replace "^HKCU", "HKCU:") -Force | Out-Null
    & reg.exe add $key /ve /t REG_SZ /d "$manifestPath" /f | Out-Null
}

Write-Host ""
Write-Host "Zidimi browser bridge registered." -ForegroundColor Green
Write-Host "  App exe  : $exe"
Write-Host "  Manifest : $manifestPath"
Write-Host ""
Write-Host "Next steps:"
Write-Host "  1. Load the extension folder: <repo>\extension (Load unpacked in Chrome/Edge)."
Write-Host "  2. Extension ID is fixed by its key: hfjjnimlaokjifogddhgoeocjahdgjjm"
Write-Host "  3. Use the context menu or the toolbar popup to send links to Zidimi."
