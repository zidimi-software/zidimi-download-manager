# Zidimi Download Manager

A Windows download manager for HTTP/HTTPS files and BitTorrent, built with WPF on the Zidimi SDK.

**Version:** 1.1.0  
**Platform:** Windows 10 or later (.NET 10, WPF)

[Website](https://zidimi.com) | [Documentation](docs/) | [Report an Issue](https://github.com/zidimi/zidimi-download-manager/issues)

---

## Overview

Zidimi Download Manager is a desktop download manager for Windows that downloads files over HTTP/HTTPS and handles torrents and magnet links through BitTorrent. It keeps downloads in queues, tracks their progress, and integrates with the browser through an extension and a native messaging host so links can be sent from the browser to the app.

### Key Highlights

- **Segmented HTTP/HTTPS downloads** with queue tracking across states: queued, downloading, paused, seeding, completed, and failed.
- **BitTorrent support** for torrent files and magnet links via MonoTorrent, with live seed/peer counts on torrent rows.
- **Sidebar download groups** including All downloads, Archives & disks, Documents, Music, Programs, Video, Torrent, Incomplete, Completed, plus custom queues.
- **Multiple ways to add downloads:** URL, batch pattern, torrent file or magnet link, video page, and web page link scanning, plus an always-on-top mini drop window.
- **Scheduled queues** by time and weekday with optional actions after the queue finishes.
- **Browser extension and native host** for sending links from Chrome/Edge to the app.
- **Clipboard monitoring, drag and drop, system tray, and download-finish notifications.**
- **Bilingual interface:** English and Vietnamese.

![Main window](screenshot/main/main.png)

---

## Table of Contents

- [Overview](#overview)
- [Feature Overview Matrix](#feature-overview-matrix)
- [Screenshots / Media Gallery](#screenshots--media-gallery)
- [Download and Installation](#download-and-installation)
- [Usage Guide](#usage-guide)
- [Detailed Features / Module Capabilities](#detailed-features--module-capabilities)
- [Supported Platforms / Compatibility](#supported-platforms--compatibility)
- [Supported Languages](#supported-languages)
- [Configuration and Settings](#configuration-and-settings)
- [System Requirements / Dependencies](#system-requirements--dependencies)
- [Architecture and Technology Stack](#architecture-and-technology-stack)
- [Building from Source](#building-from-source)
- [Contributing and Support](#contributing-and-support)
- [License and Legal Notice](#license-and-legal-notice)

---

## Feature Overview Matrix

| Module / Component | Core Functionality | Supported Actions | Target Scope |
| --- | --- | --- | --- |
| **Download engine** | Segmented HTTP/HTTPS downloads | Add, queue, pause, resume, retry, cancel, refresh expired links | Individual file downloads |
| **Torrent engine** | BitTorrent downloads via MonoTorrent | Add torrent file or magnet link, select files, seed/peer tracking | Torrent files and magnet links |
| **Queue manager** | Download queue lifecycle | Schedule by time/weekday, post-queue actions, custom queues | All download rows |
| **Browser extension** | Send links from browser to app | Capture page links, context-menu send | Chrome/Edge (Manifest V3) |
| **Native host** | Native messaging between browser and app | Install/uninstall host, forward extension messages | Windows |
| **Scheduler** | Timed queue execution | Set start/stop times, weekdays, end-of-queue actions | Queues |
| **Settings** | App configuration | Theme, language, folders, connections, proxy, site logins, BitTorrent, notifications | Application-wide |

---

## Screenshots / Media Gallery

| Main window (dark) | Add link | Batch download |
| --- | --- | --- |
| ![Main window](screenshot/main/main.png) | ![Add link](screenshot/add-link/add-link.png) | ![Batch download](screenshot/batch-download/batch-download.png) |

| Scheduler | Settings - General | Settings - Save locations |
| --- | --- | --- |
| ![Scheduler](screenshot/scheduler/scheduler.png) | ![Settings - General](screenshot/settings/settings-general.png) | ![Settings - Save locations](screenshot/settings/settings-save-locations.png) |

| Settings - Connection | Scan web page | Add torrent |
| --- | --- | --- |
| ![Settings - Connection](screenshot/settings/settings-connection.png) | ![Scan web page](screenshot/grabber/grabber.png) | ![Add torrent](screenshot/torrent/torrent.png) |

| Download video | Mini window | Download details |
| --- | --- | --- |
| ![Download video](screenshot/video/video.png) | ![Mini window](screenshot/mini-window/mini-window.png) | ![Download details](screenshot/download-details/download-details.png) |

| Download file info | File properties | Refresh link |
| --- | --- | --- |
| ![Download file info](screenshot/file-info/file-info.png) | ![File properties](screenshot/properties/properties.png) | ![Refresh link](screenshot/refresh-link/refresh-link.png) |

| Extensions & Integration | Row context menu | About |
| --- | --- | --- |
| ![Extensions & Integration](screenshot/extensions/extensions.png) | ![Row context menu](screenshot/row-context-menu/row-context-menu.png) | ![About](screenshot/about/about.png) |

---

## Download and Installation

Zidimi Download Manager is distributed as source code built with the .NET SDK. There is no public installer or package-manager package; the app is built locally from this repository.

### Prerequisites

- Windows 10 or later.
- .NET 10 SDK (`net10.0-windows`).
- The Zidimi SDK DLLs: `Zidimi.Core`, `Zidimi.UI.Wpf`, and `Zidimi.Windows`.

The project looks for the SDK DLLs at:

```
..\..\zidimi-sdk\src\Zidimi.UI.Wpf\bin\Debug\net10.0-windows\
```

Place the Zidimi SDK next to this repository, or update the `HintPath` entries in `zidimi-download-manager/zidimi-download-manager.csproj`.

### Build

```powershell
dotnet build zidimi-download-manager.slnx -c Debug --nologo
```

Development uses Debug builds only.

### Run

```powershell
.\zidimi-download-manager\bin\Debug\net10.0-windows\Zidimi.DownloadManager.exe
```

### Browser extension and host

1. Load `extension/` as an unpacked extension in a Chromium-based browser (Chrome or Edge).
2. Run `host/install.ps1` to register the native messaging host. Run `host/uninstall.ps1` to remove it.

---

## Usage Guide

### Basic usage

1. Launch `Zidimi.DownloadManager.exe`.
2. Add a download by pasting a URL, loading a torrent file or magnet link, scanning a web page for links, or dragging links onto the mini drop window.
3. Monitor progress in the download table (Name, Size, Status, Speed, Time Left, Seeds/Peers, Date Added).
4. Use the sidebar to filter by group (All downloads, Archives & disks, Documents, Music, Programs, Video, Torrent, Incomplete, Completed, or custom queues).
5. Right-click a row for actions such as pause, resume, retry, open folder, or delete.

### Scheduler

Open the Scheduler window to set start and stop times, choose weekdays, and define what happens when a queue finishes.

### Browser integration

Install the unpacked extension from `extension/` and register the native host with `host/install.ps1`. Links sent from the browser open the Add link dialog in the app.

### Settings

Open Settings to configure theme (Dark, Light, Auto), language, save folders per category, connection limits, proxy, site logins, BitTorrent options, notifications, and advanced options.

---

## Detailed Features / Module Capabilities

### 1. Download engine

- **Overview**: Downloads files over HTTP/HTTPS using segmented connections and tracks each download through its lifecycle.
- **Core capabilities**: Segmented downloads, speed and time-left estimation, per-download status tracking, download details panel with segment progress.
- **Supported operations**: Add by URL, pause, resume, retry, cancel, refresh an expired link, edit file info before starting, view file properties including SHA-256.
- **Integration**: Uses the Zidimi SDK (`Zidimi.Core`, `Zidimi.UI.Wpf`, `Zidimi.Windows`).

### 2. Torrent engine

- **Overview**: Handles torrent files and magnet links through MonoTorrent.
- **Core capabilities**: Torrent row with live seed/peer count, selective file download within a torrent, seeding state.
- **Supported operations**: Add torrent file, paste magnet link, choose which files to download.
- **Integration**: MonoTorrent 3.0.2 NuGet package.

### 3. Queue manager

- **Overview**: Organizes downloads into queues and groups in the sidebar.
- **Core capabilities**: Status states (queued, downloading, paused, seeding, completed, failed), sidebar groups (All downloads, Archives & disks, Documents, Music, Programs, Video, Torrent, Incomplete, Completed, custom queues), download table with details panel.
- **Supported operations**: Create custom queues, move downloads between groups, filter and sort the table.

### 4. Scheduler

- **Overview**: Runs queues on a time-based schedule.
- **Core capabilities**: Start/stop times, weekday selection, optional actions after a queue finishes.
- **Supported operations**: Enable/disable scheduled queues, review scheduled items.

### 5. Browser extension and native host

- **Overview**: A Manifest V3 browser extension for Chrome/Edge plus a Windows native messaging host.
- **Core capabilities**: Clipboard-based and extension-based link capture, install/uninstall scripts for the host.
- **Supported operations**: Load unpacked extension, register/unregister native host (`host/install.ps1`, `host/uninstall.ps1`).

### 6. Shell integration

- **Overview**: Integrates with the Windows desktop outside the main window.
- **Core capabilities**: Clipboard link monitoring, drag and drop, system tray icon, download-finish notification, always-on-top mini drop window.
- **Supported operations**: Monitor clipboard for links, drop links onto the mini window, show/hide from tray.

### 7. Settings and configuration

- **Overview**: Centralized app configuration edited through the Settings window.
- **Core capabilities**: Theme (Dark, Light, Auto), language (English, Vietnamese), default and per-category save folders, connection limits, retries, timeout, user agent, speed limit, proxy, site logins, BitTorrent options, notifications.
- **Configuration location**: Application settings persisted per user.

---

## Supported Platforms / Compatibility

| Platform | Architecture | Version / Compatibility | Status |
| --- | --- | --- | --- |
| Windows | x64 | Windows 10 or later | Supported |
| .NET Runtime | — | .NET 10 (`net10.0-windows`) | Required |
| Browser | — | Chrome, Edge (Chromium-based) | Extension supported |

---

## Supported Languages

| Language Code | Language Name | Native Name | Status |
| --- | --- | --- | --- |
| `en-US` | English | English | Fully translated |
| `vi-VN` | Vietnamese | Tiếng Việt | Fully translated |

---

## Configuration and Settings

| Setting Category | Description |
| --- | --- |
| Theme | Dark, Light, or Auto |
| Language | English or Vietnamese |
| Folders | Default folder and one folder per file category |
| Connection | Connection count, retries, timeout, user agent, speed limit, proxy |
| Site logins | Saved credentials per site |
| BitTorrent | Torrent client options |
| Notifications | Download-finish notifications and tray behavior |
| Advanced | Additional low-level options |

Configuration is edited through the Settings window and persisted per user.

---

## System Requirements / Dependencies

### Minimum requirements

- **Operating System**: Windows 10 or later
- **Runtime**: .NET 10 (`net10.0-windows`)
- **UI Framework**: WPF

### Dependencies

- Zidimi SDK: `Zidimi.Core`, `Zidimi.UI.Wpf`, `Zidimi.Windows` (local DLL references via `HintPath` in the project file)
- MonoTorrent 3.0.2 (NuGet package for BitTorrent support)

---

## Architecture and Technology Stack

### Technology stack

| Component | Technology | Purpose |
| --- | --- | --- |
| Application framework | WPF (.NET 10, `net10.0-windows`) | Desktop UI and application shell |
| UI markup | XAML | Windows, dialogs, themes, and controls |
| Language | C# 14 | Application logic |
| BitTorrent | MonoTorrent 3.0.2 | Torrent and magnet link handling |
| SDK | Zidimi Core, Zidimi UI.Wpf, Zidimi Windows | Core services and UI primitives |
| Build | .NET SDK, `dotnet build` | Compilation |

### Architecture overview

The app follows a clean architecture: Core (kernel) → Services → UI.

- **Services layer** (`zidimi-download-manager/Services`): download engine, torrent runtime, download store, settings service, theme manager, tray service, native host, video detector, and related operations.
- **UI layer** (`zidimi-download-manager/Views`, `ViewModels`): WPF windows and view models for the main window, scheduler, settings, download details, torrent, video, grabber, and mini window.
- **Browser extension** (`extension/`): Manifest V3 extension with background, content, popup, and options scripts.
- **Native host** (`host/`): native messaging host manifest and PowerShell install/uninstall scripts.

### Project structure

```
zidimi-download-manager/
├── zidimi-download-manager/    # WPF app: core, services, UI
├── extension/                  # Browser extension (Chrome/Edge, Manifest V3)
├── host/                       # Native messaging host manifest and scripts
├── screenshot/                 # Screenshots of each app screen
├── docs/                       # Coding notes, requirements, and UI template
├── zidimi-download-manager.slnx
└── README.md
```

---

## Building from Source

### Prerequisites

- .NET 10 SDK
- Zidimi SDK DLLs placed next to the repo (see Download and Installation)

### Build

```powershell
dotnet build zidimi-download-manager.slnx -c Debug --nologo
```

### Run

```powershell
.\zidimi-download-manager\bin\Debug\net10.0-windows\Zidimi.DownloadManager.exe
```

Development uses Debug builds only. Release builds are not part of the supported workflow.

---

## Contributing and Support

This is a proprietary project from Zidimi Software. Contributions, bug reports, and feature requests are handled through the project's issue tracker.

- **Bug Reports**: [Issue tracker](https://github.com/zidimi/zidimi-download-manager/issues)
- **Feature Requests**: [Issue tracker](https://github.com/zidimi/zidimi-download-manager/issues)
- **Documentation**: `docs/` folder in the repository

Do not modify application source code or unrelated project files as part of documentation changes.

---

## License and Legal Notice

Zidimi Download Manager is proprietary software from Zidimi Software, released under the Zidimi Proprietary License. See [LICENSE](LICENSE) for full license terms.

Copyright (c) Zidimi Software.

"Zidimi" and the Zidimi logo are trademarks of Zidimi Software.

Third-party components:
- MonoTorrent (BitTorrent library) — used under its own license.
