using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Owns everything that lives in the notification area: icon, the left-click slider panel and the right-click app menu,
// the app window and the lights shortcut. The icon's screen goes dark while a display's light is off.
class TrayApplicationContext : ApplicationContext, IMainWindowHost
{
    const int NotificationMilliseconds = 5000;

    readonly MonitorService service = new MonitorService();
    readonly NotifyIcon trayIcon = new NotifyIcon();
    readonly System.Drawing.Icon appIcon = TrayIcons.CreateAppIcon();
    readonly System.Drawing.Icon lightsOffIcon = TrayIcons.CreateAppIcon(true);
    readonly GlobalHotkey lightsHotkey = new GlobalHotkey();
    readonly List<GlobalHotkey> presetHotkeys = new List<GlobalHotkey>();
    string registeredPresetShortcuts;
    AppSettings settings;
    ContextMenuStrip trayMenu; // the panel, for a left click with "Menu where you click"
    TrayPanel trayPanel; // created when the menu first opens
    TrayDialog trayDialog; // the panel, for a left click with "Window in the centre of the screen"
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
            RegisterPresetShortcuts();
        };
        service.MonitorsChanged += ShowLightState;
        service.PresetApplied += delegate(DisplayPreset preset, string error)
        {
            if (error != null) ShowNotification(Loc.T("notify.error"), string.Format(Loc.T("preset.failed"), preset.Name, error));
        };

        trayIcon.Icon = appIcon;
        trayIcon.Text = TrayTitle;
        trayIcon.MouseClick += OnTrayMouseClick;
        CreateTrayMenu();
        trayIcon.Visible = true;
        lightsHotkey.Pressed += service.ToggleAllLights;
        RegisterLightsShortcut();
        RegisterPresetShortcuts();

        service.Refresh();
        if (showWindow) ShowMainWindow();
    }

    protected override void ExitThreadCore()
    {
        trayIcon.Visible = false;
        trayIcon.ContextMenuStrip.Dispose();
        trayIcon.Dispose();
        lightsHotkey.Dispose();
        foreach (GlobalHotkey hotkey in presetHotkeys) hotkey.Dispose();
        if (mainForm != null) mainForm.Dispose();
        if (trayDialog != null) trayDialog.Dispose();
        trayMenu.Dispose();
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
        CloseTrayDialog();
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

    // Both menus are the icon's ContextMenuStrip while they open, like Snapshot's tray menu: Windows' menu handling opens
    // them next to the icon and closes them on Esc, a click elsewhere or a switch to any window, this app's included.
    // The right click shows the app menu; the panel menu is swapped in only for a left click.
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
        trayPanel = null; // the old one goes with the old menu
        if (previous != null) previous.Dispose();

        ContextMenuStrip previousAppMenu = trayIcon.ContextMenuStrip;
        trayIcon.ContextMenuStrip = CreateAppMenu();
        if (previousAppMenu != null) previousAppMenu.Dispose();
    }

    void PutNewPanelInMenu()
    {
        foreach (ToolStripItem old in trayMenu.Items.Cast<ToolStripItem>().ToList()) old.Dispose(); // disposes the old panel too
        trayPanel = new TrayPanel(service);
        TrayPanel.Host(trayMenu, trayPanel);
    }

    ContextMenuStrip CreateAppMenu()
    {
        ContextMenuStrip menu = ThemedMenu.Create();
        ThemedMenu.FitToScale(menu, FillAppMenu);
        menu.Opening += delegate
        {
            if (mainForm == null) DisplayScale.UseDisplayAt(Cursor.Position); // as for the panel menu
            ThemedMenu.FitToScale(menu, FillAppMenu);
        };
        return menu;
    }

    void FillAppMenu(ToolStripItemCollection items)
    {
        ThemedMenu.AddItem(items, Loc.T("menu.open"), Glyphs.Monitor, delegate { ShowMainWindow(); }).Font = Theme.BodyStrong;
        items.Add(new ToolStripSeparator());
        ThemedMenu.AddItem(items, Loc.T("menu.settings"), Glyphs.Settings, delegate { OpenSettings(); });
        ThemedMenu.AddItem(items, Loc.T("menu.checkUpdates"), Glyphs.Refresh, delegate { CheckForUpdates(); });
        items.Add(new ToolStripSeparator());
        // Exiting disposes the menu, which must not happen inside the click on one of its own items.
        ThemedMenu.AddItem(items, Loc.T("menu.exit"), Glyphs.Close, delegate { SynchronizationContext.Current.Post(delegate { ExitThread(); }, null); });
    }

    // NotifyIcon opens its menu only on a right click; this is the method it uses, so a left click goes the same way
    // (foreground handling, dismiss on an outside click) with the panel menu swapped in for the call.
    internal static readonly System.Reflection.MethodInfo ShowTrayMenu = typeof(NotifyIcon).GetMethod("ShowContextMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    void OnTrayMouseClick(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (settings.LeftClick == LeftClickAction.Menu) ShowPanelMenu();
        else ShowTrayDialog();
    }

    // ShowContextMenu shows whatever ContextMenuStrip is set and returns once it is open, so the app menu goes back at once.
    void ShowPanelMenu()
    {
        ContextMenuStrip appMenu = trayIcon.ContextMenuStrip;
        trayIcon.ContextMenuStrip = trayMenu;
        try
        {
            ShowTrayMenu.Invoke(trayIcon, null);
        }
        finally
        {
            trayIcon.ContextMenuStrip = appMenu;
        }
    }

    // One window at a time: a second click brings it forward.
    void ShowTrayDialog()
    {
        if (trayDialog == null)
        {
            if (mainForm == null) DisplayScale.UseDisplayAt(Cursor.Position); // as for the panel menu
            var dialog = new TrayDialog(service);
            trayDialog = dialog;
            dialog.FormClosed += delegate { if (trayDialog == dialog) trayDialog = null; };
            dialog.ScaleChanged += delegate { dialog.Close(); };
            dialog.Panel.PrepareToShow(); // values may have changed with the monitor's own buttons
            dialog.Show();
        }
        trayDialog.Activate();
    }

    void CloseTrayDialog()
    {
        if (trayDialog != null) trayDialog.Close();
    }

    // The panel, the pages and the service share these objects, so a change made anywhere is the one that is saved.
    void UseLiveSettings()
    {
        service.Sync = settings.Sync;
        service.Luminance = settings.Luminance;
        service.Locks = settings.Locks;
        service.OverviewFeatures = settings.OverviewFeatures;
        service.LightsOff = settings.LightsOff;
        service.Presets = settings.Presets;
    }

    void RegisterLightsShortcut()
    {
        if (!lightsHotkey.Register(settings.LightsShortcut))
            ShowNotification(Loc.T("notify.error"), string.Format(Loc.T("shortcut.taken"), ShortcutBox.Describe(settings.LightsShortcut)));
    }

    // One shortcut per preset that has one. Registered again only when a shortcut, or which preset holds it, changed.
    void RegisterPresetShortcuts()
    {
        string shortcuts = string.Join(",", settings.Presets.Select(p => ((int)p.Shortcut).ToString()).ToArray());
        if (shortcuts == registeredPresetShortcuts) return;
        registeredPresetShortcuts = shortcuts;
        foreach (GlobalHotkey old in presetHotkeys) old.Dispose();
        presetHotkeys.Clear();
        foreach (DisplayPreset preset in settings.Presets.Where(p => p.Shortcut != Keys.None))
        {
            DisplayPreset target = preset; // the live object, so a renamed or changed preset is applied as it is now
            var hotkey = new GlobalHotkey();
            hotkey.Pressed += delegate { service.ApplyPreset(target); };
            presetHotkeys.Add(hotkey);
            if (!hotkey.Register(preset.Shortcut))
                ShowNotification(Loc.T("notify.error"), string.Format(Loc.T("preset.shortcutTaken"), ShortcutBox.Describe(preset.Shortcut), preset.Name));
        }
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

    // Called by the Settings page on every change, which edits only the language, theme and shortcut; everything edited
    // elsewhere (sync, peak brightness, locks, overview, lights, presets) stays the live one.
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
        changed.Presets = settings.Presets;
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
            CloseTrayDialog();
            CreateTrayMenu();
            if (themeChanged) ReplaceMainWindow();
            else if (mainForm != null) mainForm.RebuildForLanguage();
        }, null);
    }

    public bool SetRunAsAdministrator(bool enabled)
    {
        bool previous = settings.RunAsAdministrator;
        settings.RunAsAdministrator = enabled;
        if (!SaveSettings())
        {
            settings.RunAsAdministrator = previous;
            return previous;
        }

        if (!enabled)
        {
            if (Elevation.IsElevated) ShowNotification(AppInfo.Name, Loc.T("notify.adminOffNextStart"));
            return false;
        }
        if (Elevation.IsElevated) return true;

        try
        {
            if (Elevation.TryStartElevated(Elevation.RestartArgument))
            {
                SynchronizationContext.Current.Post(delegate { ExitThread(); }, null);
                return true;
            }
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            ShowNotification(Loc.T("notify.error"), error.Message);
        }
        settings.RunAsAdministrator = false;
        SaveSettings();
        return false;
    }

    bool SaveSettings()
    {
        try
        {
            SettingsStore.Save(settings);
            return true;
        }
        catch (IOException error)
        {
            ShowNotification(Loc.T("notify.error"), error.Message);
        }
        catch (UnauthorizedAccessException error)
        {
            ShowNotification(Loc.T("notify.error"), error.Message);
        }
        return false;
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
