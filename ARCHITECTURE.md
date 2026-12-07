# Display Control — Architecture

> **Last updated:** 2026-12-07

Brightness, contrast and colour control for every monitor connected to a Windows PC. Left-click the tray icon for quick display controls, in a window in the centre of the screen or a menu where you click (a setting); right-click it for Open Display Control, Settings, Check for Updates and Exit. The main window has a page per monitor (picture, colour, estimated brightness, details), Presets, Sync displays and Settings.

- Language/runtime: C# 5 on .NET Framework 4.x (WinForms), compiled with the `csc.exe` that ships with Windows — nothing to install. C# 6+ syntax (`?.`, `$""`, `=>` members) is unavailable with this compiler.
- UI: Windows 11 (Fluent) look drawn by the app's own controls in `Ui/`, following the Windows light/dark setting and accent colour. The visual rules shared with the author's other apps are in [DESIGN.md](DESIGN.md).
- Output: one portable `DisplayControl.exe` (version, icon and manifest embedded), optionally wrapped in an Inno Setup installer that installs for all users into `C:\Program Files\Display Control` by default (the folder can be changed on the first install). Releases are built by GitHub Actions; see [RELEASING.md](RELEASING.md).

## Features

| Feature | Where it is implemented |
| --- | --- |
| Find monitors, their names, resolution, scale, refresh rate, rotation | `Monitors/MonitorService.ReadMonitors` (Win32 display APIs) + `Monitors/WmiMonitors` (friendly names) |
| Brightness, contrast and RGB gain of external monitors | DDC/CI VCP codes `0x10` / `0x12` / `0x16` `0x18` `0x1A` through `dxva2.dll`, in `MonitorService` (codes a monitor doesn't answer are left out) |
| Mouse wheel goes to the control under the pointer | `Common/MouseWheelRedirect` (message filter installed in `Program`) |
| Brightness of a laptop's built-in screen | `WmiMonitors.SetBrightness` (`WmiMonitorBrightnessMethods`) |
| One-unit steps: arrows, `−`/`+`, typed value (the wheel never changes a value); `Page Up`/`Page Down` = 10 | `Views/UnitSlider` + `Views/FeatureControl` |
| Sync brightness: match points, followers move along the curve through them | `Monitors/SyncProfile` (mapping) + `MonitorService.Set` (applies it) + `Views/SyncPage` (calibration UI) |
| Locks per monitor and setting | `Monitors/FeatureLocks` + `MonitorService.SetWithoutSync` (refuses) + `Views/FeatureControl` (disables) |
| Light on/off and its global shortcut | `MonitorService.SetLight` / `ToggleAllLights` (brightness 0, remembered level) + `Common/GlobalHotkey` (`RegisterHotKey`) |
| Presets: which displays are on (leave as is, extend, duplicate, only one), a resolution and a scale per display and the light, applied in one go from the tray panel (buttons that share the width, up to 4 a row), with the preset in use marked there and on the page, a shortcut per preset or the Presets page (a list whose rows have Apply, a More menu with edit, move up/down and delete, and a chevron that shows details; Add and Edit open an editor with Save and Cancel) | `Monitors/DisplayPreset` (what a preset holds) + `Monitors/DisplayLayout` (`SetDisplayConfig`, `ChangeDisplaySettingsEx`, `DisplayConfigSetDeviceInfo` for the scale) + `MonitorService.ApplyPreset` + `Views/PresetsPage` + `TrayPanel` (a button per preset) + `TrayApplicationContext.RegisterPresetShortcuts` |
| Test patterns on every display for matching by eye | `Views/MatchSession` (one window per monitor, shared pattern) + `Views/MatchPatternForm` (pattern + that monitor's controls) |
| Model and reported luminance from the EDID | `Monitors/EdidInfo` (reads `HKLM\SYSTEM\CurrentControlSet\Enum\<id>\Device Parameters\EDID`) |
| "≈ nits" estimates, peak override, estimated match points | `Monitors/Luminance` + `FeatureControl` (label) + `MainForm` (Estimated brightness section) |
| Tray panel (left click) | `Views/TrayPanel`, shown in `Views/TrayDialog` (a window centred on the screen, the default) or hosted in a `ContextMenuStrip` at the pointer; Settings → **When the icon is clicked** (`Settings/LeftClickAction`) chooses |
| App window | `Views/MainForm` (navigation pane + pages) |
| Language, App theme, Start when Windows starts, About | `Settings/SettingsPage` (a page of the app window, applied at once) |
| Check for Updates and in-app install | `Tray/UpdateChecker` (newer release, its installer + SHA256SUMS) + `Tray/UpdateInstaller` (download, SHA-256 check, run the installer in update mode) |

## Notification area

| Gesture | Result |
| --- | --- |
| Single left-click | The quick controls, `TrayPanel`, without app commands. With **When the icon is clicked → Window in the centre of the screen** (default): `TrayDialog`, centred on the display with the pointer, with the app name and a close button at the top; it is 440 × 520 (96-DPI pixels, scaled with the display like every size), the same as Snapshot's and Script Tray's, and the panel scrolls inside it when taller; a second click brings it forward. With **Menu where you click**: the panel's `ContextMenuStrip`, opened through `NotifyIcon`'s own `ShowContextMenu` (called by reflection, with the panel menu set as `ContextMenuStrip` only for the call), the same path as a right-click. Like Script Tray, at the author's request. |
| Right-click | WinForms opens the `NotifyIcon.ContextMenuStrip`: the app menu, **Open Display Control** (BodyStrong) · separator · **Settings…** · **Check for Updates…** · separator · **Exit**. **Open Display Control** calls `TrayApplicationContext.ShowMainWindow`, which closes the panel, opens or restores the main window, and activates it. |
| Escape, a click outside the panel menu, or a switch to any window (the main window too) | Closes the panel menu. The window closes on Escape, its close button or a preset; a slider leaves it open. |

`TrayApplicationContext` owns the `NotifyIcon`, the app menu, the panel menu, the panel window and the main window. Closing the main window leaves the tray app running. **Exit** shuts down the app.

The panel menu works like Snapshot's tray menus: the panel is its single item (`ToolStripControlHost`), and it opens as the icon's `ContextMenuStrip`, so WinForms and Windows open it next to the icon and close it with the standard menu handling. The app has no show/dismiss logic of its own for menus. Earlier versions used a borderless popup that guessed when to close from focus changes and mouse polling, and kept breaking: closing as it opened, or closing while the main window was open. Don't go back to a window that closes by itself: `TrayDialog` is an ordinary window that closes only when asked (Escape, its close button, a preset), like Script Tray's picker. The menu's `Opening` event refreshes the monitors, and puts in a new panel when the scale has changed; the app menu fills itself again (`ThemedMenu.FitToScale`) when it opens at another scale; the window refreshes them as it opens and is closed when its display's scale, the theme or the language changes. A preset first closes the menu or window, then is applied. **Exit** is posted, so the menu is not disposed inside its own click.

After tray changes, check both a pinned icon and one in the hidden-icons flyout, each with the main window closed, open, and minimized. With each left-click setting, left-click to show the panel, then click outside (the menu only), press Escape, use the close button (the window only) and click the main window, in separate runs. Drag a slider and type a value in the panel. Right-click for the app menu, and check that **Open Display Control** reopens the main window.

## Data flow

```mermaid
flowchart TD
    Main["Program.Main<br/>single instance, show-window signal, crash reporting, UI sync context"] --> Tray["TrayApplicationContext<br/>tray icon, panel, app window, settings owner"]
    Tray --> Popup["TrayPanel in TrayDialog or a ContextMenuStrip (left click)<br/>presets, light and sliders per monitor"]
    Tray --> Window["MainForm<br/>display pages · Sync · Settings"]
    Window -- "IMainWindowHost" --> Tray
    Window --> Settings["SettingsPage → AppSettings → SettingsStore (settings.ini)"]
    Popup --> Control["FeatureControl<br/>− UnitSlider + value"]
    Window --> Control
    Window --> SyncPage["SyncPage<br/>calibrate: SetWithoutSync, save match points"]
    SyncPage --> Profile
    Control -- "Set(id, feature, value)" --> Service["MonitorService (UI side)<br/>validates, updates snapshot, raises ValueChanged"]
    Service -- "TargetsFor: followers' levels" --> Profile["SyncProfile<br/>match points per feature (settings.ini)"]
    Service -- "LatestValueQueue: newest value per monitor+feature" --> Worker["Worker thread<br/>one hardware call at a time"]
    Worker --> Ddc["dxva2: SetVCPFeature / GetVCPFeatureAndVCPFeatureReply"]
    Worker --> Wmi["WMI root\\WMI: WmiMonitorID, WmiMonitorBrightness(Methods)"]
    Worker -- "MonitorsChanged / WriteFailed, posted to the UI thread" --> Popup
    Worker --> Window
```

A DDC/CI call goes over the display cable and takes tens of milliseconds, far slower than a slider drag produces values. So `Set` updates the in-memory snapshot and every open view immediately, and the worker writes only the newest pending value per monitor and feature. Two writes never overlap, and a refresh never destroys a physical-monitor handle that a write is using.

**Sync.** Only brightness syncs. One unit is a different amount of light on each monitor model, so sync does not copy numbers. The user saves *match points* (the levels at which the monitors looked the same) on the Sync page, whose sliders call `SetWithoutSync`. Everywhere else `Set` asks `SyncProfile.TargetsFor` where the other monitors should be: piecewise-linear through the (source level, follower level) pairs of the saved points, continued past the ends with the nearest segment's slope and clamped to the follower's range; with a single point that is a constant offset. Any monitor can lead, followers already at their target are not written, locked followers and followers whose light is off are skipped, and the follower writes go through the same latest-value queue as the leader's.

**Locks and lights.** A lock (`FeatureLocks`, per monitor id and feature) makes `SetWithoutSync` ignore the change and disables the control. Switching a light off stores the current brightness in `LightsOff` and writes 0; on writes the stored level back. Both go around the lock on purpose, so a locked level is exactly what the light returns to. Raising the brightness by hand while a light is off forgets the stored level.

**Presets.** `ApplyPreset` hands the arrangement to the worker, like any other hardware call. There `DisplayLayout.Apply` asks Windows for it: Extend and Duplicate are Windows' own topologies; "only one display" supplies a single path to that display and lets Windows fill in its modes from what it remembers for that display alone. Then each display that is on gets the preset's resolution for it (all of them with Leave as is and Extend, the one left on with "only", none with Duplicate, where Windows picks a resolution every display offers), set with `CDS_UPDATEREGISTRY`, which Windows saves for the current arrangement only, so going back to Extend also brings back the resolutions and positions it had. After its resolution, each of those displays gets the preset's scale, through the undocumented `DisplayConfigSetDeviceInfo` request that Settings → Display uses (type −4, counted in steps from the scale Windows recommends; the smallest step is 100%). Which scales a display takes depends on its resolution, so a scale it refuses is reported like a resolution it doesn't offer. Windows keeps the scale per display, not per arrangement, so it does not come back with Extend. The worker waits 2 s for the displays to settle (some don't answer DDC/CI at once), refreshes, and only then, on the UI thread, switches the lights of the displays that are on now. A preset that leaves the displays and resolutions as they are only switches the lights, at once. The lights are switched even when Windows refuses the arrangement; the refusal is shown as a notification. A preset asked for while another waits replaces it. Monitor ids come from the same device interface names in both APIs, so a preset finds its display by `MonitorInfo.Id`. Which preset is in use is worked out from the displays that are on, not remembered (`DisplayPreset.IsInUse`: the arrangement, where mirrored displays share their bounds, each resolution and scale, and the lights), so it stays right after a change made in Windows or a restart; when several match, `MonitorService.ActivePreset` prefers the one applied last.

**Estimated nits.** Monitors don't report how much light a brightness level gives. `EdidInfo` reads the CTA-861 HDR static metadata block (peak = 50·2^(CV/32) nits, black = peak·(CV/255)²/100), which HDR-capable monitors include; the user can override the peak per monitor. `Luminance` then assumes a straight line from black at 0 to the peak at the maximum. "Start from estimates" writes two brightness match points from that line (all at 0; the dimmest monitor's peak), so sync follows the estimates until the user saves better points by eye. Contrast has no physical scale, so it gets no estimate.

Win32 and WMI describe the same monitor with different strings (`\\?\DISPLAY#GSM77F0#…#{guid}` vs `DISPLAY\GSM77F0\…_0`); `MonitorIds` reduces both to one id, which is how a monitor gets its friendly name and how a laptop panel is matched to its WMI brightness control.

## Directory placement patterns

```text
# Depth ladder — start flat, escalate one level only when a real sibling appears.
# Files are grouped by responsibility only once two or more of them share one;
# a folder with a single real file should not exist. One top-level type per file,
# named after the file.
#
# Dependency flow is one-way:
#   Program → Tray → Views / Settings → Monitors / Ui → Common

[Project Root]/
├── src/
│   ├── Program.cs                      # Entry point: single-instance mutex, "show window" signal from a second launch, unhandled-error log + message, UI synchronisation context
│   ├── AssemblyInfo.cs                 # Exe version/product details shown in Explorer; version comes from AppInfo.Version
│   │
│   ├── Common/                         # Shared building blocks with no feature logic of their own
│   │   ├── AtomicSettingsFile.cs       # Stages each settings write beside the destination before replacing it
│   │   ├── AppInfo.cs                  # App name (mutex, registry value, AppData folder), version, repository URL, settings and crash-log paths, --background argument — the one place to rename or version the app
│   │   ├── NativeMethods.cs            # All user32/shcore/dwmapi/uxtheme/dxva2 P/Invoke declarations
│   │   ├── DisplayScale.cs             # Live DPI factor of the display windows open on, for sizes written in pixels
│   │   ├── Elevation.cs                # Windows consent, restart flag and single-instance permissions (from Snapshot)
│   │   ├── Loc.cs                      # English/Thai strings, one row per key so a translation can't be half-missing
│   │   └── MouseWheelRedirect.cs       # Sends the wheel to the control under the pointer, not the focused one
│   │
│   ├── Monitors/                       # Reading and changing monitor settings; no UI
│   │   ├── MonitorInfo.cs              # MonitorInfo snapshot (+ MonitorFeature, MonitorBackend, FeatureRange)
│   │   ├── MonitorService.cs           # Enumerates monitors and owns the worker thread that talks to the hardware
│   │   ├── WmiMonitors.cs              # Friendly names for all monitors; brightness of built-in panels
│   │   ├── MonitorIds.cs               # One id from either a Win32 interface name or a WMI instance name
│   │   ├── LatestValueQueue.cs         # Pending writes that keep only the newest value per key
│   │   ├── SyncProfile.cs              # Brightness sync on/off and match points; maps a leader's level to each follower's
│   │   ├── DisplayPreset.cs            # A named preset (+ PresetLayout, PresetLight): displays on, a resolution and scale per display (PresetResolution), light, shortcut
│   │   ├── DisplayLayout.cs            # Windows display configuration: extend, duplicate, only one display, resolution, scale; lists a display's resolutions
│   │   ├── FeatureLocks.cs             # Which settings are locked on which monitor
│   │   ├── EdidInfo.cs                 # EDID parser: maker, product, model name, year, HDR peak/black luminance
│   │   └── Luminance.cs                # Peak overrides; level ↔ estimated nits; estimated match points
│   │
│   ├── Ui/                             # Fluent-style building blocks shared by every window; no feature logic (ported from Snapshot, see DESIGN.md)
│   │   ├── Theme.cs                    # Light/dark (App theme setting or Windows) + accent, palette, Windows 11 type ramp, DWM title bar/corners, rounded drawing
│   │   ├── Glyphs.cs                   # Segoe Fluent Icons / MDL2 code points by name
│   │   ├── ThemedForm.cs               # Base window: theme colours, Fluent title bar, the exe's icon, reports a move to a display with another scale
│   │   ├── ThemedButton.cs             # Standard / accent / subtle button with optional icon and selected state (also nav items)
│   │   ├── ToggleSwitch.cs             # On/off switch (a CheckBox underneath)
│   │   ├── InputFrame.cs               # Rounded text-field frame with the accent underline around a borderless TextBox
│   │   ├── NumberBox.cs                # Digits-only box with a range; arrow keys step by 1, the wheel never changes it
│   │   ├── ThemedComboBox.cs           # Drop-down list painted in the theme; the wheel scrolls the page unless it is open
│   │   ├── ThemedMenu.cs               # Context menu in the Windows 11 style with icon glyphs (the Presets rows' More menu)
│   │   ├── StackPanel.cs               # Scrolling column for pages
│   │   ├── SettingCard.cs              # One settings row: icon, title, description, editor on the right
│   │   ├── CardPanel.cs                # Rounded card that hosts other controls
│   │   ├── DetailsTable.cs             # Card of label/value rows with selectable values (Details, reported luminance)
│   │   ├── WrappingLabel.cs            # Label that grows to fit wrapped text inside a StackPanel
│   │   └── TextLabels.cs               # Page title, section header and note labels
│   │
│   ├── Views/                          # Windows and controls that show monitors
│   │   ├── UnitSlider.cs               # Owner-drawn slider: 1 unit per arrow key, 10 per page key, ignores the wheel, accessible value
│   │   ├── FeatureControl.cs           # − slider + value box for one monitor feature; follows changes from other windows
│   │   ├── TrayPanel.cs                # Left-click tray panel (preset buttons, light switches, Overview sliders) and the menu that hosts it
│   │   ├── TrayDialog.cs               # The tray panel in a 440 × 520 window centred on the screen, with a close button (the left click's default)
│   │   ├── MainForm.cs                 # App window: navigation pane (Overview, displays, Presets, Sync, Settings) and the display page (light, picture, colour, estimated brightness, details)
│   │   ├── IMainWindowHost.cs          # What the app window needs from the running app (implemented by TrayApplicationContext)
│   │   ├── SyncPage.cs                 # Brightness sync in three steps: per-monitor sliders that move one monitor at a time, save/remove match points, on/off
│   │   ├── PresetsPage.cs              # List of presets (Apply, More menu, details) and the editor that saves with Save
│   │   ├── OverviewPage.cs             # Every monitor with its light switch and the chosen sliders; the choice also drives the tray panel
│   │   ├── FeatureCards.cs             # Slider cards and "Lock all" section headers shared by the Overview and a display's page
│   │   ├── LightSwitch.cs              # Light on/off switch for one monitor
│   │   ├── MatchPatternForm.cs         # Full-screen test pattern on one monitor (+ TestPattern) with that monitor's controls and save buttons
│   │   └── MatchSession.cs             # Opens a pattern window on every controllable monitor and keeps them in step; ends if monitors change
│   │
│   ├── Settings/                       # Everything the user can configure
│   │   ├── AppSettings.cs              # AppSettings and SettingsStore, the INI reader/writer that repairs bad values
│   │   ├── SettingsPage.cs             # App window → Settings: language, theme, left click, Start when Windows starts, About; applied as soon as changed
│   │   ├── LeftClickAction.cs          # What a left click on the tray icon shows: the centred window or the menu
│   │   └── StartupRegistration.cs      # "Start with Windows" via the HKCU Run key (registry is the single source of truth)
│   │
│   └── Tray/                           # The always-running shell of the app
│       ├── TrayApplicationContext.cs   # Routes tray clicks to the panel (left) or the app menu (right), owns and saves the settings
│       ├── TrayIcons.cs                # App icon (monitor with a half-lit screen) drawn at runtime at the exact tray size
│       ├── UpdateChecker.cs            # "Check for Updates": asks the GitHub releases API on click only, compares with AppInfo.Version, finds the installer + SHA256SUMS
│       └── UpdateInstaller.cs          # In-app update: download, SHA-256 check, start the installer in update mode, quit once it is running
│
├── tests/
│   └── SelfTests.cs                    # Console harness: asserts logic, reads (never writes) real monitors, renders forms to tests/out/*.png; run with `build.ps1 -Test`
│
├── assets/
│   ├── DisplayControl.ico              # Exe and installer icon (16–256 px), same design as TrayIcons.DrawAppIcon, committed
│   ├── make-icon.ps1                   # Regenerates DisplayControl.ico; run only when the design changes
│   └── DisplayControl.manifest         # Embedded app manifest: per-monitor-v2 DPI, asInvoker, Windows 10/11
│
├── installer/
│   └── DisplayControl.iss              # Inno Setup script: all-users install (Program Files by default, asks for admin), removes an older per-user copy, Start menu, optional startup, uninstaller → dist/
│
├── .github/
│   ├── workflows/ci.yml                # Self-tests + build on every push and pull request
│   ├── workflows/release.yml           # On a v* tag: test, build exe + installer, SHA256SUMS, GitHub release
│   └── ISSUE_TEMPLATE/                 # Bug report (asks for version, Windows, monitors and connections, crash log) and feature request
│
├── build.ps1                           # Compiles src/**/*.cs → DisplayControl.exe (or tests → SelfTests.exe with -Test; -Output to build elsewhere)
├── docs/
│   ├── preview.png                     # App screenshot shown in the README
│   ├── quick-use.png                   # Quick interaction illustrated in the README
│   ├── overview.md                     # Thai summary of AGENTS.md and ARCHITECTURE.md; not a source of truth
│   └── shared-code.md                  # File ownership and parity across the three apps
│
├── scripts/
│   └── check-shared.ps1                # Checks shared file contents across the three apps
│
├── README.md · CHANGELOG.md · PRIVACY.md · RELEASING.md · LICENSE
├── AGENTS.md                           # Agent workflow, required reads and verification; CLAUDE.md imports it
├── CLAUDE.md                           # @AGENTS.md
├── ARCHITECTURE.md                     # Authoritative file-placement and data-footprint rules
├── DESIGN.md                           # Visual design rules shared with the author's other Windows/macOS apps (identical in both repositories)
└── .gitignore                          # Ignores build outputs: DisplayControl.exe, tests/out, the test executable, dist/
```

**Adding a feature:** put it in the folder that owns its responsibility; create a new folder only when two or more files would share a responsibility no existing folder owns. Anything used by two or more feature folders moves to `Common/`. Every user-visible string goes through `Loc.T` and must exist in both languages (the self-test scans the source and fails otherwise).

## Runtime footprint

Settings writes use a temporary `settings.ini.<id>.tmp` file beside the destination. The previous settings stay readable if replacement fails. A process stopped during the write can leave its staging file.

Where the tool reads, writes or registers anything once it is running. This is the complete list.

```text
# Files on disk

%APPDATA%\
└── Display Control\
    ├── settings.ini                    # Key=Value lines: Language; Theme; RunAsAdministrator; LeftClick=Dialog|Menu; Sync.Brightness=True|False; one SyncPoint.Brightness=<monitor id>:<level>|… line per match point;
                                        # Lock.<monitor id>=<Feature>,…; Overview=<Feature>,…; LightOff.<monitor id>=<level>; LightsShortcut=<Keys value, 0 = none>;
                                        # PeakNits.<monitor id>=<nits> for each peak the user entered;
                                        # one Preset=<layout>|<light>|<resolutions>|<shortcut>|<monitor id>|<monitor name>|<name> line per preset (at most 8);
                                        # <resolutions> is <width>x<height>[x<scale %>]@<monitor id>@<monitor name> per display, joined by ;
                                        # (0x0 leaves the resolution as is; the scale is written only when set, so presets without one stay readable by 1.6.0).
                                        # Written when a setting or sync changes; unreadable lines (or points) are dropped, sync without points stays off
    └── crash.log                       # Written only after an unexpected error (time, version, Windows version, stack trace);
                                        # started afresh once it passes 256 KB; never sent anywhere

[Wherever DisplayControl.exe is placed]/  # Portable copy: anywhere. Installer: C:\Program Files\Display Control\ by default (asks for admin);
                                        # another folder can be chosen on the first install, and updates keep it. There is no per-user install:
                                        # a copy in %LOCALAPPDATA%\Programs from an older installer is uninstalled by the next one
├── DisplayControl.exe                  # Reads no sidecar files
├── LICENSE.txt                         # Installer only
└── unins000.exe / .dat                 # Installer only: the uninstaller
```

```text
# Registered with Windows

HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run
└── Display Control = "<path>\DisplayControl.exe" --background
                                        # Written only while "Start when Windows starts" is on (or the installer's startup task); unticking or uninstalling deletes the value

HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Uninstall\{7A3C82BF-…}_is1
                                        # Installer only: the "Installed apps" entry, removed by the uninstaller

# Process-scoped — released on exit

Windows session/
├── Notification-area icon              # NotifyIcon with the menu
├── Named mutex "Display Control.SingleInstance"   # A second launch exits…
├── Named event "Display Control.ShowWindow"       # …after signalling the running copy to show its window (not when started with --background)
├── Named mutex "Display Control.Updating"         # Created by the installer in update mode once it runs (past UAC); the app quits when it appears,
│                                       # the installer waits up to 30 s for "Display Control.SingleInstance" to go, installs, and restarts the app as the user
├── Physical-monitor handles (dxva2)    # Re-created on every refresh, destroyed on refresh and exit
└── Memory only                         # One MonitorInfo snapshot per monitor
```

| Touches | How |
| --- | --- |
| Administrator mode | On approval, Windows starts a new copy of Display Control with administrator rights |
| Monitors | Reads brightness/contrast and the resolutions each display offers on every refresh (app start, opening the tray panel, Refresh/F5). Writes only when the user moves a control or applies a preset, and only the values chosen. Values live in the monitor and stay after the app exits |
| Display arrangement | Only when a preset that changes the displays is applied: which displays are on, their resolutions and their scale, through `SetDisplayConfig`, `ChangeDisplaySettingsEx` and `DisplayConfigSetDeviceInfo`. Windows saves them in its own display configuration (as it does for Settings → Display), and they stay after the app exits |
| Windows services | WMI `root\WMI` (monitor names; built-in panel brightness) |
| Registry (read only) | `HKLM\SYSTEM\CurrentControlSet\Enum\DISPLAY\…\Device Parameters\EDID` on every refresh |
| Network | Only when the user clicks **Check for Updates**: one HTTPS GET to `api.github.com/repos/thanaphatpanmas/display-control/releases/latest`. If an installed copy accepts the update, it downloads `SHA256SUMS.txt` and the installer from this repository's release (redirected to GitHub's download host over HTTPS) and runs it with `/UPDATE=1`; a portable copy opens the release page instead |

**Not used:** background network access, telemetry, gamma ramps. Installer downloads use one folder per attempt below %TEMP%\Display Control-Update and remove partial or mismatched downloads when possible.

## Uninstall

Installed with the installer: **Settings → Apps → Installed apps → Display Control → Uninstall** (removes the exe, shortcuts and the Run value). Portable copy:

1. Turn off "Start when Windows starts" in the app's Settings page (removes the Run value), then exit from the tray icon.
2. Delete `DisplayControl.exe`.
3. Optionally delete `%APPDATA%\Display Control`.

## Decisions and limits

- **Run as administrator** is off by default. Turning it on asks for Windows consent and restarts Display Control when approved. Declining from Settings turns the switch off. Turning the setting off takes effect the next time the app starts. Providing credentials for another account uses that account’s profile.
- **Hardware control only.** Brightness below the monitor's own minimum (software dimming with an overlay or gamma) is not done; the value range is whatever the monitor reports (usually 0–100).
- **DDC/CI needs a path to the monitor.** Some docks, KVM switches, DisplayLink adapters and TVs don't pass it through; those monitors are listed as "No control". The monitor's own OSD setting must be on.
- **Sync is only as good as the match points.** They are judged by eye; the app interpolates between them but cannot measure light. Match points remember monitors by Windows' device id, which can change when a monitor moves to another port; a point that no longer includes a connected monitor simply doesn't move it (save new points).
- **Nits are estimates.** The EDID peak describes HDR content and is often above real SDR brightness, many monitors don't report it at all, and real panels don't rise in a straight line. The numbers are a starting point; only a colorimeter measures light.
- **RGB gains depend on the monitor's colour mode.** Some monitors only apply them in a "User" colour preset (VCP `0x14`); the app does not change the preset. If a gain slider has no visible effect, switch the monitor to its User/Custom colour mode in its own menu.
- **Contrast is external-only.** Built-in laptop panels expose brightness through WMI but no contrast.
- **Values are re-read, not watched.** Changes made with the monitor's buttons show up on the next refresh (opening the tray panel does one).
- **Mirrored outputs** share one Windows monitor handle; they are matched to their physical monitors by order.
- **The Presets editor saves with a button.** DESIGN.md applies changes at once; a preset is a set of linked choices (displays and their resolutions, a shortcut that must not clash) used as one, so it is edited on a copy and stored by Save, which checks the name and shortcut first. Delete asks first, as DESIGN.md asks before deleting user data.
- **A preset's scale uses an undocumented Windows request**, the one Settings → Display uses, because Windows has no documented way to set a display's scale. A Windows update could change it; the self-tests check, read-only, that its steps still give each display the scale Windows reports. Custom scaling (Settings → Accessibility → Text size, or a custom percentage that needs signing out) is not set.
- **Presets don't switch monitors off.** "Only one display" stops the signal to the others, which then go to sleep on their own; the light of a preset is brightness 0, like the light switch. Under Microsoft Remote Desktop, Windows shows a virtual display, so presets matter for remote tools that capture the real screen (RustDesk, Parsec, AnyDesk and the like).
- **Layouts follow the display scale.** The main window rebuilds after it moves between different scales. The tray window closes on a scale change, and the tray menus size their contents when opened.
- Requires Windows 10 1703 or later (per-monitor v2 DPI awareness, declared in `assets/DisplayControl.manifest`).
- **Unhandled errors** on the UI thread are logged and shown, and the app keeps running; errors on other threads are logged and shown before the process ends.
- **Not code-signed yet**, so SmartScreen warns on first download; see RELEASING.md for signing options.

## Performance

The monitor worker sleeps between requests. Opening the tray controls refreshes the connected displays on the worker so changes from a monitor's buttons can appear. The tray reuses a pending refresh, an active refresh or a preset's final refresh. A manual refresh can queue a follow-up read. When a refresh returns identical readings, the UI keeps the current page and controls. The first result and changes in values, capabilities or display layout still notify views.

Measure time to show the tray controls separately from time to receive fresh readings. Record the number of connected displays and their backends. DDC/CI and WMI latency vary by display and driver. Use read-only refreshes for automated measurements.

## Testing

```powershell
.\build.ps1 -Test
```

Runs `tests/SelfTests.cs` without touching the mouse or keyboard and without changing any monitor: id matching between Win32 and WMI names, the latest-value queue, EDID parsing (synthetic EDIDs) and nits estimates, sync mapping (offset, interpolation, extrapolation, clamping, both directions) and how the service applies it, settings round-trip and repair (including match points), language-key coverage (both ways), release-tag parsing, slider steps and clamping, the service's validation rules, a read-only refresh of the real monitors (listed in the output), and locks and light on/off (including sync skipping them and the shortcut toggling all), presets (settings round-trip and repair, resolution and scale per display, lights-only presets, the Presets page (list, order, details, editor choices, Save and Cancel, shortcut clashes), a read-only check that the display configuration names displays by the same ids and that its scale steps give the scale each display has), rendering of the app window (Overview, display pages scrolled screen by screen, locked sliders, the Sync page, Presets, Settings), every test pattern, the tray panel, its window (layout, close button, the app's icon) and the tray icon in both languages and both themes to `tests/out/*.png` for visual inspection (forms are shown far off-screen without activation and captured with PrintWindow), and a language change rebuilding the window on the same page.

Not covered automatically: actual brightness/contrast writes to a monitor, applying a preset that changes the displays, the resolution or the scale (it would change the real displays), the preset shortcuts, clicking through the app window, the tray click and focus behaviour, the global lights shortcut, Start when Windows starts, the live update request (exercised by hand against a real release: download + checksum, and the installer's update mode with UAC) and the installer — try these by hand after a change. CI runs the same self-tests on `windows-latest` for every push.

## Build

```powershell
.\build.ps1                       # DisplayControl.exe in the repository root
.\build.ps1 -Output dist\x.exe    # elsewhere, e.g. while DisplayControl.exe is running
ISCC installer\DisplayControl.iss # installer → dist\ (needs Inno Setup 6)
```
