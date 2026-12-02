using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

// The panel that opens from a left click on the tray icon: one brightness slider per monitor, then app commands.
// It hides as soon as it loses focus, like a menu.
class TrayPopupForm : Form
{
    const int CS_DROPSHADOW = 0x20000;
    const int Gap = 8;

    readonly MonitorService service;
    readonly FlowLayoutPanel content = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Location = Point.Empty };
    readonly Label errorLabel = new Label { AutoSize = true, ForeColor = Theme.Danger, Font = Theme.Caption, UseMnemonic = false, Visible = false };
    readonly int contentWidth = DisplayScale.Scale(380);
    readonly int padding = DisplayScale.Scale(12);

    ToggleSwitch syncSwitch;

    public event Action OpenRequested;
    public event Action SyncRequested;
    public event Action SettingsRequested;
    public event Action ExitRequested;

    public TrayPopupForm(MonitorService service)
    {
        this.service = service;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        Text = AppInfo.Name;
        content.Padding = new Padding(0, padding / 2, 0, padding / 2);
        Controls.Add(content);

        service.MonitorsChanged += Rebuild;
        service.WriteFailed += ShowWriteError;
        service.SettingsChanged += OnSettingsChanged;
        Rebuild();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ClassStyle |= CS_DROPSHADOW;
            return parameters;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.RoundCorners(Handle); // ignored before Windows 11
    }

    // Opens next to the point that was clicked (the tray icon), inside that screen's working area.
    public void ShowNear(Point anchor)
    {
        Rectangle area = Screen.FromPoint(anchor).WorkingArea;
        int x = anchor.X - Width / 2;
        int y = anchor.Y - Height - Gap;
        if (y < area.Top) y = anchor.Y + Gap;
        x = Math.Max(area.Left + Gap, Math.Min(x, area.Right - Width - Gap));
        y = Math.Max(area.Top + Gap, Math.Min(y, area.Bottom - Height - Gap));
        Location = new Point(x, y);
        errorLabel.Visible = false;
        Show();
        Activate();
        service.Refresh(); // values may have changed with the monitor's own buttons
    }

    void Rebuild()
    {
        SuspendLayout();
        content.SuspendLayout();
        var old = new List<Control>();
        foreach (Control control in content.Controls) old.Add(control);
        content.Controls.Clear();
        foreach (Control control in old)
            if (control != errorLabel) control.Dispose();

        if (service.Monitors.Count == 0)
            AddRow(CreateNote(Loc.T(service.HasLoaded ? "monitors.none" : "monitors.loading")));
        foreach (MonitorInfo monitor in service.Monitors)
            AddMonitor(monitor);
        AddSyncSwitch();

        errorLabel.MaximumSize = new Size(contentWidth - 2 * padding, 0);
        AddRow(errorLabel);
        AddSeparator();
        AddCommand(Glyphs.Monitor, "menu.open", delegate { Raise(OpenRequested); });
        AddCommand(Glyphs.Sync, "menu.sync", delegate { Raise(SyncRequested); });
        AddCommand(Glyphs.Settings, "menu.settings", delegate { Raise(SettingsRequested); });
        AddSeparator();
        AddCommand(Glyphs.Close, "menu.exit", delegate { Raise(ExitRequested); });

        content.ResumeLayout(true);
        ClientSize = new Size(contentWidth, content.PreferredSize.Height);
        ResumeLayout(true);
    }

    void AddMonitor(MonitorInfo monitor)
    {
        var name = new Label
        {
            Text = monitor.IsPrimary ? monitor.Name + "  ·  " + Loc.T("monitor.main") : monitor.Name,
            AutoSize = true,
            Font = Theme.BodyStrong,
            ForeColor = Theme.Text,
            UseMnemonic = false
        };
        AddRow(name).Margin = new Padding(padding, padding / 2, padding, 0);

        if (monitor.Brightness == null)
        {
            AddRow(CreateNote(Loc.T("monitor.unsupported")));
            return;
        }
        AddRow(new FeatureControl(service, monitor, MonitorFeature.Brightness, true));
    }

    // Only offered once a match point exists; setting sync up happens in the app window. No icon, so the label fits.
    void AddSyncSwitch()
    {
        syncSwitch = null;
        if (service.Sync == null || service.Sync.GetPoints(MonitorFeature.Brightness).Count == 0) return;
        syncSwitch = new ToggleSwitch { Checked = service.Sync.IsEnabled(MonitorFeature.Brightness) };
        syncSwitch.CheckedChanged += delegate
        {
            if (syncSwitch.Checked == service.Sync.IsEnabled(MonitorFeature.Brightness)) return;
            service.Sync.SetEnabled(MonitorFeature.Brightness, syncSwitch.Checked);
            service.NotifySettingsChanged();
        };
        var card = new SettingCard(null, Loc.T("sync.brightnessSwitch"), null, syncSwitch) { Height = DisplayScale.Scale(52) };
        AddRow(card).Margin = new Padding(padding, padding / 2, padding, 0);
    }

    // A point saved or removed changes whether the switch exists, so rebuild; otherwise just reflect the state.
    void OnSettingsChanged()
    {
        bool hasPoints = service.Sync.GetPoints(MonitorFeature.Brightness).Count > 0;
        if (hasPoints != (syncSwitch != null)) Rebuild();
        else if (syncSwitch != null) syncSwitch.Checked = service.Sync.IsEnabled(MonitorFeature.Brightness);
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
        Hide();
        if (handler != null) handler();
    }

    void ShowWriteError(string id, MonitorFeature feature, string message)
    {
        errorLabel.Text = string.Format(Loc.T("monitor.writeFailed"), Loc.T("feature." + feature), message);
        errorLabel.Visible = true;
        ClientSize = new Size(contentWidth, content.PreferredSize.Height);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        Hide();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape) Hide();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (var border = new Pen(Theme.ControlBorder))
            e.Graphics.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            service.MonitorsChanged -= Rebuild;
            service.WriteFailed -= ShowWriteError;
            service.SettingsChanged -= OnSettingsChanged;
            errorLabel.Dispose();
        }
        base.Dispose(disposing);
    }
}
