# Privacy

Display Control runs entirely on your computer.

- **No telemetry, analytics, accounts or ads.** Display Control sends nothing about you or your monitors anywhere.
- **Monitors:** brightness and contrast are read from and written to your monitors over the display cable (DDC/CI), or through Windows (WMI) for a laptop's built-in screen. The values are stored in the monitors, not by the app.
- **Network:** the only connections Display Control makes are when you click **Check for Updates**. It requests `https://api.github.com/repos/thanaphatpanmas/display-control/releases/latest`; if you then choose to install the update, it downloads the installer and its checksum file from this project's GitHub release. GitHub sees your IP address, like any web request, and Display Control sends nothing else.
- **Display arrangement:** when you apply a preset that changes the displays, Display Control asks Windows to switch displays on or off and change the resolution and scale. Windows saves this in its own display settings, as it does when you change them in Settings → Display.
- **Files Display Control keeps:** `%APPDATA%\Display Control\settings.ini` (your language, administrator mode, the sync match points and any peak brightness you entered, each stored with Windows' id for the monitor, and your presets with the name and id of their display), `%APPDATA%\Display Control\crash.log` (written only after an unexpected error, kept under 256 KB, never sent anywhere), and the downloaded installer in `%TEMP%\Display Control-Update` after an update. If you share the log in an issue, check it first: it contains file paths from your PC. Saving creates a temporary `settings.ini.<id>.tmp` beside the settings file. An interruption can leave the staging file on disk.
- **Administrator mode:** if enabled, Windows asks for consent to restart Display Control with administrator rights.
- **Monitor information:** the model, maker code, year and reported luminance are read from the EDID that Windows keeps in the registry. Nothing is written there.

Questions: [open an issue](https://github.com/thanaphatpanmas/display-control/issues).
