using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// Every display on one page: its light switch and the sliders the user chose to show (brightness by default).
// The same choice decides what the tray panel shows.
class OverviewPage : StackPanel
{
    // What can be shown, as the user thinks of it: the three colour gains come as one choice.
    static readonly KeyValuePair<string, MonitorFeature[]>[] Choices =
    {
        new KeyValuePair<string, MonitorFeature[]>("feature.Brightness", new[] { MonitorFeature.Brightness }),
        new KeyValuePair<string, MonitorFeature[]>("feature.Contrast", new[] { MonitorFeature.Contrast }),
        new KeyValuePair<string, MonitorFeature[]>("main.color", MonitorInfo.ColorFeatures)
    };

    readonly MonitorService service;
    readonly Action<string> openMonitor;
    readonly List<Control> monitorSections = new List<Control>();

    public OverviewPage(MonitorService service, Action<string> openMonitor)
    {
        this.service = service;
        this.openMonitor = openMonitor;
        Padding = new Padding(DisplayScale.Scale(32), DisplayScale.Scale(24), DisplayScale.Scale(32), DisplayScale.Scale(32));
        MaxContentWidth = 900;

        Controls.Add(TextLabels.Title(Loc.T("overview.title")));
        if (service.OverviewFeatures != null) Controls.Add(new SettingCard(Glyphs.Sliders, Loc.T("overview.show"), Loc.T("overview.showHint"), CreateChoiceButtons()));
        AddMonitorSections();
    }

    Control CreateChoiceButtons()
    {
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        foreach (KeyValuePair<string, MonitorFeature[]> choice in Choices)
        {
            MonitorFeature[] features = choice.Value;
            var button = new ThemedButton { Text = Loc.T(choice.Key), Margin = new Padding(DisplayScale.Scale(6), 0, 0, 0) };
            button.Size = button.GetPreferredSize(Size.Empty);
            ShowChoice(button, features);
            button.Click += delegate
            {
                bool shown = features.All(service.OverviewFeatures.Contains);
                // At least one choice stays on, so the page and the tray panel are never empty.
                if (shown && service.OverviewFeatures.Count == features.Length) return;
                foreach (MonitorFeature feature in features)
                {
                    if (shown) service.OverviewFeatures.Remove(feature);
                    else service.OverviewFeatures.Add(feature);
                }
                ShowChoice(button, features);
                service.NotifySettingsChanged();
                AddMonitorSections();
            };
            buttons.Controls.Add(button);
        }
        buttons.Size = buttons.PreferredSize;
        return buttons;
    }

    void ShowChoice(ThemedButton button, MonitorFeature[] features)
    {
        bool shown = features.All(service.IsShownInOverview);
        button.Look = shown ? ButtonLook.Accent : ButtonLook.Standard;
        button.Glyph = shown ? Glyphs.CheckMark : null;
        button.Size = button.GetPreferredSize(Size.Empty);
        button.AccessibleDescription = Loc.T(shown ? "common.on" : "common.off");
    }

    // Displays are few (one per connected monitor), so their sections are rebuilt whole when the choice changes.
    void AddMonitorSections()
    {
        SuspendLayout();
        foreach (Control old in monitorSections) old.Dispose();
        monitorSections.Clear();

        if (service.Monitors.Count == 0) AddSection(TextLabels.Note(Loc.T(service.HasLoaded ? "monitors.none" : "monitors.loading")));
        foreach (MonitorInfo monitor in service.Monitors)
        {
            AddSection(CreateMonitorHeader(monitor));
            if (monitor.Backend == MonitorBackend.None)
            {
                AddSection(TextLabels.Note(Loc.T("monitor.unsupportedLong")));
                continue;
            }
            MonitorFeature[] shown = MonitorInfo.AllFeatures.Where(f => service.IsShownInOverview(f) && monitor.GetFeature(f) != null).ToArray();
            if (shown.Length == 0) AddSection(TextLabels.Note(Loc.T("overview.nothingToShow")));
            foreach (MonitorFeature feature in shown) AddSection(FeatureCards.Create(service, monitor, feature));
        }
        ResumeLayout(true);
    }

    void AddSection(Control control)
    {
        monitorSections.Add(control);
        Controls.Add(control);
    }

    // The display's name (a link to its page) with its light switch on the right.
    Control CreateMonitorHeader(MonitorInfo monitor)
    {
        var header = new Panel { BackColor = Theme.Background, Height = DisplayScale.Scale(36), Margin = new Padding(0, DisplayScale.Scale(16), 0, DisplayScale.Scale(4)) };
        var name = new ThemedButton
        {
            Text = monitor.IsPrimary ? monitor.Name + "  ·  " + Loc.T("monitor.mainDisplay") : monitor.Name,
            Glyph = Glyphs.Monitor,
            Look = ButtonLook.Subtle,
            Font = Theme.BodyStrong,
            Dock = DockStyle.Left,
            AccessibleDescription = Loc.T("overview.openDisplay")
        };
        name.Width = name.GetPreferredSize(Size.Empty).Width;
        string id = monitor.Id;
        name.Click += delegate { openMonitor(id); };
        header.Controls.Add(name);
        if (monitor.Brightness != null && service.LightsOff != null)
        {
            // Docking runs from the last-added control, so the switch is added last to sit at the right edge.
            header.Controls.Add(new Label { Text = Loc.T("light.title"), AutoSize = false, Dock = DockStyle.Right, Width = TextRenderer.MeasureText(Loc.T("light.title"), Theme.Body).Width + DisplayScale.Scale(12), ForeColor = Theme.SecondaryText, TextAlign = ContentAlignment.MiddleRight, UseMnemonic = false });
            header.Controls.Add(new LightSwitch(service, monitor) { Dock = DockStyle.Right });
        }
        return header;
    }
}
