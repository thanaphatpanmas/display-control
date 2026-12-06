// What the app window needs from the running app (implemented by the tray context, which owns the settings).
interface IMainWindowHost
{
    AppSettings Settings { get; }
    void ApplySettings(AppSettings settings);
    bool SetRunAsAdministrator(bool enabled);
    void CheckForUpdates();
}
