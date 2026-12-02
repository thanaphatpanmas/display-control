using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Owns everything that lives in the notification area: icon, the right-click slider panel, the app window
// and the lights shortcut. The icon's screen goes dark while a display's light is off.
class TrayApplicationContext : ApplicationContext, IMainWindowHost
{
    const int NotificationMilliseconds = 5000;
    // A click on the icon first closes an open panel (it loses focus); that same click must not reopen it.
    const int ReopenGuardMilliseconds = 300;

    readonly MonitorService service = new MonitorService();
    readonly NotifyIcon trayIcon = new NotifyIcon();
    readonly System.Drawing.Icon appIcon = TrayIcons.CreateAppIcon();
    readonly System.Drawing.Icon lightsOffIcon = TrayIcons.CreateAppIcon(true);
    readonly GlobalHotkey lightsHotkey = new GlobalHotkey();
    AppSettings settings;
    TrayPopupForm popup;
    MainForm mainForm;
    DateTime popupHiddenAt = DateTime.MinValue;

    public TrayApplicationContext(bool showWindow)
    {
        settings = SettingsStore.Load();
        Loc.Language = settings.Language;
        UseLiveSettings();
        service.SettingsChanged += delegate
        {
            SaveSettings();
            ShowLightState();
        };
        service.MonitorsChanged += ShowLightState;

        trayIcon.Icon = appIcon;
        trayIcon.Text = TrayTitle;
        trayIcon.MouseClick += OnTrayMouseClick;
        CreatePopup();
        trayIcon.Visible = true;
        lightsHotkey.Pressed += service.ToggleAllLights;
        RegisterLightsShortcut();

        service.Refresh();
        if (showWindow) ShowMainWindow();
    }

    protected override void ExitThreadCore()
    {
        trayIcon.Visible = false;
        trayIcon.Dispose();
        lightsHotkey.Dispose();
        if (mainForm != null) mainForm.Dispose();
        popup.Dispose();
        service.Dispose();
        appIcon.Dispose();
        lightsOffIcon.Dispose();
        base.ExitThreadCore();
    }

    static string TrayTitle
    {
        get { return AppInfo.Name + " " + AppInfo.Version; }
    }

    public void ShowMainWindow()
    {
        if (popup.Visible) popup.Hide();
        if (mainForm == null)
        {
            mainForm = new MainForm(service, this);
            mainForm.FormClosed += delegate
            {
                mainForm.Dispose();
                mainForm = null;
            };
            mainForm.Show();
        }
        if (mainForm.WindowState == FormWindowState.Minimized) mainForm.WindowState = FormWindowState.Normal;
        mainForm.Activate();
    }

    void CreatePopup()
    {
        popup = new TrayPopupForm(service);
        popup.OpenRequested += ShowMainWindow;
        popup.SettingsRequested += OpenSettings;
        popup.CheckUpdatesRequested += CheckForUpdates;
        popup.ExitRequested += ExitThread;
        popup.VisibleChanged += delegate { if (!popup.Visible) popupHiddenAt = DateTime.UtcNow; };
    }

    void OnTrayMouseClick(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) ShowMainWindow();
        else if (e.Button == MouseButtons.Right) ShowPopup();
    }

    void ShowPopup()
    {
        if (popup.Visible || (DateTime.UtcNow - popupHiddenAt).TotalMilliseconds < ReopenGuardMilliseconds) return;
        popup.ShowNear(Cursor.Position);
    }

    // The panel, the pages and the service share these objects, so a change made anywhere is the one that is saved.
    void UseLiveSettings()
    {
        service.Sync = settings.Sync;
        service.Luminance = settings.Luminance;
        service.Locks = settings.Locks;
        service.OverviewFeatures = settings.OverviewFeatures;
        service.LightsOff = settings.LightsOff;
    }

    void RegisterLightsShortcut()
    {
        if (!lightsHotkey.Register(settings.LightsShortcut))
            ShowNotification(Loc.T("notify.error"), string.Format(Loc.T("shortcut.taken"), ShortcutBox.Describe(settings.LightsShortcut)));
    }

    // Dark screen in the icon, and the tooltip names the displays, while any connected display's light is off.
    void ShowLightState()
    {
        string[] off = service.Monitors.Where(m => !service.IsLightOn(m.Id)).Select(m => m.Name).ToArray();
        trayIcon.Icon = off.Length > 0 ? lightsOffIcon : appIcon;
        string text = off.Length > 0 ? TrayTitle + "\n" + string.Format(Loc.T("light.offTooltip"), string.Join(", ", off)) : TrayTitle;
        // NotifyIcon.Text is limited to 63 characters.
        trayIcon.Text = text.Length > 63 ? text.Substring(0, 62) + "…" : text;
    }

    void OpenSettings()
    {
        ShowMainWindow();
        mainForm.ShowSettingsPage();
    }

    public AppSettings Settings
    {
        get { return settings; }
    }

    // Called by the Settings page on every change, which edits only the language and the shortcut; everything edited
    // elsewhere (sync, peak brightness, locks, overview, lights) stays the live one.
    public void ApplySettings(AppSettings changed)
    {
        bool languageChanged = changed.Language != settings.Language;
        bool shortcutChanged = changed.LightsShortcut != settings.LightsShortcut;
        changed.Sync = settings.Sync;
        changed.Luminance = settings.Luminance;
        changed.Locks = settings.Locks;
        changed.OverviewFeatures = settings.OverviewFeatures;
        changed.LightsOff = settings.LightsOff;
        settings = changed;
        Loc.Language = settings.Language;
        SaveSettings();
        if (shortcutChanged) RegisterLightsShortcut();
        if (!languageChanged) return;

        // Menus and windows are built with the language they started with; rebuild them once the current event has finished.
        SynchronizationContext.Current.Post(delegate
        {
            ShowLightState();
            popup.Dispose();
            CreatePopup();
            if (mainForm != null) mainForm.RebuildForLanguage();
        }, null);
    }

    void SaveSettings()
    {
        try
        {
            SettingsStore.Save(settings);
        }
        catch (IOException error)
        {
            ShowNotification(Loc.T("notify.error"), error.Message);
        }
        catch (UnauthorizedAccessException error)
        {
            ShowNotification(Loc.T("notify.error"), error.Message);
        }
    }

    void ShowNotification(string title, string message)
    {
        trayIcon.ShowBalloonTip(NotificationMilliseconds, title, message, ToolTipIcon.Info);
    }

    public void CheckForUpdates()
    {
        Task.Factory.StartNew(() => UpdateChecker.FetchLatest())
            .ContinueWith(task => ShowUpdateResult(task), TaskScheduler.FromCurrentSynchronizationContext());
    }

    void ShowUpdateResult(Task<UpdateChecker.Release> task)
    {
        if (task.IsFaulted)
        {
            ShowNotification(Loc.T("update.failed"), task.Exception.GetBaseException().Message);
            return;
        }
        UpdateChecker.Release release = task.Result;
        if (!UpdateChecker.IsNewerThanCurrent(release))
        {
            ShowNotification(AppInfo.Name, string.Format(Loc.T("update.upToDate"), AppInfo.Version));
            return;
        }
        string question = string.Format(Loc.T("update.available"), release.Version, AppInfo.Version);
        if (MessageBox.Show(question, AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            Process.Start(new ProcessStartInfo(release.PageUrl) { UseShellExecute = true });
    }
}
