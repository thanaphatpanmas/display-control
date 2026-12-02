using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// The panel that opens from a click on the tray icon: per monitor its light switch and the sliders chosen on the
// Overview page (brightness by default), then app commands. It hides as soon as it loses focus, like a menu.
class TrayPopupForm : Form
{
    const int CS_DROPSHADOW = 0x20000;
    const int Gap = 8;

    readonly MonitorService service;
    readonly FlowLayoutPanel content = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Location = Point.Empty };
    readonly Label errorLabel = new Label { AutoSize = true, ForeColor = Theme.Danger, Font = Theme.Caption, UseMnemonic = false, Visible = false };
    readonly int contentWidth = DisplayScale.Scale(380);
    readonly int padding = DisplayScale.Scale(12);
    readonly float layoutFactor = DisplayScale.Factor;

    readonly Timer dismissInactivePopup = new Timer { Interval = 25 };
    string shownFeatures;
    string shownLayout;

    public event Action OpenRequested;
    public event Action SettingsRequested;
    public event Action CheckUpdatesRequested;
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
        dismissInactivePopup.Tick += DismissInactivePopup;

        service.MonitorsChanged += OnMonitorsChanged;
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

    protected override bool ShowWithoutActivation { get { return true; } }

    public float LayoutFactor
    {
        get { return layoutFactor; }
    }

    // Opens next to the clicked tray icon, inside that screen's working area.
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
        dismissInactivePopup.Start();
        service.Refresh(); // values may have changed with the monitor's own buttons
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
        ClientSize = new Size(contentWidth, content.PreferredSize.Height);
        ResumeLayout(true);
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

    string ShownFeatures()
    {
        return string.Join(",", MonitorInfo.AllFeatures.Where(service.IsShownInOverview).Select(f => f.ToString()).ToArray());
    }

    // A different choice on the Overview page changes the rows; locks and lights update their own controls.
    void OnSettingsChanged()
    {
        if (ShownFeatures() != shownFeatures) Rebuild();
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

    // After a right click the shell activates the tray icon's own hidden window (for a context menu the app doesn't
    // have); losing focus to an invisible window of this app keeps the panel open and takes the focus back.
    protected override void WndProc(ref Message m)
    {
        const int WM_ACTIVATE = 0x0006;
        if (m.Msg == WM_ACTIVATE && ((int)m.WParam & 0xFFFF) == 0 && IsHiddenWindowOfThisApp(m.LParam))
        {
            if (ContainsFocus) BeginInvoke((Action)Activate);
            return;
        }
        base.WndProc(ref m);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);

    // Control.MouseButtons reads this thread's input state, which can still hold the right click that opened the panel
    // (the click went to the taskbar, not here) and closed it at once; the live state comes from GetAsyncKeyState.
    void DismissInactivePopup(object sender, EventArgs e)
    {
        bool buttonDown = GetAsyncKeyState((int)Keys.LButton) < 0 || GetAsyncKeyState((int)Keys.RButton) < 0 || GetAsyncKeyState((int)Keys.MButton) < 0;
        if (GetAsyncKeyState((int)Keys.Escape) < 0 || (buttonDown && !Bounds.Contains(Cursor.Position)))
            Hide();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) dismissInactivePopup.Stop();
        base.OnVisibleChanged(e);
    }

    protected override void OnActivated(EventArgs e)
    {
        dismissInactivePopup.Stop();
        base.OnActivated(e);
    }

    static bool IsHiddenWindowOfThisApp(IntPtr windowHandle)
    {
        int processId;
        if (windowHandle == IntPtr.Zero || NativeMethods.IsWindowVisible(windowHandle)) return false;
        NativeMethods.GetWindowThreadProcessId(windowHandle, out processId);
        return processId == System.Diagnostics.Process.GetCurrentProcess().Id;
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
            dismissInactivePopup.Dispose();
            service.MonitorsChanged -= OnMonitorsChanged;
            service.WriteFailed -= ShowWriteError;
            service.SettingsChanged -= OnSettingsChanged;
            errorLabel.Dispose();
        }
        base.Dispose(disposing);
    }
}
