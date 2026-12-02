using System;
using System.IO;

static class AppInfo
{
    public const string Name = "Display Control";

    // The one place to bump the version: the exe's file version, the installer and the release tag all follow it.
    public const string Version = "1.4.2";

    public const string RepositoryOwner = "thanaphatpanmas";
    // The release's installer is <prefix><version>.exe (OutputBaseFilename in the installer script).
    public const string InstallerPrefix = "DisplayControl-Setup-";
    public const string RepositoryName = "display-control";

    // Passed by the Run key so a sign-in starts the app in the tray without opening the window.
    public const string BackgroundArgument = "--background";

    public static string RepositoryUrl
    {
        get { return "https://github.com/" + RepositoryOwner + "/" + RepositoryName; }
    }

    public static string SettingsFolder
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name); }
    }

    public static string SettingsFilePath
    {
        get { return Path.Combine(SettingsFolder, "settings.ini"); }
    }

    public static string CrashLogPath
    {
        get { return Path.Combine(SettingsFolder, "crash.log"); }
    }
}
