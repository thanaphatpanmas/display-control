using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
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

    readonly MonitorService service = new MonitorService();
    readonly NotifyIcon trayIcon = new NotifyIcon();
    readonly System.Drawing.Icon appIcon = TrayIcons.CreateAppIcon();
    readonly System.Drawing.Icon lightsOffIcon = TrayIcons.CreateAppIcon(true);
    readonly GlobalHotkey lightsHotkey = new GlobalHotkey();
    readonly Dictionary<string, BlackoutForm> blackouts = new Dictionary<string, BlackoutForm>();
    AppSettings settings;
    ContextMenuStrip trayMenu;
    TrayPanel trayPanel; // created when the menu first opens
    MainForm mainForm;
    bool isUpdating;

    public TrayApplicationContext(bool showWindow)
    {
        settings = SettingsStore.Load();
        Loc.Language = settings.Language;
        Theme.Choice = settings.Theme;
        Theme.Refresh();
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
        CreateTrayMenu();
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
        trayMenu.Dispose();
        foreach (BlackoutForm blackout in blackouts.Values) blackout.Dispose();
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
        if (trayMenu.Visible) trayMenu.Close();
        if (mainForm == null)
        {
            DisplayScale.UseDisplayAt(Cursor.Position); // it opens centred on the display with the pointer
            CreateMainWindow().Show();
        }
        if (mainForm.WindowState == FormWindowState.Minimized) mainForm.WindowState = FormWindowState.Normal;
        mainForm.Activate();
    }

    MainForm CreateMainWindow()
    {
        var form = new MainForm(service, this);
        mainForm = form;
        form.FormClosed += delegate
        {
            form.Dispose();
            if (mainForm == form) mainForm = null;
        };
        form.ScaleChanged += ReplaceMainWindow;
        return form;
    }

    // Sizes and colours are fixed when a window is built, so a new theme or a display with another scale gets a new
    // window in the same place, on the same page.
    void ReplaceMainWindow()
    {
        MainForm old = mainForm;
        if (old == null) return;
        DisplayScale.UseDpi(NativeMethods.GetDpiForWindow(old.Handle));
        float ratio = DisplayScale.Factor / old.LayoutFactor;
        Rectangle bounds = old.WindowState == FormWindowState.Normal ? old.Bounds : old.RestoreBounds;

        MainForm form = CreateMainWindow();
        form.StartPosition = FormStartPosition.Manual;
        form.Bounds = new Rectangle(bounds.Location, new Size((int)(bounds.Width * ratio), (int)(bounds.Height * ratio)));
        if (old.WindowState == FormWindowState.Maximized) form.WindowState = FormWindowState.Maximized;
        if (old.CurrentPage == MainPage.Monitor && old.SelectedMonitorId != null) form.ShowMonitor(old.SelectedMonitorId);
        else form.ShowPage(old.CurrentPage);
        form.Show();
        old.Close();
        form.Activate();
    }

    // The right-click panel lives in the icon's ContextMenuStrip, like Snapshot's tray menu: Windows' menu handling opens it
    // next to the icon and closes it on Esc, a click elsewhere or a switch to any window, this app's included.
    void CreateTrayMenu()
    {
        ContextMenuStrip previous = trayMenu;
        trayMenu = TrayPanel.CreateMenu();
        trayMenu.Opening += delegate
        {
            // With the app window open everything keeps its scale; otherwise the panel follows the tray's display.
            if (mainForm == null) DisplayScale.UseDisplayAt(Cursor.Position);
            if (trayPanel == null || trayPanel.LayoutFactor != DisplayScale.Factor) PutNewPanelInMenu();
            trayPanel.PrepareToShow();
        };
        trayIcon.ContextMenuStrip = trayMenu;
        trayPanel = null; // the old one goes with the old menu
        if (previous != null) previous.Dispose();
    }

    void PutNewPanelInMenu()
    {
        foreach (ToolStripItem old in trayMenu.Items.Cast<ToolStripItem>().ToList()) old.Dispose(); // disposes the old panel too
        trayPanel = new TrayPanel(service);
        trayPanel.OpenRequested += ShowMainWindow;
        trayPanel.SettingsRequested += OpenSettings;
        trayPanel.CheckUpdatesRequested += CheckForUpdates;
        // Exiting disposes the menu, which must not happen inside the click on one of its own buttons.
        trayPanel.ExitRequested += delegate { SynchronizationContext.Current.Post(delegate { ExitThread(); }, null); };
        TrayPanel.Host(trayMenu, trayPanel);
    }

    void OnTrayMouseClick(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) ShowMainWindow();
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
        UpdateBlackouts();
    }

    // One black cover per display whose light is off and that can't be switched off; covers of displays that came back
    // on or left go away. A switched-off display gets none, so a remote session still sees its desktop.
    void UpdateBlackouts()
    {
        var dark = service.MonitorsToCover.ToDictionary(m => m.Id, m => m.Bounds);
        foreach (string id in blackouts.Keys.Where(id => !dark.ContainsKey(id)).ToList())
        {
            blackouts[id].Dispose();
            blackouts.Remove(id);
        }
        foreach (KeyValuePair<string, Rectangle> display in dark)
        {
            BlackoutForm blackout;
            if (blackouts.TryGetValue(display.Key, out blackout))
            {
                blackout.Bounds = display.Value;
                continue;
            }
            blackout = new BlackoutForm(display.Value);
            blackouts[display.Key] = blackout;
            blackout.Show();
            blackout.Bounds = display.Value; // Show can move a new window; put it back over its display
        }
        // The panel that switched a light off stays usable above the cover.
        if (dark.Count > 0 && trayMenu.Visible) trayMenu.BringToFront();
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

    // Called by the Settings page on every change, which edits only the language, theme and shortcut; everything edited
    // elsewhere (sync, peak brightness, locks, overview, lights) stays the live one.
    public void ApplySettings(AppSettings changed)
    {
        bool languageChanged = changed.Language != settings.Language;
        bool themeChanged = changed.Theme != settings.Theme;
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
        if (!languageChanged && !themeChanged) return;
        if (themeChanged)
        {
            Theme.Choice = settings.Theme;
            Theme.Refresh();
        }

        // Menus and windows are built with the language and theme they started with; rebuild them once the current
        // event has finished.
        SynchronizationContext.Current.Post(delegate
        {
            ShowLightState();
            CreateTrayMenu();
            if (themeChanged) ReplaceMainWindow();
            else if (mainForm != null) mainForm.RebuildForLanguage();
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
        bool canInstall = UpdateInstaller.CanInstall && release.InstallerUrl != null;
        string question = string.Format(canInstall ? Loc.T("update.availableInstall") : Loc.T("update.available"), release.Version, AppInfo.Version);
        if (MessageBox.Show(question, AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
        if (canInstall) InstallUpdate(release);
        else Process.Start(new ProcessStartInfo(release.PageUrl) { UseShellExecute = true });
    }

    // Download and verification happen in the background; the app quits only once the installer is under way.
    void InstallUpdate(UpdateChecker.Release release)
    {
        if (isUpdating) return;
        isUpdating = true;
        ShowNotification(AppInfo.Name, string.Format(Loc.T("update.downloading"), release.Version));
        Task.Factory.StartNew(() => UpdateInstaller.Launch(UpdateInstaller.Download(release)))
            .ContinueWith(task =>
            {
                isUpdating = false;
                if (task.IsFaulted) ShowNotification(Loc.T("update.failed"), task.Exception.GetBaseException().Message);
                else if (task.Result) ExitThread();
                else ShowNotification(AppInfo.Name, Loc.T("update.cancelled"));
            }, TaskScheduler.FromCurrentSynchronizationContext());
    }
}
