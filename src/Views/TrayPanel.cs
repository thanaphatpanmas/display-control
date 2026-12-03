using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// The quick controls on the tray icon's right click: the presets, then per monitor its light switch and the sliders chosen
// on the Overview page (brightness by default), then app commands. It is hosted in a ContextMenuStrip (see Tray), so
// Windows' own menu handling opens and closes it, the same way as every tray menu.
class TrayPanel : Panel
{
    const int MaxPresetColumns = 4;

    readonly MonitorService service;
    readonly FlowLayoutPanel content = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Location = Point.Empty };
    readonly Label errorLabel = new Label { AutoSize = true, ForeColor = Theme.Danger, Font = Theme.Caption, UseMnemonic = false, Visible = false };
    readonly int contentWidth = DisplayScale.Scale(380);
    readonly int padding = DisplayScale.Scale(12);
    readonly float layoutFactor = DisplayScale.Factor;
    string shownFeatures;
    string shownPresets;
    readonly Dictionary<DisplayPreset, ThemedButton> presetButtons = new Dictionary<DisplayPreset, ThemedButton>();
    string shownLayout;

    // A command was chosen; the menu closes before the command runs.
    public event Action CloseRequested;
    public event Action OpenRequested;
    public event Action SettingsRequested;
    public event Action CheckUpdatesRequested;
    public event Action ExitRequested;

    public TrayPanel(MonitorService service)
    {
        this.service = service;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        Margin = Padding.Empty;
        content.Padding = new Padding(0, padding / 2, 0, padding / 2);
        Controls.Add(content);

        service.MonitorsChanged += OnMonitorsChanged;
        service.WriteFailed += ShowWriteError;
        service.SettingsChanged += OnSettingsChanged;
        Rebuild();
    }

    public float LayoutFactor
    {
        get { return layoutFactor; }
    }

    // Called as the menu opens: values may have changed with the monitor's own buttons.
    public void PrepareToShow()
    {
        errorLabel.Visible = false;
        FitContent();
        service.Refresh();
    }

    // The menu the panel lives in, styled like the rest of the app: Background fill, ControlBorder outline, rounded corners.
    public static ContextMenuStrip CreateMenu()
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new MenuRenderer(),
            ShowImageMargin = false,
            ShowCheckMargin = false,
            Padding = Padding.Empty,
            BackColor = Theme.Background,
            DropShadowEnabled = true
        };
        menu.HandleCreated += delegate { Theme.RoundCorners(menu.Handle); };
        return menu;
    }

    public static void Host(ContextMenuStrip menu, TrayPanel panel)
    {
        var host = new ToolStripControlHost(panel) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = panel.Size };
        menu.Items.Add(host);
        panel.Resize += delegate { host.Size = panel.Size; };
        panel.CloseRequested += delegate { menu.Close(ToolStripDropDownCloseReason.ItemClicked); };
    }

    // Opening the panel refreshes the monitors; rebuilding every row while it is on screen made it flicker, so the rows
    // stay and only their values change unless the displays or their controls did.
    void OnMonitorsChanged()
    {
        if (LayoutKey() != shownLayout)
        {
            Rebuild();
            return;
        }
        foreach (FeatureControl control in content.Controls.OfType<FeatureControl>())
        {
            MonitorInfo monitor = service.Monitors.FirstOrDefault(m => m.Id == control.MonitorId);
            if (monitor != null) control.ShowValueOf(monitor);
        }
        ShowActivePreset();
    }

    string LayoutKey()
    {
        return service.HasLoaded + ";" + string.Join(";", service.Monitors.Select(m => m.Id + "|" + m.Name + "|" + m.IsPrimary + "|" + m.Backend + "|"
            + string.Join(",", MonitorInfo.AllFeatures.Select(f => m.GetFeature(f) == null ? "-" : m.GetFeature(f).Maximum.ToString()).ToArray())).ToArray());
    }

    void Rebuild()
    {
        shownLayout = LayoutKey();
        SuspendLayout();
        content.SuspendLayout();
        var old = new List<Control>();
        foreach (Control control in content.Controls) old.Add(control);
        content.Controls.Clear();
        foreach (Control control in old)
            if (control != errorLabel) control.Dispose();

        shownPresets = PresetNames();
        AddPresets();
        if (service.Monitors.Count == 0)
            AddRow(CreateNote(Loc.T(service.HasLoaded ? "monitors.none" : "monitors.loading")));
        shownFeatures = ShownFeatures();
        foreach (MonitorInfo monitor in service.Monitors)
            AddMonitor(monitor);

        errorLabel.MaximumSize = new Size(contentWidth - 2 * padding, 0);
        AddRow(errorLabel);
        AddSeparator();
        AddCommand(Glyphs.Monitor, "menu.open", delegate { Raise(OpenRequested); });
        AddCommand(Glyphs.Settings, "menu.settings", delegate { Raise(SettingsRequested); });
        AddCommand(Glyphs.Refresh, "menu.checkUpdates", delegate { Raise(CheckUpdatesRequested); });
        AddSeparator();
        AddCommand(Glyphs.Close, "menu.exit", delegate { Raise(ExitRequested); });

        content.ResumeLayout(true);
        FitContent();
        ResumeLayout(true);
    }

    void FitContent()
    {
        Size = new Size(contentWidth, content.PreferredSize.Height);
    }

    // The name with the light switch beside it, then one slider per chosen feature, each named when there are several.
    void AddMonitor(MonitorInfo monitor)
    {
        var header = new Panel { Height = DisplayScale.Scale(32), BackColor = Theme.Background };
        header.Controls.Add(new Label
        {
            Text = monitor.IsPrimary ? monitor.Name + "  ·  " + Loc.T("monitor.main") : monitor.Name,
            Dock = DockStyle.Fill,
            Font = Theme.BodyStrong,
            ForeColor = Theme.Text,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false
        });
        if (monitor.Brightness != null && service.LightsOff != null)
        {
            // Docking runs from the last-added control, so the switch is added last to sit at the right edge.
            header.Controls.Add(new Label { Text = Loc.T("light.title"), AutoSize = false, Dock = DockStyle.Right, Width = TextRenderer.MeasureText(Loc.T("light.title"), Theme.Caption).Width + DisplayScale.Scale(8), Font = Theme.Caption, ForeColor = Theme.SecondaryText, TextAlign = ContentAlignment.MiddleRight, UseMnemonic = false });
            header.Controls.Add(new LightSwitch(service, monitor) { Dock = DockStyle.Right });
        }
        AddRow(header).Margin = new Padding(padding, padding / 2, padding, 0);

        MonitorFeature[] features = MonitorInfo.AllFeatures.Where(f => service.IsShownInOverview(f) && monitor.GetFeature(f) != null).ToArray();
        if (monitor.Backend == MonitorBackend.None || features.Length == 0)
        {
            AddRow(CreateNote(Loc.T(monitor.Backend == MonitorBackend.None ? "monitor.unsupported" : "overview.nothingToShow")));
            return;
        }
        bool named = features.Length > 1;
        foreach (MonitorFeature feature in features)
        {
            if (named) AddRow(CreateNote(Loc.T("feature." + feature))).Margin = new Padding(padding, DisplayScale.Scale(4), padding, 0);
            AddRow(new FeatureControl(service, monitor, feature, true));
        }
    }

    // One button per preset, wrapping to the panel's width; a click closes the menu, then applies the preset.
    void AddPresets()
    {
        presetButtons.Clear();
        if (service.Presets == null || service.Presets.Count == 0) return;
        AddRow(new Label { Text = Loc.T("preset.title"), Height = DisplayScale.Scale(32), Font = Theme.BodyStrong, ForeColor = Theme.Text, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false })
            .Margin = new Padding(padding, padding / 2, padding, 0);
        // The buttons fill the width in rows of at most MaxPresetColumns, as evenly as the count allows (5 is 3 + 2).
        int count = service.Presets.Count;
        int rows = (count + MaxPresetColumns - 1) / MaxPresetColumns;
        int columns = (count + rows - 1) / rows;
        int width = contentWidth - 2 * padding, gap = DisplayScale.Scale(8);
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(width, 0) };
        for (int index = 0; index < count; index++)
        {
            DisplayPreset target = service.Presets[index];
            int inRow = Math.Min(columns, count - index / columns * columns);
            bool lastInRow = index % columns == inRow - 1;
            var button = new ThemedButton { Text = target.Name, Glyph = Glyphs.Layers, Margin = new Padding(0, 0, lastInRow ? 0 : gap, gap), UseMnemonic = false };
            button.Size = new Size((width - gap * (inRow - 1)) / inRow, button.GetPreferredSize(Size.Empty).Height);
            button.Click += delegate { Raise(delegate { service.ApplyPreset(target); }); };
            buttons.Controls.Add(button);
            presetButtons.Add(target, button);
        }
        AddRow(buttons);
        AddSeparator();
        ShowActivePreset();
    }

    // The preset in use is filled with the accent colour and ticked; a click still applies it again.
    void ShowActivePreset()
    {
        DisplayPreset active = service.ActivePreset;
        foreach (KeyValuePair<DisplayPreset, ThemedButton> entry in presetButtons)
        {
            bool isActive = entry.Key == active;
            entry.Value.Look = isActive ? ButtonLook.Accent : ButtonLook.Standard;
            entry.Value.Glyph = isActive ? Glyphs.CheckMark : Glyphs.Layers;
            entry.Value.AccessibleDescription = isActive ? Loc.T("preset.inUse") : null;
        }
    }

    string PresetNames()
    {
        return service.Presets == null ? string.Empty : string.Join("\n", service.Presets.Select(p => p.Name).ToArray());
    }

    string ShownFeatures()
    {
        return string.Join(",", MonitorInfo.AllFeatures.Where(service.IsShownInOverview).Select(f => f.ToString()).ToArray());
    }

    // A different choice on the Overview page or a renamed, added or deleted preset changes the rows; locks, lights and
    // the preset in use update their own controls.
    void OnSettingsChanged()
    {
        if (ShownFeatures() != shownFeatures || PresetNames() != shownPresets) Rebuild();
        else ShowActivePreset();
    }

    Control AddRow(Control control)
    {
        if (!control.AutoSize) control.Width = contentWidth - 2 * padding;
        control.Margin = new Padding(padding, 2, padding, 2);
        content.Controls.Add(control);
        return control;
    }

    Label CreateNote(string text)
    {
        return new Label { Text = text, AutoSize = true, Font = Theme.Caption, ForeColor = Theme.SecondaryText, UseMnemonic = false, MaximumSize = new Size(contentWidth - 2 * padding, 0) };
    }

    void AddSeparator()
    {
        var line = new Panel { Height = 1, Width = contentWidth - padding, BackColor = Theme.ControlBorder };
        content.Controls.Add(line);
        line.Margin = new Padding(padding / 2, padding / 2, padding / 2, padding / 2);
    }

    void AddCommand(string glyph, string textKey, EventHandler click)
    {
        var button = new ThemedButton
        {
            Text = Loc.T(textKey),
            Glyph = glyph,
            Look = ButtonLook.Subtle,
            Width = contentWidth - padding,
            Height = DisplayScale.Scale(36),
            Margin = new Padding(padding / 2, 0, padding / 2, DisplayScale.Scale(2))
        };
        button.Click += click;
        content.Controls.Add(button);
    }

    void Raise(Action handler)
    {
        if (CloseRequested != null) CloseRequested();
        if (handler != null) handler();
    }

    void ShowWriteError(string id, MonitorFeature feature, string message)
    {
        errorLabel.Text = string.Format(Loc.T("monitor.writeFailed"), Loc.T("feature." + feature), message);
        errorLabel.Visible = true;
        FitContent();
    }

    class MenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var brush = new SolidBrush(Theme.Background))
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var border = new Pen(Theme.ControlBorder))
                e.Graphics.DrawRectangle(border, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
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
