# Changelog

All notable changes are listed here. Versions follow [Semantic Versioning](https://semver.org/). The release workflow copies the section for the tagged version into the GitHub release notes.

## [Unreleased]

- Keep the previous settings file if saving is interrupted or Windows cannot replace it.
- Give each installer download its own temporary folder and remove partial downloads on failure.

## [1.9.0] - 2026-12-06

- Choose **Run as administrator** in Settings to restart Display Control with administrator rights.
- Reuse an in-progress display refresh when the tray controls open, and keep the current page when the readings match.
- Give open drop-downs a rounded, themed border and more space around each option.
- Keep dialog header buttons square on hover and add space between the title and controls.

## [1.8.1] - 2026-12-04

- The right-click menu follows the display's scale: after you change the scale in Windows it opens at the new size, without restarting Display Control

## [1.8.0] - 2026-12-04

- **Left-click opens the quick controls in a window in the centre of the screen**, with a close button at the top right: preset buttons, light switches and sliders. Settings → **When the icon is clicked** shows them as a menu where you click instead
- Right-clicking the tray icon shows only **Open Display Control**, **Settings…**, **Check for Updates…** and **Exit**; they are no longer at the bottom of the quick controls
- Every window shows the Display Control icon, in Alt+Tab too

## [1.7.1] - 2026-12-04

- Left-clicking the tray icon now opens the tray panel, the same as right-clicking. Open the app window with **Open Display Control** in the panel

## [1.7.0] - 2026-12-03

- **Presets set the scale too**: a preset can now set each display's scale (100% to 500%, as in Settings → Display), with or without its resolution. For remote access, "Remote" = only one display at 300%, light off. Windows offers the larger scales only at higher resolutions, and a display keeps its scale until something changes it, so give the preset you switch back with ("Home") a scale as well
- The hand pointer over buttons, drop-downs and switches is now Windows' own, so it no longer shrinks on a display scaled above 100% or ignores the pointer size you chose

## [1.6.0] - 2026-12-03

- **Presets**: save a set of display changes under a name and apply it in one click from the tray panel (whose buttons share its width and mark the preset in use), its own keyboard shortcut or the new Presets page, which lists them in the order you choose (the tray panel follows it; open a row for its details) and edits one at a time with Save and Cancel. A preset can switch the displays to Extend, Duplicate or only one display, set the resolution of each display, with Extend too (for example 3840 × 2160 → 1920 × 1080), and switch the light off or on. For remote access: "Remote" = only one display, 1920 × 1080, light off; "Home" = Extend, light on. Windows remembers each arrangement, so Extend brings back the positions and resolutions you had

## [1.5.1] - 2026-12-03

- **Light off only sets brightness 0 again**: Display Control no longer switches displays off or puts a black cover over them. Some monitors dropped off Windows for a moment when they were switched back on, and the cover also blacked out what a remote-desktop session sees

## [1.5.0] - 2026-12-03

- **Light off switches the display off** where the monitor allows it over DDC/CI (its power mode), so the backlight goes dark and stops using power, as on a Mac. Light on wakes it and brings back its brightness. These displays no longer get the black cover, so a remote-desktop session still sees their screen. Monitors that can't be switched off keep brightness 0 and the black cover

## [1.4.2] - 2026-12-03

- Right-clicking the tray icon while the app window is open no longer closes the tray panel and brings the window to the front

## [1.4.1] - 2026-12-03

- The tray panel is now a real tray menu, like Snapshot's: Windows opens it next to the icon and closes it on Esc, a click elsewhere or a switch to another window. It no longer closes on its own, with or without the app window open
- The installer installs into `C:\Program Files\Display Control` by default (you can still pick another folder on the first install) and asks for administrator rights; the "only for me" install into your user folder is gone. A copy an older installer put in `%LOCALAPPDATA%\Programs` is uninstalled during the upgrade, and "Start when Windows starts" is kept
- Fixed a crash when the app was closed (for example by the installer) while it was reading the displays

## [1.4.0] - 2026-12-03

- Opening the tray panel no longer makes it flicker
- **Updates install from inside the app**, like Snapshot: Check for Updates downloads the new installer, verifies its SHA-256 against the release's SHA256SUMS.txt, installs over the current version and restarts Display Control. Settings are kept. Portable copies still open the download page

## [1.3.0] - 2026-12-03

- **Light off turns the display black**: a black cover goes over the display on top of brightness 0, so it shows nothing, like a switched-off screen. Clicks pass through it; switch the light back on from the tray panel, the app window or the shortcut
- **App theme** under Settings: Use system setting, Light or Dark. The open windows switch at once
- Text and spacing now match Windows Settings at any scale: the app reads each display's current scale instead of the one from when you signed in, so it no longer opens too small after a scale change, and the window rebuilds for a display with another scale when you drag it there. Type sizes follow the Windows 11 ramp (14 px text, 28 px page titles)
- The tray panel no longer closes the moment it opens after a right-click

## [1.2.1] - 2026-12-02

- Left-click the tray icon to open or restore Display Control. Right-click opens the quick controls and keeps the Windows hidden-icons flyout open.

## [1.2.0] - 2026-12-02

- **Overview** page, where the window now opens: every display with the sliders you choose to show (brightness by default; contrast and colour can be added). The tray panel shows the same sliders
- **Light on/off** for each display on the Overview, its own page and the tray panel: off sets brightness to 0, on brings back the brightness it had (remembered across restarts)
- **Keyboard shortcut** that switches every display's light off, or back on if any is off, from anywhere: `Ctrl + Alt + L` by default, changeable under Settings → Keyboard shortcut
- The tray icon's screen goes dark while a display's light is off, and its tooltip names those displays
- **Locks**: a lock button on every slider and a "Lock all" switch on the Picture and Color sections of a display's page. A locked setting can't be changed by accident and doesn't follow sync; the light switch still works and brings back the locked level
- Sync is now brightness only, and the Sync page explains how it works and walks through it in three steps. Contrast and colour sync are gone (saved contrast/colour match points are dropped); the test patterns still help match them by eye
- Right-clicking the tray icon opens the same slider panel as a left click, instead of a menu; Sync and Test Patterns moved out of it, Check for Updates stays

## [1.1.0] - 2026-12-02

- Windows 11 look throughout, following the Windows light/dark mode and accent colour: app window, tray panel, tray menu and the test-pattern controls
- New app window layout: every display, Sync displays and Settings in a navigation pane; each display's picture, colour, estimated brightness and details as cards
- Settings moved into the app window and apply immediately, with an About section (version, Check for Updates, website)
- New app and tray icon: a monitor instead of a sun, since the app controls more than brightness
- The project moved to [github.com/thanaphatpanmas/display-control](https://github.com/thanaphatpanmas/display-control); Check for Updates looks there

## [1.0.0] - 2026-11-29

First public release.

- Brightness for every connected monitor: external monitors over DDC/CI, laptop screens through Windows (WMI)
- Contrast and red/green/blue gain for external monitors that support them, each with its own sync
- One-unit steps everywhere: arrow keys, `−`/`+` buttons, or type an exact value; `Page Up`/`Page Down` step by 10
- Tray panel with a brightness slider per monitor; app window with brightness, contrast and monitor details (resolution, scale, refresh rate, position, rotation)
- Sync displays: save match points where the monitors look the same, then moving one moves the others along the line through those points; brightness and contrast separately, switchable from the tray
- Test patterns on every display at once (white, middle gray, dark gray, gray steps, contrast check, red, green, blue), each with that display's brightness and contrast controls and buttons to save match points
- Estimated brightness in nits next to each brightness slider, from the monitor's reported HDR peak (EDID) or a peak you enter; "Start from estimates" creates brightness match points from it
- Monitor model, maker code and year from the EDID in the details
- The mouse wheel never changes a slider or value box, so scrolling can't change a setting by accident
- Changes made in one window show up in the other immediately
- Start when Windows starts (in the background, without opening the window)
- English and Thai interface
- "Check for Updates" in the tray menu
- Unexpected errors are written to `%APPDATA%\Display Control\crash.log` and shown instead of closing silently
- Installer (per-user, no administrator rights) and portable exe
