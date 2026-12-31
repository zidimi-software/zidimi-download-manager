# zidimi-download-manager

Zidimi Download Manager is a Windows download manager built with WPF on the Zidimi SDK. It handles regular HTTP/HTTPS downloads and BitTorrent transfers, with a queue system, category filters, scheduling and a browser extension bridge.

## Features

- Download queue with per-item states: queued, downloading, paused, seeding, completed, failed.
- HTTP/HTTPS downloads and BitTorrent support (via MonoTorrent), including live seed/peer counts.
- Download table with Name, Size, Status, Speed, Time Left, Seeds/Peers and Date Added columns.
- Category sidebar (All downloads, Archives & disks, Documents, Music, Programs, Video, Torrent, Incomplete, Completed) and custom queues.
- Scheduler window for time-based queue actions.
- Settings window with theme options (Dark, Light, Auto) and bandwidth limits.
- Browser extension (`extension/`) and native messaging host (`host/`) for capturing downloads from the browser.
- Localization: English (`en-US`) and Vietnamese (`vi-VN`).

## Repository layout

| Path | Description |
| --- | --- |
| `zidimi-download-manager/` | WPF application (Core / Services / UI). |
| `extension/` | Browser extension (Chrome/Edge, Manifest V3). |
| `host/` | Native messaging host manifest and install/uninstall scripts. |
| `docs/` | Coding standards, notes and UI template references. |

## Requirements

- Windows 10 or later.
- .NET 10 SDK (`net10.0-windows`).
- Zidimi SDK assemblies: `Zidimi.Core`, `Zidimi.UI.Wpf`, `Zidimi.Windows`.
  The project references them from `..\..\zidimi-sdk\src\Zidimi.UI.Wpf\bin\Debug\net10.0-windows\`.
  Clone the Zidimi SDK next to this repository or update the `HintPath` entries in
  `zidimi-download-manager/zidimi-download-manager.csproj`.

## Build

```powershell
dotnet build zidimi-download-manager.slnx -c Debug --nologo
```

Only Debug builds are used during development.

Run the application:

```powershell
.\zidimi-download-manager\bin\Debug\net10.0-windows\Zidimi.DownloadManager.exe
```

## Browser extension and host

1. Load `extension/` as an unpacked extension in a Chromium-based browser.
2. Run `host/install.ps1` to register the native messaging host, or `host/uninstall.ps1` to remove it.

## License

Zidimi Download Manager is proprietary software of Zidimi Software. See [LICENSE](LICENSE).
"Zidimi" and the Zidimi logo are trademarks of Zidimi Software.
