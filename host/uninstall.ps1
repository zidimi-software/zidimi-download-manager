# Removes the Zidimi browser-bridge registration (HKCU) and the generated manifest.

$ErrorActionPreference = "SilentlyContinue"

$hostName = "com.zidimi.downloadmanager"

$regKeys = @(
    "HKCU\Software\Google\Chrome\NativeMessagingHosts\$hostName",
    "HKCU\Software\Microsoft\Edge\NativeMessagingHosts\$hostName",
    "HKCU\Software\Mozilla\NativeMessagingHosts\$hostName"
)

foreach ($key in $regKeys) {
    & reg.exe delete $key /f | Out-Null
}

Remove-Item (Join-Path $env:LOCALAPPDATA "Zidimi\NativeMessaging\$hostName.json")

Write-Host "Zidimi browser bridge unregistered."
