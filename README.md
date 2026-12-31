# Zidimi Download Manager

Zidimi Download Manager is a download manager for Windows, written in WPF and built on top of the Zidimi SDK. It downloads files over HTTP/HTTPS and torrents, keeps them in queues, and includes a browser extension and a small native host so links can be sent from the browser to the app.

## What it does

- Queues downloads and tracks each one as queued, downloading, paused, seeding, completed or failed.
- Downloads over HTTP/HTTPS with segmented connections, and handles torrents and magnet links through MonoTorrent. Torrent rows also show a live seed/peer count.
- Shows Name, Size, Status, Speed, Time Left, Seeds/Peers and Date Added in the download table, with a details panel below it.
- Groups downloads in the sidebar: All downloads, Archives & disks, Documents, Music, Programs, Video, Torrent, Incomplete, Completed, plus any custom queues you create.
- Adds downloads from a URL, a batch pattern, a torrent file or magnet link, a video page, or by scanning a web page for links. A mini drop window stays on top for dragging links onto it.
- Lets you schedule queues by time and weekday, with optional actions after the queue finishes.
- Settings cover theme (Dark, Light, Auto), language, folders, connection limits, proxy, site logins, BitTorrent, notifications and some advanced options.
- Monitors the clipboard for links, supports drag and drop, sits in the system tray, and shows a notification when a download finishes.
- Ships in English and Vietnamese.

## Screenshots

| Screen | Preview | What you see |
| --- | --- | --- |
| Main window (dark) | <img src="screenshot/main/main.png" width="420" /> | Download table with all columns, category sidebar, toolbar, details panel and status bar. |
| Main window (light) | <img src="screenshot/main/main-light.png" width="420" /> | The same window with the light theme applied. |
| Add link | <img src="screenshot/add-link/add-link.png" width="420" /> | Enter a URL, check the file info, pick a folder, connection count and queue. |
| Batch download | <img src="screenshot/batch-download/batch-download.png" width="420" /> | Build a list of URLs from a pattern and preview the links before adding them. |
| Scheduler | <img src="screenshot/scheduler/scheduler.png" width="420" /> | Set start/stop times, weekdays and what happens when the queue ends. |
| Settings - General | <img src="screenshot/settings/settings-general.png" width="420" /> | Appearance, language, startup, tray and notification options. |
| Settings - Save locations | <img src="screenshot/settings/settings-save-locations.png" width="420" /> | Default folder and one folder per file category. |
| Settings - Connection | <img src="screenshot/settings/settings-connection.png" width="420" /> | Connections, retries, timeout, user agent and speed limit. |
| Scan web page | <img src="screenshot/grabber/grabber.png" width="420" /> | Project, filters and results steps for pulling links off a page. |
| Add torrent | <img src="screenshot/torrent/torrent.png" width="420" /> | Choose a torrent file or paste a magnet link, then pick which files to download. |
| Download video | <img src="screenshot/video/video.png" width="420" /> | Pick a quality (MP4 1080p/720p/480p or audio only) and optionally subtitles. |
| Mini window | <img src="screenshot/mini-window/mini-window.png" width="420" /> | Small on-top window with current speed, progress and a drop area. |
| Download details | <img src="screenshot/download-details/download-details.png" width="420" /> | Status, speed limit and when-finished tabs, plus segment progress. |
| Download file info | <img src="screenshot/file-info/file-info.png" width="420" /> | Edit the address, category, save folder and note before starting. |
| File properties | <img src="screenshot/properties/properties.png" width="420" /> | Address, source page, credentials, note and SHA-256 for a saved download. |
| Refresh link | <img src="screenshot/refresh-link/refresh-link.png" width="420" /> | Steps to get a new address for an expired link, or paste one by hand. |
| Extensions & Integration | <img src="screenshot/extensions/extensions.png" width="420" /> | Clipboard monitoring and how to install the browser extension and host. |
| Row context menu | <img src="screenshot/row-context-menu/row-context-menu.png" width="220" /> | Right-click actions for a download row. |
| About | <img src="screenshot/about/about.png" width="420" /> | Version, short description and license. |

## Repository layout

| Path | Description |
| --- | --- |
| `zidimi-download-manager/` | The WPF app: core, services and UI. |
| `extension/` | Browser extension for Chrome/Edge (Manifest V3). |
| `host/` | Native messaging host manifest and install/uninstall scripts. |
| `screenshot/` | Screenshots of each app screen, one folder per screen. |
| `docs/` | Coding notes, requirements and the UI template. |

## Requirements

- Windows 10 or later.
- .NET 10 SDK (`net10.0-windows`).
- The Zidimi SDK DLLs: `Zidimi.Core`, `Zidimi.UI.Wpf` and `Zidimi.Windows`.
  The project looks for them at `..\..\zidimi-sdk\src\Zidimi.UI.Wpf\bin\Debug\net10.0-windows\`.
  Put the Zidimi SDK next to this repo, or change the `HintPath` entries in
  `zidimi-download-manager/zidimi-download-manager.csproj`.

## Build

```powershell
dotnet build zidimi-download-manager.slnx -c Debug --nologo
```

Development uses Debug builds only.

Run it:

```powershell
.\zidimi-download-manager\bin\Debug\net10.0-windows\Zidimi.DownloadManager.exe
```

## Browser extension and host

1. Load `extension/` as an unpacked extension in a Chromium-based browser.
2. Run `host/install.ps1` to register the native messaging host. Run `host/uninstall.ps1` to remove it.

## License

Zidimi Download Manager is proprietary software from Zidimi Software, released under the Zidimi Proprietary License. See [LICENSE](LICENSE).
"Zidimi" and the Zidimi logo are trademarks of Zidimi Software.
