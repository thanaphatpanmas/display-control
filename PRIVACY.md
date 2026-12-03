# Privacy

Display Control runs entirely on your computer.

- **No telemetry, analytics, accounts or ads.** Display Control sends nothing about you or your monitors anywhere.
- **Monitors:** brightness and contrast are read from and written to your monitors over the display cable (DDC/CI), as is the power mode when you switch a display's light off or on, or through Windows (WMI) for a laptop's built-in screen. The values are stored in the monitors, not by the app.
- **Network:** the only connections Display Control makes are when you click **Check for Updates**. It requests `https://api.github.com/repos/thanaphatpanmas/display-control/releases/latest`; if you then choose to install the update, it downloads the installer and its checksum file from this project's GitHub release. GitHub sees your IP address, like any web request, and Display Control sends nothing else.
- **Files Display Control keeps:** `%APPDATA%\Display Control\settings.ini` (your language, the sync match points and any peak brightness you entered, each stored with Windows' id for the monitor), and the downloaded installer in `%TEMP%\Display Control-Update` after an update
- **Monitor information:** the model, maker code, year and reported luminance are read from the EDID that Windows keeps in the registry. Nothing is written there. and `%APPDATA%\Display Control\crash.log` (written only after an unexpected error, kept under 256 KB, never sent anywhere). If you share the log in an issue, check it first: it contains file paths from your PC.

Questions: [open an issue](https://github.com/thanaphatpanmas/display-control/issues).
