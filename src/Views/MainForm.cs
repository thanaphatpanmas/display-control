using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

enum MainPage
{
    Overview,
    Monitor,
    Sync,
    Presets,
    Settings
}

// The app window: a navigation pane (Overview, one entry per display, Presets, Sync displays, Settings) and one page at a time on
// the right; it opens on the Overview. Closing it only closes the window; the app keeps running in the tray.
class MainForm : ThemedForm
{
    const int PaneWidth = 248;

    readonly MonitorService service;
    readonly IMainWindowHost host;
    readonly Panel pane = new Panel { Dock = DockStyle.Left };
    readonly StackPanel navList = new StackPanel { Dock = DockStyle.Fill };
    readonly Panel content = new Panel { Dock = DockStyle.Fill };
    readonly Dictionary<string, ThemedButton> monitorButtons = new Dictionary<string, ThemedButton>();
    readonly Label errorLabel = TextLabels.Note(string.Empty);
    ThemedButton overviewButton;
    ThemedButton syncButton;
    ThemedButton presetsButton;
    ThemedButton settingsButton;
    MainPage currentPage;
    string selectedId;
    Control currentView;
    string shownSyncState;

    public MainForm(MonitorService service, IMainWindowHost host)
    {
        this.service = service;
        this.host = host;
        Text = AppInfo.Name;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(DisplayScale.Scale(1000), DisplayScale.Scale(680));
        MinimumSize = new Size(DisplayScale.Scale(780), DisplayScale.Scale(520));
        KeyPreview = true;
        errorLabel.ForeColor = Theme.Danger;
        errorLabel.Visible = false;

        pane.Width = DisplayScale.Scale(PaneWidth);
        pane.BackColor = Theme.Background;
        pane.Padding = new Padding(DisplayScale.Scale(8), DisplayScale.Scale(12), DisplayScale.Scale(8), DisplayScale.Scale(12));
        content.BackColor = Theme.Background;
        Controls.Add(content);
        Controls.Add(pane);
        BuildPane();

        service.MonitorsChanged += OnMonitorsChanged;
        service.WriteFailed += ShowWriteError;
        service.SettingsChanged += OnSettingsChanged;
        shownSyncState = SyncState();
        OnMonitorsChanged();
    }

    public MainPage CurrentPage { get { return currentPage; } }

    public string SelectedMonitorId { get { return selectedId; } }

    public void ShowMonitor(string id)
    {
        selectedId = id;
        ShowPage(MainPage.Monitor);
    }

    public void ShowOverviewPage()
    {
        ShowPage(MainPage.Overview);
    }

    public void ShowSyncPage()
    {
        ShowPage(MainPage.Sync);
    }

    public void ShowPresetsPage()
    {
        ShowPage(MainPage.Presets);
    }

    public void ShowSettingsPage()
    {
        ShowPage(MainPage.Settings);
    }

    // Texts change with the language, so the pane and the page are built again.
    public void RebuildForLanguage()
    {
        pane.Controls.Remove(navList);
        foreach (Control old in pane.Controls.Cast<Control>().ToList()) old.Dispose();
        BuildPane();
        RebuildNavList();
        ShowPage(currentPage);
    }

    // The sync page updates itself, and the "≈ nits" labels follow on their own. A monitor page is rebuilt only when
    // its "sync is on" note changes, so a peak value being typed on that page is not torn down under the user.
    void OnSettingsChanged()
    {
        string state = SyncState();
        if (state == shownSyncState) return;
        shownSyncState = state;
        ForgetFocusWhileInBackground();
        if (currentPage == MainPage.Monitor) ShowPage(MainPage.Monitor);
    }

    // Removing the focused control makes WinForms focus the next one, and focusing activates this window, which closes
    // the tray menu whose opening refreshed the monitors.
    void ForgetFocusWhileInBackground()
    {
        if (!ContainsFocus) ActiveControl = null;
    }

    string SyncState()
    {
        return service.Sync == null ? string.Empty : service.Sync.IsActive.ToString();
    }

    void BuildPane()
    {
        // Docking runs from the last-added control, so whatever is added last sits nearest its edge.
        pane.Controls.Add(navList);
        settingsButton = AddNavButton(pane.Controls, Glyphs.Settings, Loc.T("settings.title"), DockStyle.Bottom, delegate { ShowSettingsPage(); });
        pane.Controls.Add(new Label
        {
            Text = AppInfo.Name + " " + AppInfo.Version,
            Font = Theme.Caption,
            ForeColor = Theme.SecondaryText,
            Dock = DockStyle.Bottom,
            Height = DisplayScale.Scale(24),
            Padding = new Padding(DisplayScale.Scale(12), 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft
        });
        pane.Controls.Add(BuildDisplaysHeader());
        pane.Controls.Add(new Label
        {
            Text = AppInfo.Name,
            Font = Theme.Subtitle,
            ForeColor = Theme.Text,
            Dock = DockStyle.Top,
            Height = DisplayScale.Scale(52),
            Padding = new Padding(DisplayScale.Scale(12), 0, 0, DisplayScale.Scale(8)),
            TextAlign = ContentAlignment.MiddleLeft
        });
    }

    // "Displays" with a refresh button, above the list of displays.
    Control BuildDisplaysHeader()
    {
        var header = new Panel { Dock = DockStyle.Top, Height = DisplayScale.Scale(36), BackColor = Theme.Background };
        var refresh = new ThemedButton { Glyph = Glyphs.Refresh, IsIconOnly = true, Look = ButtonLook.Subtle, Dock = DockStyle.Right, AccessibleName = Loc.T("main.refresh") };
        refresh.Width = refresh.GetPreferredSize(Size.Empty).Width;
        refresh.Click += delegate { service.Refresh(); };
        header.Controls.Add(new Label
        {
            Text = Loc.T("main.monitors"),
            Font = Theme.Caption,
            ForeColor = Theme.SecondaryText,
            Dock = DockStyle.Fill,
            Padding = new Padding(DisplayScale.Scale(12), 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft
        });
        header.Controls.Add(refresh);
        return header;
    }

    ThemedButton AddNavButton(Control.ControlCollection parent, string glyph, string text, DockStyle dock, EventHandler click)
    {
        var button = new ThemedButton
        {
            Text = text,
            Glyph = glyph,
            Look = ButtonLook.Subtle,
            ShowsSelectionBar = true,
            Dock = dock,
            Height = DisplayScale.Scale(40),
            Margin = new Padding(0, 0, 0, DisplayScale.Scale(2))
        };
        button.Click += click;
        parent.Add(button);
        if (dock != DockStyle.None)
            parent.Add(new Panel { Dock = dock, Height = DisplayScale.Scale(2), BackColor = Theme.Background }); // keeps buttons from touching
        return button;
    }

    void OnMonitorsChanged()
    {
        ForgetFocusWhileInBackground();
        RebuildNavList();
        // Don't rebuild a page the user may be editing; the Presets page refreshes itself while its editor is closed.
        if (currentPage == MainPage.Settings || currentPage == MainPage.Presets) UpdateNavSelection();
        else ShowPage(currentPage);
    }

    // Monitors are few (one per connected display), so the list is rebuilt whole after every refresh.
    void RebuildNavList()
    {
        IList<MonitorInfo> monitors = service.Monitors;
        if (selectedId == null || monitors.All(m => m.Id != selectedId))
        {
            MonitorInfo first = monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors.FirstOrDefault();
            selectedId = first == null ? null : first.Id;
        }

        navList.SuspendLayout();
        foreach (Control old in navList.Controls.Cast<Control>().ToList()) old.Dispose();
        monitorButtons.Clear();
        overviewButton = AddNavButton(navList.Controls, Glyphs.Home, Loc.T("overview.title"), DockStyle.None, delegate { ShowOverviewPage(); });
        overviewButton.Margin = new Padding(0, 0, 0, DisplayScale.Scale(monitors.Count > 0 ? 12 : 0));
        foreach (MonitorInfo monitor in monitors)
        {
            string id = monitor.Id;
            monitorButtons[id] = AddNavButton(navList.Controls, Glyphs.Monitor, monitor.Name, DockStyle.None, delegate { ShowMonitor(id); });
        }
        presetsButton = AddNavButton(navList.Controls, Glyphs.Layers, Loc.T("preset.title"), DockStyle.None, delegate { ShowPresetsPage(); });
        presetsButton.Margin = new Padding(0, DisplayScale.Scale(monitors.Count > 0 ? 12 : 0), 0, DisplayScale.Scale(2));
        syncButton = AddNavButton(navList.Controls, Glyphs.Sync, Loc.T("main.sync"), DockStyle.None, delegate { ShowSyncPage(); });
        navList.ResumeLayout(true);
    }

    public void ShowPage(MainPage page)
    {
        currentPage = page;
        UpdateNavSelection();

        // errorLabel moves from page to page; take it out so disposing the old page doesn't dispose it.
        if (errorLabel.Parent != null) errorLabel.Parent.Controls.Remove(errorLabel);
        errorLabel.Visible = false;

        Control previous = currentView;
        currentView = CreatePage(page);
        currentView.Dock = DockStyle.Fill;
        content.Controls.Add(currentView);
        if (previous == null) return;
        content.Controls.Remove(previous);
        previous.Dispose();
    }

    void UpdateNavSelection()
    {
        foreach (KeyValuePair<string, ThemedButton> entry in monitorButtons)
            entry.Value.IsSelected = currentPage == MainPage.Monitor && entry.Key == selectedId;
        if (overviewButton != null) overviewButton.IsSelected = currentPage == MainPage.Overview;
        if (syncButton != null) syncButton.IsSelected = currentPage == MainPage.Sync;
        if (presetsButton != null) presetsButton.IsSelected = currentPage == MainPage.Presets;
        settingsButton.IsSelected = currentPage == MainPage.Settings;
    }

    Control CreatePage(MainPage page)
    {
        switch (page)
        {
            case MainPage.Overview:
                return new OverviewPage(service, ShowMonitor);
            case MainPage.Sync:
                return new SyncPage(service);
            case MainPage.Presets:
                return new PresetsPage(service, () => host.Settings.LightsShortcut);
            case MainPage.Settings:
                return new SettingsPage(host.Settings, host.ApplySettings, host.CheckForUpdates);
            default:
                return BuildMonitorPage(service.Monitors.FirstOrDefault(m => m.Id == selectedId));
        }
    }

    StackPanel BuildMonitorPage(MonitorInfo monitor)
    {
        StackPanel page = CreatePagePanel();
        if (monitor == null)
        {
            page.Controls.Add(TextLabels.Title(Loc.T("main.monitors")));
            page.Controls.Add(TextLabels.Note(Loc.T(service.HasLoaded ? "monitors.none" : "monitors.loading")));
            return page;
        }

        page.Controls.Add(TextLabels.Title(monitor.Name));
        var tags = new List<string>();
        if (monitor.IsPrimary) tags.Add(Loc.T("monitor.mainDisplay"));
        tags.Add(BackendName(monitor.Backend));
        page.Controls.Add(TextLabels.Note(string.Join("  ·  ", tags.ToArray())));

        if (monitor.Brightness != null && service.LightsOff != null)
            page.Controls.Add(new SettingCard(Glyphs.Power, Loc.T("light.title"), Loc.T("light.hint"), new LightSwitch(service, monitor)));

        page.Controls.Add(FeatureCards.SectionHeader(service, monitor, Loc.T("main.picture"), MonitorInfo.PictureFeatures));
        if (monitor.Backend == MonitorBackend.None)
        {
            page.Controls.Add(TextLabels.Note(Loc.T("monitor.unsupportedLong")));
        }
        else
        {
            if (monitor.Brightness != null && service.Sync != null && service.Sync.IsActive) page.Controls.Add(TextLabels.Note(Loc.T("sync.activeNote")));
            foreach (MonitorFeature feature in MonitorInfo.PictureFeatures) page.Controls.Add(FeatureCards.Create(service, monitor, feature));
            page.Controls.Add(errorLabel);
            // Colour rows only for monitors that expose RGB gains (built-in panels don't).
            if (MonitorInfo.ColorFeatures.Any(f => monitor.GetFeature(f) != null))
            {
                page.Controls.Add(FeatureCards.SectionHeader(service, monitor, Loc.T("main.color"), MonitorInfo.ColorFeatures));
                foreach (MonitorFeature feature in MonitorInfo.ColorFeatures) page.Controls.Add(FeatureCards.Create(service, monitor, feature));
            }
        }

        if (monitor.Brightness != null && service.Luminance != null) AddLuminanceSection(page, monitor);

        page.Controls.Add(TextLabels.Section(Loc.T("main.details")));
        var details = new DetailsTable();
        details.AddDetail("detail.model", DescribeModel(monitor));
        details.AddDetail("detail.resolution", monitor.Bounds.Width + " × " + monitor.Bounds.Height);
        details.AddDetail("detail.scale", monitor.ScalePercent + "%");
        details.AddDetail("detail.refreshRate", monitor.RefreshRate > 1 ? monitor.RefreshRate + " Hz" : Loc.T("detail.unknown"));
        details.AddDetail("detail.position", monitor.Bounds.X + ", " + monitor.Bounds.Y);
        details.AddDetail("detail.rotation", monitor.RotationDegrees + "°");
        details.AddDetail("detail.control", BackendName(monitor.Backend));
        details.AddDetail("detail.deviceId", monitor.Id);
        page.Controls.Add(details.Card);
        return page;
    }

    static StackPanel CreatePagePanel()
    {
        return new StackPanel
        {
            Padding = new Padding(DisplayScale.Scale(32), DisplayScale.Scale(24), DisplayScale.Scale(32), DisplayScale.Scale(32)),
            MaxContentWidth = 900
        };
    }

    static string DescribeModel(MonitorInfo monitor)
    {
        EdidInfo edid = monitor.Edid;
        if (edid == null) return Loc.T("detail.unknown");
        string name = edid.ModelName ?? monitor.Name;
        return name + "  ·  " + edid.ManufacturerId + " " + edid.ProductCode.ToString("X4") + "  ·  " + edid.Year;
    }

    static string DescribeNits(double? nits)
    {
        return nits.HasValue ? FeatureControl.FormatNits(nits.Value) + " nits" : Loc.T("luminance.notReported");
    }

    // What the monitor reports, and the peak used for the "≈ nits" estimates, which the user can correct.
    void AddLuminanceSection(StackPanel page, MonitorInfo monitor)
    {
        page.Controls.Add(TextLabels.Section(Loc.T("luminance.title")));
        EdidInfo edid = monitor.Edid;
        double? reportedPeak = edid == null ? null : edid.MaxLuminance;
        var reported = new DetailsTable();
        reported.AddDetail("luminance.reportedPeak", DescribeNits(reportedPeak));
        reported.AddDetail("luminance.reportedBlack", DescribeNits(edid == null ? null : edid.MinLuminance));
        page.Controls.Add(reported.Card);

        int? custom = service.Luminance.GetPeakOverride(monitor.Id);
        int shown = custom ?? (reportedPeak.HasValue ? (int)Math.Round(reportedPeak.Value) : 0);
        var peakBox = new NumberBox { Minimum = 0, Maximum = Luminance.MaximumPeak, TextAlign = HorizontalAlignment.Right };
        peakBox.Value = shown;
        var resetButton = new ThemedButton { Text = Loc.T("luminance.useReported"), Enabled = custom.HasValue && reportedPeak.HasValue, Margin = new Padding(DisplayScale.Scale(12), 0, 0, 0) };
        resetButton.Size = resetButton.GetPreferredSize(Size.Empty);
        bool updating = false;
        peakBox.ValueChanged += delegate
        {
            if (updating) return;
            int value = peakBox.Value;
            bool matchesReported = reportedPeak.HasValue && value == (int)Math.Round(reportedPeak.Value);
            service.Luminance.SetPeakOverride(monitor.Id, value == 0 || matchesReported ? (int?)null : value);
            resetButton.Enabled = service.Luminance.GetPeakOverride(monitor.Id).HasValue && reportedPeak.HasValue;
            service.NotifySettingsChanged();
        };
        resetButton.Click += delegate
        {
            service.Luminance.SetPeakOverride(monitor.Id, null);
            updating = true;
            peakBox.Value = (int)Math.Round(reportedPeak.Value);
            updating = false;
            resetButton.Enabled = false;
            service.NotifySettingsChanged();
        };

        var editor = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        editor.Controls.Add(new InputFrame(peakBox) { Width = DisplayScale.Scale(80), Margin = Padding.Empty });
        editor.Controls.Add(new Label { Text = "nits", AutoSize = true, ForeColor = Theme.Text, Margin = new Padding(DisplayScale.Scale(6), DisplayScale.Scale(7), 0, 0) });
        editor.Controls.Add(resetButton);
        editor.Size = editor.PreferredSize;
        page.Controls.Add(new SettingCard(Glyphs.Sliders, Loc.T("luminance.peakUsed"), null, editor));
        page.Controls.Add(TextLabels.Note(Loc.T("luminance.hint")));
    }

    static string BackendName(MonitorBackend backend)
    {
        return Loc.T("backend." + backend);
    }

    void ShowWriteError(string id, MonitorFeature feature, string message)
    {
        if (currentPage != MainPage.Monitor || id != selectedId || errorLabel.Parent == null) return;
        errorLabel.Text = string.Format(Loc.T("monitor.writeFailed"), Loc.T("feature." + feature), message);
        errorLabel.Visible = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.F5) service.Refresh();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            service.MonitorsChanged -= OnMonitorsChanged;
            service.WriteFailed -= ShowWriteError;
            service.SettingsChanged -= OnSettingsChanged;
            errorLabel.Dispose();
        }
        base.Dispose(disposing);
    }
}
