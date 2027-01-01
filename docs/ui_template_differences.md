# UI differences from the template

This document lists how the current application UI differs from the design template in `docs/ui_template/code`. The template files were only read, not modified.

Sources compared:

- Template artboards: `docs/ui_template/code/*.dc.html` and `canvas.json`
- Template screenshots: all 28 images in `docs/ui_template/images`
- Application screenshots in `screenshot/`
- WPF application: `zidimi-download-manager/*.xaml`, `Views/*.xaml`, `Themes/*.xaml`
- Browser extension: `extension/popup.html`, `extension/options.html`, `extension/background.js`, `extension/content.js`, `extension/_locales/*`

The template artboards use Vietnamese as their default language. The app supports both `vi-VN` and `en-US`, so labels are compared by meaning, not by exact spelling. Quotes below use the English UI strings as a reference. All fixed-size windows keep the template dimensions. The remaining differences are listed below.

## At a glance

| Screen | Template artboard | App implementation | Status |
| --- | --- | --- | --- |
| Main window | Main.dc.html | MainWindow.xaml | Changed: extra Seeds/Peers column, column widths, file-type badge style, menu items, shortcuts |
| Empty state | Empty.dc.html | MainWindow.xaml | Changed: icon size, title size, subtitle width |
| Add link | AddUrl.dc.html | AddDialog in MainWindow.xaml | Mostly matched; auto height, extra video card, inline errors, queue list from saved schedules |
| File info | FileInfo.dc.html | Views/FileInfoWindow.xaml | Matched |
| Video | Video.dc.html | Views/VideoWindow.xaml | Matched layout; some literals hardcoded |
| Torrent | Torrent.dc.html | Views/TorrentWindow.xaml | Matched |
| Pattern download | BatchPattern.dc.html | PatternDialog in MainWindow.xaml | Matched layout; adds error line, auto height |
| Batch download | Batch.dc.html | BatchDialog in MainWindow.xaml | Matched layout; adds error line, about 13px taller |
| Download progress | Detail.dc.html | Views/DownloadDetailsWindow.xaml | Matched |
| Properties | Properties.dc.html | Views/PropertiesWindow.xaml | Mostly matched; password field is not masked |
| Refresh link | RefreshLink.dc.html | Views/RefreshLinkWindow.xaml | Matched |
| Scheduler | Scheduler.dc.html | SchedulerWindow.xaml | Changed: extra schedule options |
| Page grabber | Grabber.dc.html | Views/GrabberWindow.xaml | Matched |
| Settings | Settings.dc.html | SettingsWindow.xaml | Changed: several pages reworked, some template settings missing |
| Download complete | Complete.dc.html | Views/CompleteWindow.xaml | Matched |
| Delete dialog | DialogDelete.dc.html | DeleteDialog in MainWindow.xaml | Content matched, presented as overlay; body wording differs slightly |
| Duplicate dialog | DialogDuplicate.dc.html | DuplicateDialog in MainWindow.xaml | Content matched, presented as overlay |
| Toast | Toast.dc.html | Views/ToastCard.xaml | Changed: no action buttons |
| Tray menu | TrayMenu.dc.html | Services/TrayService.cs | Minor: one-line header, direct speed limit toggle |
| Mini drop box | Mini.dc.html | Views/MiniWindow.xaml | Changed: outer card, padding, solid drop zone instead of dashed |
| About | none | AboutDialog in MainWindow.xaml | App-only |
| Extensions and integration | none | ExtensionsDialog in MainWindow.xaml | App-only |
| Text prompt / rename | none | Views/InputWindow.xaml | App-only |
| Browser popup | BrowserPopup.dc.html, ExtStates.dc.html | extension/popup.html | Changed: adds filter chips, paste box, setup code |
| Extension options | ExtOptions.dc.html | extension/options.html | Mostly matched; adds right-click menu toggle |
| Extension context menu | ExtContextMenu.dc.html | extension/background.js | Changed submenu items |
| Extension video button | ExtVideoButton.dc.html | extension/content.js | Mostly matched; menu built from real page sources |

## Main window

### Download table

- **Added column:** the app has 7 columns. Seeds/Peers was added between Time Left and Date Added. The template has 6 columns.
- **Column widths changed:**

| Column | Template | App |
| --- | --- | --- |
| File name | 1fr | * with MinWidth 140 |
| Size | 66 | 78 |
| Status | 118 | 118 |
| Speed | 70 | 72 |
| Time Left | 62 | 92 |
| Seeds/Peers | not present | 86 |
| Date Added | 76 | 90 |

- **Sidebar:** in the template only the top "All downloads" row has a caret; the category and queue rows are text-only. The app shows an expand arrow column and a 15px icon on every row (category icons, plus the top row showing a download icon instead of the template caret).
- **Status bar:** the app adds a queue note after the active count (for example "Night queue: running"). The template shows only the speed and active file count on the left.
- **File-type badge:** the template draws a 30px-wide bordered chip in each row (`border: 1px solid #C9CED8`, radius 3, font 9 bold). The app uses `ZidimiBadge` at height 16 with transparent background and no border, so rows show a plain shortened extension label instead of a framed tile.
- Non-torrent rows show the Seeds/Peers value as a dash.
- Row height (34), header height (28), status progress bar (52x6), sidebar width (170), bottom details panel (146), toolbar height (58) and status bar height (28) match the template.

### Menu bar

- **File:** the app adds "Add batch..." (Ctrl+B) and "Add video...". The template has neither. The template shows "Add torrent... Ctrl+O"; the app has "Add torrent..." without a gesture label. The template also places "Add torrent..." right after "Add link...", while the app places it after "Add video...". The rest matches (Add link, Add by pattern, Paste, Import, Export, Exit).
- **Download:** the template shows "Resume" and "Pause" with `Space` gestures and "Stop all". The app shows "Resume All", "Pause All" and "Stop All" with no gesture labels. "Delete selected" (Del), "Delete completed", "Find" (Ctrl+F) and "Scheduler" match.
- **Queue:** the app only has "Run queue" and "Stop queue". The template also has "Create queue..." and "Sort order...".
- **View:** the app has "Find" (Ctrl+F), "Sort direction toggle", "Drop box", "Theme" and "Language". It is missing the template toggles for "Folder tree", "Details panel" and "Status bar", and the "Choose columns..." item.
- **Tools:** the app has "Scan page", "File info", "Extensions & Integration" and "Settings" (Ctrl+,). The template has "Scan page", "Install browser extension", "Check SHA-256..." and "Settings". The SHA-256 tool is missing; "File info" and "Extensions & Integration" are new entries.
- **Help:** the app has "About". The template shows no items in Help.

### Row context menu

Template order: Open file (Enter), Open folder, separator, Resume, Pause, Download again, Refresh link, separator, Move to queue, Move to category, Rename (F2), Copy link (Ctrl+C), Delete (Del), Properties (Alt+Enter).

App order: Pause / Resume (single combined item), Retry download, separator, Open file, Open folder, Refresh link, Move to queue, Move to category, Rename (F2), Copy link, separator, Details, Properties (Alt+Enter), File info, Delete.

Differences:

- Delete uses the normal menu text colour in the app; the template draws it in the danger red.
- Pause and Resume are combined into one item.
- Adds "Details" (opens the info dialog) and "File info".
- Uses "Retry download" where the template has "Download again".
- Lacks the gesture labels `Enter`, `Ctrl+C` and `Del` on Open file, Copy link and Delete. F2 and Alt+Enter are shown.
- The order of the top items is different: the app starts with Pause/Resume and Retry before Open file/folder; the template starts with Open file/folder.

### Keyboard shortcuts

Only Ctrl+N, Ctrl+B, Delete and Ctrl+F are real key bindings on the main window (from `Window.InputBindings`). Template shortcuts for Space (pause/resume), Enter (open file), F2 (rename), Alt+Enter (properties), Ctrl+C (copy link), Ctrl+V (paste), Ctrl+O (add torrent) and Ctrl+, (settings) are not wired as key bindings. Some of them appear only as gesture text in menus.

## Empty state

- Icon: 56px in the app, 52px in the template.
- Title: rendered with the 20px `Design.Font.Size.Title` token; the template uses 16px SemiBold.
- Subtitle max width: 420 in the app, 360 in the template.
- Text, buttons and layout match (primary "Add link" button plus "Install browser extension").

## Add link dialog

Matches the template fields and footer: URL, file summary card (32x36 extension tile, file name, size and resume hint), file name, save folder with browse button, free space hint, Connections and Queue selects, and Cancel / Later / Download buttons.

App additions and differences:

- The template dialog is a fixed 560x490 window inside a title bar with the app icon and a close button. The app renders an in-window overlay card 560 wide with automatic height, so it grows when extra content is visible. The overlay header has no app icon or close button.
- Optional video preview card when the URL points to a video (104x60 thumbnail, title, metadata, quality combo box). The template has no video preview inside Add link because it uses a separate Video dialog.
- Inline validation errors below the URL, folder and other fields, plus a server probe state ("Checking server...").
- The Queue select is populated from saved schedules plus "Download now" and defaults to "Download now". The template shows a fixed two-option select: "Download now" and "Night".
- Connections options are 8 (recommended), 16 and 4, matching the template.

## File info, Video, Torrent, Pattern, Detail, Properties, Refresh link, Grabber, Complete

These screens match the template layout, controls, sizes and wording except for the notes below.

- **File info (560x400):** matches the template: address, category select with "Add category...", save as with browse button, "Always save this type to this folder", note, file summary card with resume line and "View in archive", and footer Cancel / Later / Start download.
- **Video (520x420):** matches the template: file name, four radio cards (MP4 1080p, MP4 720p, MP4 480p, audio only with M4A), each with a size, subtitle checkbox, and footer Cancel / Later / Download. The quality labels and sizes are hardcoded literals in XAML, not localized resources; the audio-only label and subtitle checkbox use localized resources.
- **Torrent (640x470):** matches the template: source and save folder rows, file table with checkbox / name / size / priority dropdown, "Download one by one to preview" checkbox, "Stop seeding at ratio X" checkbox, summary in the footer, and Cancel / Start download.
- **Pattern (560 wide, automatic height):** matches the template fields, preview with Consolas font, and footer Cancel / Add to queue / Download N files. The app adds an error text line below the preview and does not use the fixed 420 height.
- **Download progress (600x580):** matches the template: window title "`percent` `file name`", three tabs (Download status, Speed limit, When finished), 96px label column, the same three tab contents, 14px overall progress bar, per-segment bars, segment table (44 / 90 / rest), and footer with Hide details on the left and Pause / Cancel on the right.
- **Properties (560x460):** matches the template fields and footer (Change URL, Cancel, Save). One difference: the password field is a plain `TextBox`, not masked; the template uses `type="password"`.
- **Refresh link (500x300):** matches the template: lead text, three-step instructions box, status line, and footer Cancel / Paste address manually / Open download page.
- **Grabber (920x600):** matches the template: three numbered tabs (1. Project, 2. Filters, 3. Results), project fields, filter fields with the same default values, results tree + file list + scan summary, and footer Save project / Close / Back / Next. The Next button label changes by step to Start scan and Download N files.
- **Complete (480x270):** matches the template: extension tile, file name and summary, "Saved at" path, "Do not show this window again" checkbox, and footer Close / Open folder / Open file.

## Batch download

- Matches the template layout: page URL + Scan page, type filter, name filter, Select all / Deselect all, list with checkbox / name / type / size, summary and Cancel / Download buttons.
- App adds an error text row between the filters and the list.
- The template window is 920x600 inside a title bar. The app overlay card is 920 wide with a fixed 520 body height, making the card about 613px tall (36 header + 520 body + footer). The overlay header has no close button.

## Scheduler

Matches the template sidebar (200px queue list with New / Delete), tabs (Schedule / Files in queue), and footer (next run text on the left; Start now / Stop / Apply on the right).

Differences on the Schedule tab:

- The app adds an "Schedule enabled" checkbox next to the start/stop row. The template has no enabled toggle.
- The template start/stop checkboxes are plain controls; in the app they are checked and not bound to settings. Start and stop times are always text boxes.
- The app adds "Auto sort (smallest file first)" checkbox and an "After queue finishes" combo box with eight choices: Do nothing, Sleep, Hibernate, Shut down, Lock screen, Exit app, Run command, Sound. It also adds a text box for the command to run.
- The command text box is always visible and has no label. When "When queue finishes" is set to Do nothing (or any action other than Run command) it still shows as an empty full-width input, which looks broken; the template has no such field.
- The template start and stop time inputs show a clock icon inside the right edge; the app uses plain text boxes.
- The template artboard lists four sample queues (Night queue, Main queue, Video weekend, Web sync); the app seeds only Night queue and Main queue, and new queues can be added with New.
- The rest matches: Run once / Recurring sync radios, seven day checkboxes, retry count per failed file, Open when done, Disconnect network when done, Exit app when done, and the "When finished" checkbox with Sleep / Shut down / Hibernate combo.

The Files in queue tab matches the template: simultaneous file count select, table (# / name / size), Move up / Move down / Remove from queue.

## Settings

The sidebar keeps the template 11 categories in the same order and the 920x600 window size (with a 900x560 minimum). The footer keeps Restore defaults on the left and Cancel / Apply / OK on the right. Page contents differ significantly.

### General

- Template rows: Appearance, Language, Start with Windows (hint mentions starting hidden in the tray), Close to tray, Show drop box, Monitor clipboard (copying a link asks to download it).
- App rows: Appearance, Language, Start with Windows, Close to tray, Start minimized to tray, Confirm before exit if downloading, Show notification when download completes, Play sound on download complete, Monitor clipboard, Auto-open dialog on copy, Show speed in window title.
- Missing from the app's General page: the "Show drop box" toggle. The mini drop box is only opened from View > Drop box.
- New in the app: a separate Start minimized to tray row, Confirm before exit, notification and sound toggles, and Show speed in window title. The template's single clipboard row is split into two toggles.

### File types

- Template has "File extensions captured from browser" (space-separated) and "Never capture from these sites" (space-separated patterns such as `*.update.microsoft.com`).
- App only has "File extensions captured automatically" as a multiline text box. The site exclusion list is missing.

### Save locations

- Template: category folders for Archives, Documents, Music, Programs and Video, each with a Change button, plus a Temp folder setting.
- App: Organize downloads into category folders toggle, Default download folder row, and folder rows for Video, Music, Documents, Programs, Archives, Images with Change buttons.
- The app adds the Images folder row, the default folder row and the category toggle. The Temp folder setting is missing.

### Downloads

- Template: Before download (three choices: ask where to save, show file info, download now), Progress window behavior (Normal / Minimized / Hidden), Completion window toggle, On duplicate name (Ask me / Auto-number / Overwrite), Keep server timestamp, Scan virus after download.
- App: File conflict action (Auto-number / Overwrite / Skip), Auto-start downloads immediately, Clean up partial files on delete, Pre-allocate disk space, Action when all downloads finish (Do nothing / Shut down / Sleep / Hibernate / Exit app), Auto-resume unfinished downloads on startup.
- Missing: the pre-download choices, the progress window mode, the completion window toggle on this page (notification toggles live on General and Notifications), Keep server timestamp, and the virus scan toggle on this page (moved to Advanced).
- Changed: conflict options are Auto-number / Overwrite / Skip; the template's "Ask me" option is not present.
- New: auto-start, delete partial, pre-allocate, completion action, auto-resume.

### Connection

- Template: Connections per file select (8 / 4 / 16 / 32), Simultaneous files select (3 / 1 / 5), Retry on error preset (10 times every 5 seconds or never), and a separate "Three bandwidth levels" section with High (0 means unlimited), Medium and Low inputs, with hints about browsing while downloading or being in a meeting.
- App: numeric inputs for Connections per file, Simultaneous files, Minimum segment size (MB), Network timeout (seconds), Retry on error (max retries), Interval between retries (seconds); User-Agent preset and Custom User-Agent; Enable speed limit + Maximum speed limit; Enable scheduled speed limit + active time window + limit during window.
- Missing: the three named bandwidth levels. The main window status bar still has the High / Medium / Low selector, but the settings page no longer exposes three separate limits.
- New: minimum segment size, network timeout, split retry count and interval, User-Agent controls, scheduled speed limit window.

### Proxy

- Template: proxy type (System / None / HTTP / SOCKS5), Server (hint says address and port), Account, Password, and a bypass list field ("Addresses that do not use the proxy", space-separated).
- App: proxy type (None / System / HTTP / SOCKS5), Server, separate Port field, Username, Password, and a "Bypass proxy for local addresses" toggle.
- Difference: the bypass list text field is replaced by a local-address toggle, and the server and port are split into two fields.

### Site logins

- Template: table with example rows, columns Site or path / Username / Password, and Add / Edit / Delete buttons.
- App: table with inline editable Pattern / Username / Password fields, a remove (x) button per row, and an Add button. There is no separate Edit step or Edit button.

### Browser

- Template: per-browser rows (Chrome connected with Remove extension, Edge not installed with Install extension, Firefox not installed with Install extension), a "Capture links from browser" toggle with the Alt hint, and a captured extensions field.
- App: Register native host row (installs the host for Chrome, Edge, Chromium, Brave, Vivaldi, Opera and Firefox in one click) with status text, Browser extension folder row with Open folder button, captured extensions field, and a supported-browsers hint.
- Missing: per-browser status rows, the capture toggle and the Alt hint.
- New: native host registration and the extension folder shortcut.

### BitTorrent

- Template: Open .torrent and magnet toggle, "Set Zidimi as default" button, Upload limit, Seed ratio with presets (1.0 / No re-seed / 2.0), Encryption, DHT, Listen port.
- App: Enabled toggle, Upload limit, numeric Seed ratio, Encryption, DHT, Listen port.
- Missing: the "Set Zidimi as default" button and the seed ratio presets (the app uses a numeric field).

### Notifications

- Template: On complete, On error, Sound, Do not disturb while full screen, Keep notifications until exit.
- App: Complete, Error, Sound, Keep notifications until exit.
- Missing: the "Do not disturb in full screen" toggle.

### Advanced

- Template: Prevent sleep while downloading (screen can still turn off), Logging, App update (version 1.0.0; notify me / auto install / do not check), Export or import settings (Export... / Import...).
- App: Scan after download toggle, Antivirus executable path, Antivirus command line arguments.
- Missing: Prevent sleep, Logging, Update check, Export/Import settings.
- New: antivirus executable path and arguments (the template only has the scan toggle on the Downloads page).

## Delete and Duplicate dialogs

Content matches the template (heading, message, size in the "Also delete" checkbox, secondary / danger buttons; two radio cards and Cancel / Continue). Differences:

- Both are in-window overlay cards inside MainWindow rather than separate dialog windows. They have a 36px header strip that looks like the title bar but no minimize / close buttons; the user closes them with Cancel.
- The Delete dialog body wording differs slightly: the app message asks to remove the item from the download list, while the template asks whether to delete the file; both keep the hint about keeping files on disk and the "Also delete the file from disk (size)" checkbox.
- The overlay card uses a drop shadow (blur 28, depth 8, opacity 0.22). The template rules allow shadows only for menus, toasts and floating popups, not for cards inside a window.

The same overlay approach is used for Add link, Batch, Pattern, About and Extensions. The Add link, Batch and Pattern overlay cards also have no close button in the header.

## Toast

- Template: completed card with "Open file" (primary small) and "Open folder" buttons; error card with a red dot, red title and "Get new link" button.
- App: only an icon, title, message and close (x) button. There are no action buttons and no "Get new link" action.
- Card padding, radius, shadow values and max width (380) match the template.

## Tray menu

- Header: the app shows one summary line (speed and active count together); the template shows two lines (speed on the first line, active file count on the second).
- Items match: Open, Add link (Ctrl+N), Pause all, Resume all, Speed limit, Settings, Exit.
- Speed limit: the app toggles it directly and shows the current state as right-aligned text; the template shows a submenu ("Speed limit > Off >").
- Tray tooltip and balloon behavior are not in the template.

## Mini drop box

- App window is 292x202 with a 16px transparent margin, leaving a 260x170 outer card. The template artboard is a flat 260x170 surface (`#EEF0F4`) with 16px padding.
- The app draws a visible rounded outer card with 1px border and uses 12px inner padding; the template has no outer border or card around the whole widget and uses 16px padding.
- Top status card: same layout (speed left, file count right, 6px progress bar below) and same 12px padding, but the template also has a blue rounded download icon tile to the left of the speed; the app card has no icon.
- Drop zone border: the app uses a solid 1.5px `ControlLineBrush`; the template uses a 1.5px dashed `#868E9C` border.

## App-only dialogs

These have no template artboard:

- **About:** product name, version, description, "Zidimi Proprietary License" line, "Built on Zidimi SDK" and Close button.
- **Extensions & Integration:** explains clipboard monitoring and browser integration, with install hints for the native host and extension folder.
- **Input prompt (InputWindow):** 380x180 dialog with one text field and Cancel / Save, used for rename and manual link entry.

## Browser extension

### Popup (template: BrowserPopup.dc.html, ExtStates.dc.html)

- Matches the template structure: header with connection status, "On this page" and "Recent" tabs, download list, footer with site toggle and "Download all".
- App adds filter chips (All, Video, Audio, Files) and a Clear action, a URL paste box with a Download button and result/feedback messages, and a setup block that shows the extension ID code to copy when the native host is not connected.
- Empty states, disabled-site state and disconnected state follow the template texts.

### Options page (template: ExtOptions.dc.html)

- Same four tabs and sections: General, Links, Video, Skipped sites.
- App adds a "Right-click menu" toggle ("Show 'Download with Zidimi' in right-click menus") with its own hint in the Links section. This setting is not in the template artboard.
- Other controls match: intercept downloads, minimum size, ask before download, badge count, theme, connection check, captured extensions, magnet links, hold key, cookies, video button visibility and position, quality, subtitles, DRM note, skipped sites list.

### Context menu (template: ExtContextMenu.dc.html)

- App creates one "Zidimi" submenu with: Download this link, Download selected links, Download every link on the page, Download this media file, Send this page to Zidimi, separator, Turn off for this site.
- Template submenu shows: Download this link, Download selected links, Download every link on the page, Add to night queue, separator, Turn off for this site. (The "Check" item in the template artboard is a regular browser menu item, outside the Zidimi submenu.)
- Missing in the app: "Add to night queue".
- App adds: "Download this media file" and "Send this page to Zidimi".

### Video button

- Layout follows ExtVideoButton.dc.html: floating button on the video with a dropdown and a hide (x) button; the position setting supports top-right and top-left.
- The dropdown is populated from the real media sources and subtitle tracks found on the page. The template shows fixed sample entries (MP4 1080p, 720p, 480p, audio M4A, subtitle SRT) with sizes; the app lists actual sources with their labels and leaves the size column empty. Subtitle tracks appear only when the video has `<track>` elements.

## Design-system notes compared with Rules.dc.html

- **Empty-state heading size:** template 16px, app 20px (see Empty state).
- **Card shadows inside a window:** template rules allow shadows only for menus, toasts and floating popups, but the app's modal overlay cards (Add link, Batch, Pattern, Duplicate, Delete, About, Extensions) use a drop shadow defined in `MainWindow.xaml`.
- **Hardcoded colour values:** control XAML has no raw hex colours except two `DropShadowEffect` values, both `Color="#171B22"`: one in `MainWindow.xaml` (DialogCard, blur 28, opacity 0.22) and one in `Views/ToastCard.xaml` (blur 24, opacity 0.14). The toast shadow values match the `Design.Shadow.Popup` token but the token is not referenced there. Colours otherwise come from the theme dictionaries.
- **Resizable windows:** the Main window (min 800x520), Settings (min 900x560), Scheduler (min 900x560), Grabber (min 880x560) and Download progress (min 600x520) can be resized; the template artboards are fixed-size. The remaining windows are fixed-size and match the template dimensions.
- **Dialog chrome:** template modal artboards show title bars with a close button (and minimize on Batch). The app's overlay dialogs use a lookalike 36px header without window buttons; the regular dialogs are `ZidimiWindow` windows with standard chrome.

## Quick list of template features not present in the app

1. View menu: Folder tree, Details panel and Status bar toggles, and Choose columns.
2. Queue menu: Create queue and Sort order.
3. Tools: Install browser extension menu item and Check SHA-256.
4. Keyboard shortcuts as real key bindings: Space, Enter, F2, Alt+Enter, Ctrl+C, Ctrl+V, Ctrl+O, Ctrl+,.
5. Row context menu: separate Resume and Pause items, "Download again" item wording, and gesture labels Enter / Ctrl+C / Del.
6. Settings > General: Show drop box toggle.
7. Settings > File types: Never capture from these sites.
8. Settings > Save locations: Temp folder.
9. Settings > Downloads: pre-download prompt, progress window mode, completion window toggle on this page, Keep server timestamp, "Ask me" conflict option, scan toggle on this page.
10. Settings > Connection: three named bandwidth levels with separate limits.
11. Settings > Proxy: bypass list text field.
12. Settings > Browser: per-browser connection status rows, install / remove buttons, capture toggle, Alt hint.
13. Settings > BitTorrent: Set as default button and seed ratio presets.
14. Settings > Notifications: Do not disturb in full screen.
15. Settings > Advanced: Prevent sleep, Logging, Update check, Export / Import settings.
16. Properties: masked password field.
17. Toast action buttons: Open file, Open folder, Get new link.
18. Delete / Duplicate dialogs: separate dialog windows with title bar buttons (app uses overlays).
19. Extension context menu: Add to night queue.
20. Mini drop box: flat 260x170 surface with 16px padding, dashed drop zone and a blue download icon tile in the status card.
21. Scheduler: clock icons inside the start and stop time inputs; hide the command box unless an action that needs it is selected.
22. Row context menu: danger red colour on the Delete item.
23. Main sidebar: text-only category and queue rows with a caret on the top row instead of an icon on every row.
