# zidimi-download-manager

**Zidimi Download Manager** is a Windows download manager built with WPF on the Zidimi SDK. It handles regular HTTP/HTTPS downloads and BitTorrent transfers, with a queue system, category filters, scheduling and a browser extension bridge.

## Features

- Download queue with per-item states: queued, downloading, paused, seeding, completed, failed.
- HTTP/HTTPS downloads and BitTorrent support (via MonoTorrent), including live seed/peer counts.
- Download table with Name, Size, Status, Speed, Time Left, Seeds/Peers and Date Added columns.
- Detail panel and per-download windows: progress, speed limit, "when finished" actions, files and log.
- Category sidebar (All downloads, Archives & disks, Documents, Music, Programs, Video, Torrent, Incomplete, Completed) and custom queues.
- Add download by URL, batch download by pattern, add torrent/magnet, download video from web page, scan web page for links, and mini drop window.
- Scheduler window for time-based queue actions (run once or recurring, weekdays, shutdown/exit actions).
- Settings window with theme options (Dark, Light, Auto), language, downloads, save locations, connection, proxy, logins, torrent, notifications and advanced options.
- Browser extension (`extension/`) and native messaging host (`host/`) for capturing downloads from the browser.
- Drag/drop, clipboard monitoring, system tray and complete-download notifications.
- Localization: English (`en-US`) and Vietnamese (`vi-VN`).

## Screenshots

| Screen | Preview | Description |
| --- | --- | --- |
| Main window (dark) | <img src="screenshot/main/main.png" width="420" /> | Download table with Speed, Time Left, Seeds/Peers columns, category sidebar, toolbar, detail panel and status bar. |
| Main window (light) | <img src="screenshot/main/main-light.png" width="420" /> | The same window in the light theme. |
| Add link | <img src="screenshot/add-link/add-link.png" width="420" /> | Add a download by URL with file info preview, save folder, connections and queue. |
| Batch download | <img src="screenshot/batch-download/batch-download.png" width="420" /> | Batch download many files by pattern with live preview of generated links. |
| Scheduler | <img src="screenshot/scheduler/scheduler.png" width="420" /> | Schedule queues by time and weekdays, with after-finish actions. |
| Settings — General | <img src="screenshot/settings/settings-general.png" width="420" /> | Appearance, language, startup, tray, notifications and clipboard options. |
| Settings — Save locations | <img src="screenshot/settings/settings-save-locations.png" width="420" /> | Default download folder and per-category folders. |
| Settings — Connection | <img src="screenshot/settings/settings-connection.png" width="420" /> | Connections per file, simultaneous files, retries, timeout, user agent and speed limit. |
| Scan web page | <img src="screenshot/grabber/grabber.png" width="420" /> | Scan web pages for links with project, filters and results steps. |
| Add torrent | <img src="screenshot/torrent/torrent.png" width="420" /> | Add a torrent file or magnet link, select files and set priority. |
| Download video | <img src="screenshot/video/video.png" width="420" /> | Choose video quality (MP4 1080p/720p/480p or audio only) and subtitles. |
| Mini window | <img src="screenshot/mini-window/mini-window.png" width="420" /> | Compact always-on-top drop target with live speed and progress. |
| Download details | <img src="screenshot/download-details/download-details.png" width="420" /> | Download status, speed limit and when-finished tabs with segment progress. |
| Download file info | <img src="screenshot/file-info/file-info.png" width="420" /> | View and edit the address, category, save folder and note before downloading. |
| File properties | <img src="screenshot/properties/properties.png" width="420" /> | Properties of an existing download: address, source page, credentials, note and SHA-256. |
| Refresh link | <img src="screenshot/refresh-link/refresh-link.png" width="420" /> | Recover an expired download link from the browser or paste a new address manually. |
| Extensions & Integration | <img src="screenshot/extensions/extensions.png" width="420" /> | Clipboard monitoring and browser integration setup instructions. |
| Row context menu | <img src="screenshot/row-context-menu/row-context-menu.png" width="220" /> | Right-click actions: pause/resume, retry, open, refresh link, move queue/category, rename, copy, details, properties, file info, remove. |
| About | <img src="screenshot/about/about.png" width="420" /> | Application version, description and license information. |

## Repository layout

| Path | Description |
| --- | --- |
| `zidimi-download-manager/` | WPF application (Core / Services / UI). |
| `extension/` | Browser extension (Chrome/Edge, Manifest V3). |
| `host/` | Native messaging host manifest and install/uninstall scripts. |
| `screenshot/` | Screenshots of the application screens, one folder per screen. |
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

Zidimi Download Manager is proprietary software of Zidimi Software, released under the Zidimi Proprietary License. See [LICENSE](LICENSE).
"Zidimi" and the Zidimi logo are trademarks of Zidimi Software.
