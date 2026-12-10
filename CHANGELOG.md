# Changelog

All notable changes to KuryUI are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [1.7.2] - 2026-12-10

### Fixed
- **No blur behind menus with Liquid Glass:** when Windows' *Transparency effects* is off (or Energy Saver turned it off), Windows draws no blur for any app. The warning and its **Turn on Transparency effects** button now sit right under the Theme choice in Settings → General, instead of on the Desktop & Stage page.

## [1.7.1] - 2026-12-10

### Fixed
- **Window buttons stuck grey:** when an app never told the in-app buttons it had become the active window, they stayed grey. They now check against the window in front and correct themselves within about half a second.

### Changed
- **Settings follows Liquid Glass:** with the Liquid Glass theme the Settings window, sidebar and cards are see-through glass; the other themes keep solid surfaces.

## [1.7.0] - 2026-12-10

### Added
- **Merged upstream PearUI v1.5.6 – v1.6.8** (see the [PearUI changelog](https://github.com/guruswarupa/PearUI/blob/main/CHANGELOG.md) for details):
  - **Desktop widgets**: clock, date, calendar, battery, system stats, network/speed test and weather (Open-Meteo).
  - **Finder**: KuryUI's own file browser; Win+E can open it instead of File Explorer.
  - **Mac app switcher** on Alt+Tab, **Shelf** for gathering files, and a full-screen **power menu** with a countdown.
  - **Window buttons inside every app** (native `PearHook64.dll` helper) with close/minimize animations.
  - **Notifications** in KuryUI's own banners, a calendar popup with iCal links, menu bar items for input method, disks, brightness, microphone/camera in use, hidden items, a centred clock and status items from other programs.
  - **Control Center** redesign with quick tiles (Screenshot, Record, Airplane mode, Hotspot, Location, Night Light).
  - **Efficiency mode**, game detection (KuryUI windows step aside over games), Run as Administrator / Force Quit in the Dock, a Mission Control Dock button, Dock corner radius and capsule buttons.
- Upstream's text tables (`Core/Loc*.cs`) now follow KuryUI's English / Vietnamese setting, so the new windows are translated too.
- **Settings redesign:** a sidebar with coloured icons, a header for each page, solid (easier to read) surfaces, and a search box (`Ctrl+F`) that filters the pages and scrolls to the matching setting.

### Changed
- **Lower memory use:** window close/minimize animations keep at most 4 small snapshots instead of full-size pictures of every window (about 190 MB private memory, down from about 225 MB in 1.6.1).
- **Force Quit** and `Ctrl+Shift+Esc` open the Windows Task Manager.

### Removed
- Upstream's custom **Activity Monitor**: Windows Task Manager does the job.

## [1.6.1] - 2026-11-29

### Added
- **GitHub OTA Updates:** Re-enabled automatic and manual **Check for Updates** targeting `kuryhuynh/KuryUI` GitHub Releases (`Settings → About` and the top-left Menu Bar), with SHA-256 verification and silent self-update for installed copies.

## [1.6.0] - 2026-11-29

### Added
- **KuryUI Rebrand & Isolation:** Renamed application, namespaces, processes, mutex (`KuryUI.SingleInstance.v1`), installer, and data folders (`%AppData%\KuryUI`, `%LocalAppData%\KuryUI`) so it runs cleanly without conflicting with upstream PearUI, while migrating existing `PearUI`/`MacUI` settings once on first launch.
- **Liquid Glass Theme:** Added translucent glass Dock & action button styling with top specular gloss in `Settings → General → Theme`.
- **Bilingual UI (English / Vietnamese):** Full live language switcher (`en` / `vi`) across Settings, Menu Bar, Dock, Launcher, All Apps, Control Center, Onboarding, and About This PC.
- **Custom Menu Bar Logo:** Choose Pear, Apple, Windows, or upload any custom PNG/JPG/ICO image for the top-left Menu Bar button.
- **Left-Edge Quick Window Switcher:** Move your cursor to the left edge of the screen for 3D tilted live window previews without hiding other apps.
- **Windows Taskbar Pin Sync:** Dock automatically initializes from your Windows Taskbar pinned items (`Taskband\Favorites` + `User Pinned\TaskBar`, supporting desktop shortcuts, Squirrel apps, PWAs, File Explorer, and Store apps) with a **Sync from Taskbar** button in Settings.
- **v1.5.5 App Icon Styles:** Integrated Original / Big Sur / WhiteSur SVG themes and optional hand-picked `macOSicons.com` icons.
- **Support Page Updates:** Added embedded VietQR MB Bank card beside the original author's UPI QR, both GitHub Sponsors (`kuryhuynh` and `guruswarupa`), and kept upstream contributors alongside `kuryhuynh`.

### Changed & Fixed
- **Memory Optimizations:** Bounded icon LRU/Weak caches, deferred startup icon prefetching, GDI+ edge-switcher snapshots, and automatic idle working-set trimming.
- **Dock Reliability:** Improved Dock Quit (`WM_CLOSE` + tray fallback + Save-dialog protection) and reliable foreground window activation.
- **Standalone Updates:** Disabled automatic upstream PearUI OTA downloads so customized installs stay intact.

## [1.5.5] - 2026-11-28

### Added
- **App icon styles** (Settings → Dock → App Icons). Choose how every app icon looks:
  - **Original**: the apps' own icons.
  - **Big Sur**: each icon on a soft rounded-square tile, like macOS.
  - **WhiteSur**: icons from the free, open-source WhiteSur macOS icon theme, fetched on your PC for the apps that have a match (apps without one get a Big Sur tile). Newly installed apps are picked up when KuryUI starts.
- **Per-app icons.** Right-click an app in All Apps and choose **Icon** to give just that app the original icon, a Big Sur tile or a WhiteSur icon. A change in All Apps also applies to the same app in the Dock, and the other way round.
- **Real macOS icons** (optional). Paste your own free API key from macosicons.com (50 searches a month) in Settings, then choose **Icon → macOS Icon…** to pick one from the community library, with the artist's name shown. Only the icons you pick are saved, on your PC. They belong to their artists and are for personal use.
- The Dock's **Downloads**, **All Apps** and **Recycle Bin** follow the icon style too, and each has the same **Icon** choices in its right-click menu. WhiteSur even has a separate picture for a full Recycle Bin.

### Changed
- Icons from every style are trimmed and sized alike, so Big Sur tiles, WhiteSur icons and macOS icons all look the same size.
- Choosing an icon style in Settings applies to every app and drops earlier per-app choices.
- The macOS icon picker waits for you to press **Search** instead of searching as soon as it opens, so you can edit the name first and save your monthly searches. It starts from the macOS name of the app (for example "Trash" for the Recycle Bin and "Finder" for File Explorer).

### Fixed
- A different macOSicons API key now starts with a fresh search count instead of inheriting the old key's.

## [1.5.4] - 2026-11-28

### Added
- **About This PC** (pear menu): a detailed look at your computer in a frosted-glass window styled after About This Mac, with your wallpaper in a circle, the system name in large type and the essentials beneath. Tabs for Overview, Processor, Memory (type, speed, usage and every memory slot with its module size, speed, maker, part number and serial number, plus empty slots), Graphics (every GPU with video memory and driver, and every display with resolution and refresh rate), Storage (every drive with type, health and capacity, and volumes with used and free space), Battery (health and cycles) and Network. Each part has its own illustration (processor, memory stick, graphics card, hard disk and SSD, a battery showing your real charge, a monitor, a Wi-Fi router and a Bluetooth adapter). Left and Right arrows move between tabs; "Copy Details" copies a summary; "System Report…" and "Software Update…" open Windows' own tools.

### Changed
- KuryUI Settings has the same frosted-glass look: a translucent window with the pages as a segmented bar along the top, Windows-style minimize and close buttons, and softer, see-through cards. Up and Down arrows scroll the pages (and the wallpaper grid).
- Drop-down lists are modern: a rounded field with a chevron and a rounded floating list with soft selection.
- The hot corners picture in Settings shows your own wallpaper, and the Wallpaper page no longer sits inside an extra box.
- The welcome tour is a frosted-glass window like Settings and About This PC, instead of a full-screen overlay, and the Skip button is gone (the close button, Esc and Get Started still finish it).
- KuryUI Terminal has the same top bar: no system title bar, the tabs as a segmented bar in the middle (or just the title with one tab), the shell and history buttons at the left, and Windows-style minimize, maximize and close buttons at the right.

### Fixed
- The Mac-style right-click menu now works on files in File Explorer's Details view (the columns of a row were treated as a text box, so the normal Windows menu appeared instead).
- Settings, About This PC, the welcome tour and the Terminal are readable in the light theme: their frosted glass uses a slightly stronger light tint, so dark text no longer gets lost against a dark wallpaper while the window stays see-through.
- The `info` command is easier to read on a light terminal: deeper greens for the labels, pear and bars, and darker greys.
- The window buttons and the Terminal's toolbar icons are white on the dark theme and dark on the light theme.

## [1.5.3] - 2026-11-28

### Added
- **Quick Look.** Select a file in File Explorer or on the desktop and press `Space` to preview it without opening it. Shows images, text and code, PDFs (every page, scrollable), video and audio, and a large thumbnail for other files. Folders open inside the preview, so you can browse into subfolders and files with the arrow keys or the mouse and go back with `Left` or `Backspace`. `Space` or `Esc` closes it. Turn it off in Settings → General.
- **Mac-style right-click menu** in File Explorer and on the desktop: Open, Open With, Quick Look, Move to Trash, Get Info, Rename, Compress, Duplicate, Copy, Copy as Path, New Folder, New Text Document, Paste, Open in Terminal and more. "Show More Options" (or `Shift` + right-click) opens the full Windows menu, and anywhere it does not recognise (the sidebar, column headers, the address bar) still gets the normal Windows menu. Turn it off in Settings → General.
- **Shake to find the pointer.** Wiggle the mouse and the pointer grows to a large, sharp copy that follows it, then shrinks back smoothly. Turn it off in Settings → General.
- **Auto-hide menu bar** (Settings → Menu Bar, off by default). The bar slides away and comes back when the pointer touches the top edge. While it is on, windows and All Apps use the full screen height.
- **File Explorer options** in Settings → Desktop: hide Gallery and OneDrive from the sidebar, hide file extensions, no recent files or frequent folders, and open File Explorer to This PC. Each one can be switched back off.
- **Terminal commands** (KuryUI Terminal, every shell): `wg` with short winget commands (`wg l`, `wg i`, `wg r`, `wg s`, `wg su`, `wg u`, `wg ua` and more; type `wg` to see them all), and `update` to run Windows Update quietly in the background (`update all` also installs optional updates such as preview updates and drivers). The full list is in Settings → Shortcuts.
- `Win` + `E` opens File Explorer, or switches to the one that is already open, instead of opening another window. It is an ordinary shortcut you can change in Settings → Shortcuts.
- Settings → About: a Privacy Policy section and link.

### Changed
- "Open in Terminal" starts in the folder you chose, and adds a new tab when the Terminal is already open.
- Clicking outside a Dock right-click menu now closes it (the click also reaches whatever you clicked).
- The Downloads stack opens straight above its icon instead of appearing elsewhere and jumping into place.
- The menu bar clock reserves its width, so the items beside it no longer shift as the seconds change.
- Media popup: the controls are centered and previous and next sit closer to play/pause, and the buttons respond anywhere on them (shuffle was removed).
- The Terminal's history button closes the panel again.
- New app icons.

### Fixed
- The menu bar stays on top after `Win` + `D` (Show desktop) instead of disappearing behind the wallpaper.
- All Apps and the Welcome window fill the screen when the menu bar is auto-hidden.
- Quick Look no longer raises an error when it closes.

## [1.5.2] - 2026-11-27

### Added
- Virtual desktop shortcuts: `Win` + `1` … `0` switch desktops and `Win` + `Shift` + `1` … `0` move the window in front to that desktop, creating desktops as needed.
- Window number shortcuts: `Alt` + `1` … `0` jump to the numbered windows of the current desktop, in Dock order.

### Removed
- Translucent app windows, and the settings for them.

## [1.5.1] - 2026-11-27

### Added
- Wallpaper picker (Settings → Wallpaper) with an online catalog of default wallpapers from macOS, Windows and Linux, previews saved on your PC and the full image downloaded only when you pick it.

## [1.5.0] - 2026-11-27

### Added
- Menu bar popups: a now-playing card with cover art, a seek bar and controls; a volume popup with a per-app mixer; and Wi-Fi and Bluetooth menus.
- Background apps: pinned apps that run without a window show as running in the Dock.

### Changed
- Stage Manager handles windows better and animates more smoothly.
- The Dock reacts faster and more smoothly when icons grow under the pointer.

## [1.4.0] - 2026-11-26

### Added
- Clipboard history: a menu bar icon and `Win` + `Shift` + `V` open a searchable list of what you copied. Pin entries, delete them one at a time, and clear the rest. History is kept until you clear it and is saved encrypted for your Windows account. Turn it off in Settings.

## [1.3.0] - 2026-11-26

### Added
- Settings → About: "More apps by Guru Swarupa" (Launch, VRTrack, LinuxTV and LinuxTV Remote), read from the repository so it can grow without a release.
- Settings → Support: a UPI QR code (drawn on your PC) and copyable UPI ID, plus ways to fund the project (read live from the repository's `.github/FUNDING.yml`), other ways to help, and all contributors with their pictures.
- Updates over the air: KuryUI checks its GitHub releases a few times a day and offers to update. One click downloads the installer, checks it against its published checksum, installs it quietly and restarts KuryUI on the new version, keeping your settings. Also in Settings → About and the pear menu (Check for Updates…).
- Custom keyboard shortcuts (Settings → Shortcuts): bind any key combination, including the Windows key, to tiling and moving windows, opening apps, running commands, run-or-raise, KuryUI features, volume, media and brightness.
- `info` command in KuryUI Terminal: a system summary beside the app icon.
- Hover previews: live thumbnails and titles of an app's windows above its Dock icon.
- Window picker when clicking a Dock icon of an app with several windows.
- `Win` + `T` hides the Terminal when it is already in front. The Terminal's own keys (tabs, copy, paste, zoom, history…) can be changed in Settings → Shortcuts.
- KuryUI Terminal shells: starts with Bash (Linux-style), finds zsh, fish, sh, dash, ksh, Nushell, PowerShell and WSL, has a shell picker, and remembers the shell you choose or type.
- KuryUI Terminal (`Win` + `T`): a translucent, frosted-glass terminal with tabs, Command Prompt and PowerShell, and a command history that is kept between sessions (Up arrow and a searchable panel).
- `Win` + `S` opens KuryUI search.
- Performance page with optional services and privacy and bloat tweaks that can each be reversed.
- The `Win` key and Hot Corners stay quiet while a full-screen app (a game or a movie) is in front.

### Changed
- KuryUI Terminal is readable in the light theme, and `info` uses deeper colors and a deeper-green pear on a light terminal.
- Smoother, quicker animations: they run at your screen's full refresh rate (120, 144, 240 Hz) instead of 60, All Apps opens and closes faster without skipping its first frames, page swipes follow your fingers and settle with a spring that keeps the speed of your flick, and the Dock's zoom feels the same at any frame rate.
- The version now comes from the release tag alone: the app, the installer and the GitHub release always show the same number.
- A sharper app icon, drawn at every size Windows asks for.
- Project renamed to KuryUI throughout.

## [1.0.0] - 2026-11-25

First release: menu bar, Dock, search, All Apps with folders, Control Center, Stage Manager, Hot Corners, Mac-style Terminal with Linux commands, welcome tour, and an installer.
