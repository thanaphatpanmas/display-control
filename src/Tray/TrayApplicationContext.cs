using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Owns everything that lives in the notification area: icon, the brightness panel, the menu and the app window.
class TrayApplicationContext : ApplicationContext, IMainWindowHost
{
    const int NotificationMilliseconds = 5000;
    // A click on the icon first closes an open panel (it loses focus); that same click must not reopen it.
    const int ReopenGuardMilliseconds = 300;

    readonly MonitorService service = new MonitorService();
    readonly NotifyIcon trayIcon = new NotifyIcon();
    readonly System.Drawing.Icon appIcon = TrayIcons.CreateAppIcon();
    AppSettings settings;
    TrayPopupForm popup;
    MainForm mainForm;
    DateTime popupHiddenAt = DateTime.MinValue;

    public TrayApplicationContext(bool showWindow)
    {
        settings = SettingsStore.Load();
        Loc.Language = settings.Language;
        service.Sync = settings.Sync;
        service.Luminance = settings.Luminance;
        service.SettingsChanged += delegate
        {
            SaveSettings();
            RebuildMenuLater();
        };

        trayIcon.Icon = appIcon;
        trayIcon.Text = TrayTitle;
        trayIcon.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) TogglePopup(); };
        RebuildMenu();
        CreatePopup();
        trayIcon.Visible = true;

        service.Refresh();
        if (showWindow) ShowMainWindow();
    }

    protected override void ExitThreadCore()
    {
        trayIcon.Visible = false;
        trayIcon.Dispose();
        if (mainForm != null) mainForm.Dispose();
        popup.Dispose();
        service.Dispose();
        appIcon.Dispose();
        base.ExitThreadCore();
    }

    static string TrayTitle
    {
        get { return AppInfo.Name + " " + AppInfo.Version; }
    }

    public void ShowMainWindow()
    {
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

    void ShowSyncPage()
    {
        ShowMainWindow();
        mainForm.ShowSyncPage();
    }

    void CreatePopup()
    {
        popup = new TrayPopupForm(service);
        popup.OpenRequested += ShowMainWindow;
        popup.SyncRequested += ShowSyncPage;
        popup.SettingsRequested += OpenSettings;
        popup.ExitRequested += ExitThread;
        popup.VisibleChanged += delegate { if (!popup.Visible) popupHiddenAt = DateTime.UtcNow; };
    }

    void TogglePopup()
    {
        if (popup.Visible || (DateTime.UtcNow - popupHiddenAt).TotalMilliseconds < ReopenGuardMilliseconds) return;
        popup.ShowNear(Cursor.Position);
    }

    void RebuildMenu()
    {
        ContextMenuStrip menu = ThemedMenu.Create();
        ToolStripMenuItem openItem = ThemedMenu.AddItem(menu.Items, Loc.T("menu.open"), Glyphs.Monitor, delegate { ShowMainWindow(); });
        openItem.Font = Theme.BodyStrong;
        menu.Items.Add(new ToolStripSeparator());
        // Brightness and contrast are always listed; colour channels once they have match points, to keep the menu short.
        foreach (MonitorFeature feature in MonitorInfo.AllFeatures)
        {
            bool listed = feature == MonitorFeature.Brightness || feature == MonitorFeature.Contrast || settings.Sync.GetPoints(feature).Count > 0;
            if (listed) menu.Items.Add(CreateSyncItem(feature));
        }
        ThemedMenu.AddItem(menu.Items, Loc.T("menu.sync"), Glyphs.Sync, delegate { ShowSyncPage(); });
        ThemedMenu.AddItem(menu.Items, Loc.T("menu.patterns"), Glyphs.Picture, delegate { MatchSession.Start(service); });
        menu.Items.Add(new ToolStripSeparator());
        ThemedMenu.AddItem(menu.Items, Loc.T("menu.settings"), Glyphs.Settings, delegate { OpenSettings(); });
        ThemedMenu.AddItem(menu.Items, Loc.T("menu.checkUpdates"), Glyphs.Refresh, delegate { CheckForUpdates(); });
        menu.Items.Add(new ToolStripSeparator());
        ThemedMenu.AddItem(menu.Items, Loc.T("menu.exit"), Glyphs.Close, delegate { ExitThread(); });

        ContextMenuStrip previous = trayIcon.ContextMenuStrip;
        trayIcon.ContextMenuStrip = menu;
        if (previous != null) previous.Dispose();
    }

    // A menu must not be disposed from inside its own click handler, so rebuilds triggered by a click wait a moment.
    void RebuildMenuLater()
    {
        SynchronizationContext.Current.Post(delegate { RebuildMenu(); }, null);
    }

    // Disabled until a match point exists for the feature (sync is set up on the app window's Sync page).
    ToolStripMenuItem CreateSyncItem(MonitorFeature feature)
    {
        ToolStripMenuItem item = ThemedMenu.CreateItem(string.Format(Loc.T("menu.syncFeature"), Loc.T("feature." + feature)), null, delegate
        {
            settings.Sync.SetEnabled(feature, !settings.Sync.IsEnabled(feature));
            service.NotifySettingsChanged();
        });
        item.Checked = settings.Sync.IsEnabled(feature);
        item.Enabled = settings.Sync.GetPoints(feature).Count > 0;
        return item;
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

    // Called by the Settings page on every change, which edits only the language; sync and peak brightness stay the live ones.
    public void ApplySettings(AppSettings changed)
    {
        bool languageChanged = changed.Language != settings.Language;
        changed.Sync = settings.Sync;
        changed.Luminance = settings.Luminance;
        settings = changed;
        Loc.Language = settings.Language;
        SaveSettings();
        if (!languageChanged) return;

        // Menus and windows are built with the language they started with; rebuild them once the current event has finished.
        SynchronizationContext.Current.Post(delegate
        {
            RebuildMenu();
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
