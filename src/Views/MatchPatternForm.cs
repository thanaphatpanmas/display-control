using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

enum TestPattern
{
    White,
    Gray,
    Dark,
    GrayRamp,
    ContrastCheck,
    Red,
    Green,
    Blue
}

// Fills one monitor with a test pattern so monitors can be compared side by side, with a control panel for that
// monitor: its settings, moving only this monitor, and a button that saves a brightness match point for sync.
// MatchSession opens one per monitor and keeps them showing the same pattern.
class MatchPatternForm : Form
{
    const int RampSteps = 16;
    const int CheckSteps = 16;
    const int CheckStepSize = 2; // code values between neighbouring squares

    readonly MonitorService service;
    readonly Panel panel = new Panel { BackColor = Theme.Background, ForeColor = Theme.Text };
    readonly FlowLayoutPanel patternButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = Padding.Empty };
    readonly Label helpLabel = new Label { AutoSize = true, ForeColor = Theme.SecondaryText, Font = Theme.Caption, UseMnemonic = false };
    readonly Label statusLabel = new Label { AutoSize = true, ForeColor = Theme.Accent, UseMnemonic = false };
    readonly Font labelFont = Theme.PointFont("Segoe UI", 11f);
    TestPattern pattern = TestPattern.White;

    public event Action<TestPattern> PatternRequested;
    public event Action ToggleControlsRequested;
    public event Action CloseRequested;
    public event Action SaveRequested;

    public MatchPatternForm(MonitorService service, MonitorInfo monitor)
    {
        this.service = service;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = monitor.Bounds;
        Icon = ThemedForm.AppIcon;
        TopMost = true;
        ShowInTaskbar = false;
        KeyPreview = true;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;
        Font = Theme.Body;
        Text = AppInfo.Name + " — " + monitor.Name;
        BuildPanel(monitor);
        panel.Paint += delegate(object sender, PaintEventArgs e)
        {
            using (var border = new Pen(Theme.ControlBorder))
                e.Graphics.DrawRectangle(border, 0, 0, panel.Width - 1, panel.Height - 1);
        };
        Controls.Add(panel);
        ShowPattern(pattern);
    }

    public TestPattern Pattern { get { return pattern; } }

    public bool ControlsVisible
    {
        get { return panel.Visible; }
        set { panel.Visible = value; }
    }

    public void ShowPattern(TestPattern value)
    {
        pattern = value;
        foreach (ThemedButton button in patternButtons.Controls.OfType<ThemedButton>())
            button.Look = (TestPattern)button.Tag == value ? ButtonLook.Accent : ButtonLook.Standard;
        helpLabel.Text = Loc.T("pattern.help." + value);
        LayoutPanel();
        Invalidate();
    }

    public void ShowStatus(string text)
    {
        statusLabel.Text = text;
        LayoutPanel();
    }

    void BuildPanel(MonitorInfo monitor)
    {
        int width = DisplayScale.Scale(780);
        var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(DisplayScale.Scale(14)), Width = width, MaximumSize = new Size(width, 0), MinimumSize = new Size(width, 0) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, DisplayScale.Scale(110)));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var title = new Label { Text = monitor.Name, AutoSize = true, Font = Theme.Subtitle, UseMnemonic = false };
        AddSpanning(table, title);
        AddSpanning(table, new Label { Text = Loc.T("pattern.keys"), AutoSize = true, Font = Theme.Caption, ForeColor = Theme.SecondaryText, Margin = new Padding(0, 0, 0, DisplayScale.Scale(6)) });

        foreach (TestPattern choice in Enum.GetValues(typeof(TestPattern)))
        {
            TestPattern chosen = choice;
            var button = new ThemedButton { Text = ((int)choice + 1) + "  " + Loc.T("pattern." + choice), Tag = choice, Margin = new Padding(0, 0, DisplayScale.Scale(6), DisplayScale.Scale(6)) };
            button.Size = button.GetPreferredSize(Size.Empty);
            button.Click += delegate { if (PatternRequested != null) PatternRequested(chosen); };
            patternButtons.Controls.Add(button);
        }
        AddRow(table, Loc.T("pattern.label"), patternButtons);
        helpLabel.MaximumSize = new Size(width - DisplayScale.Scale(150), 0);
        AddRow(table, string.Empty, helpLabel);

        // One row per feature this monitor has: its slider, and for brightness a button that saves a match point.
        foreach (MonitorFeature feature in MonitorInfo.AllFeatures)
        {
            if (monitor.GetFeature(feature) == null) continue;
            var row = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var control = new FeatureControl(service, monitor, feature, false, false) { Dock = DockStyle.Fill, Margin = new Padding(0, DisplayScale.Scale(2), 0, DisplayScale.Scale(2)) };
            row.Controls.Add(control, 0, 0);
            if (feature == MonitorFeature.Brightness)
            {
                var save = new ThemedButton { Text = Loc.T("pattern.savePoint"), Glyph = Glyphs.Save, Anchor = AnchorStyles.Left, Margin = new Padding(DisplayScale.Scale(8), 0, 0, 0) };
                save.Size = save.GetPreferredSize(Size.Empty);
                save.AccessibleName = Loc.T("pattern.save");
                save.Click += delegate { if (SaveRequested != null) SaveRequested(); };
                row.Controls.Add(save, 1, 0);
            }
            AddRow(table, Loc.T("feature." + feature), row);
        }

        var close = new ThemedButton { Text = Loc.T("pattern.close"), Glyph = Glyphs.Close, Margin = new Padding(0, DisplayScale.Scale(6), 0, 0) };
        close.Size = close.GetPreferredSize(Size.Empty);
        close.Click += delegate { if (CloseRequested != null) CloseRequested(); };
        AddRow(table, string.Empty, close);
        AddRow(table, string.Empty, statusLabel);

        panel.Controls.Add(table);
        panel.Tag = table;
    }

    // Centred near the bottom of the monitor; sized to its content.
    void LayoutPanel()
    {
        var table = (TableLayoutPanel)panel.Tag;
        Size size = table.GetPreferredSize(new Size(table.MaximumSize.Width, 0));
        panel.ClientSize = new Size(table.MaximumSize.Width, size.Height);
        table.Size = panel.ClientSize;
        int margin = DisplayScale.Scale(32);
        panel.Location = new Point((ClientSize.Width - panel.Width) / 2, Math.Max(0, ClientSize.Height - panel.Height - margin));
    }

    static void AddRow(TableLayoutPanel table, string label, Control control)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, UseMnemonic = false, Margin = new Padding(0, DisplayScale.Scale(4), DisplayScale.Scale(8), DisplayScale.Scale(4)) }, 0, row);
        table.Controls.Add(control, 1, row);
    }

    static void AddSpanning(TableLayoutPanel table, Control control)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(control, 0, row);
        table.SetColumnSpan(control, 2);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (panel.Tag != null) LayoutPanel();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape && CloseRequested != null) CloseRequested();
        else if (e.KeyCode == Keys.H && ToggleControlsRequested != null) ToggleControlsRequested();
        else if (e.KeyCode >= Keys.D1 && e.KeyCode - Keys.D1 < Enum.GetValues(typeof(TestPattern)).Length && PatternRequested != null) PatternRequested((TestPattern)(e.KeyCode - Keys.D1));
        else return;
        e.Handled = true;
        e.SuppressKeyPress = true;
    }

    // Clicking the pattern itself brings the hidden controls back.
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (!panel.Visible && ToggleControlsRequested != null) ToggleControlsRequested();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics graphics = e.Graphics;
        switch (pattern)
        {
            case TestPattern.White: graphics.Clear(Gray(255)); break;
            case TestPattern.Gray: graphics.Clear(Gray(128)); break;
            case TestPattern.Dark: graphics.Clear(Gray(26)); break;
            case TestPattern.GrayRamp: PaintRamp(graphics); break;
            case TestPattern.ContrastCheck: PaintContrastCheck(graphics); break;
            case TestPattern.Red: graphics.Clear(Color.FromArgb(255, 0, 0)); break;
            case TestPattern.Green: graphics.Clear(Color.FromArgb(0, 255, 0)); break;
            case TestPattern.Blue: graphics.Clear(Color.FromArgb(0, 0, 255)); break;
        }
    }

    // 16 bars from black to white, each labelled with its code value.
    void PaintRamp(Graphics graphics)
    {
        int width = ClientSize.Width;
        for (int step = 0; step < RampSteps; step++)
        {
            int value = step * 255 / (RampSteps - 1);
            int left = width * step / RampSteps;
            int right = width * (step + 1) / RampSteps;
            using (var brush = new SolidBrush(Gray(value)))
                graphics.FillRectangle(brush, left, 0, right - left, ClientSize.Height);
            TextRenderer.DrawText(graphics, value.ToString(), labelFont, new Rectangle(left, DisplayScale.Scale(24), right - left, DisplayScale.Scale(30)), Gray(value < 128 ? 200 : 40), TextFormatFlags.HorizontalCenter);
        }
    }

    // Top half: squares just above black on black. Bottom half: squares just below white on white.
    // With matching contrast, the same number of squares is visible on every monitor.
    void PaintContrastCheck(Graphics graphics)
    {
        int width = ClientSize.Width;
        int half = ClientSize.Height / 2;
        graphics.Clear(Gray(0));
        using (var white = new SolidBrush(Gray(255)))
            graphics.FillRectangle(white, 0, half, width, ClientSize.Height - half);

        int square = Math.Min(width / (CheckSteps + 2), half / 3);
        int left = (width - square * CheckSteps) / 2;
        for (int step = 1; step <= CheckSteps; step++)
        {
            int x = left + (step - 1) * square;
            DrawCheckSquare(graphics, x, half / 2 - square, square, step * CheckStepSize, Gray(110));
            DrawCheckSquare(graphics, x, half + half / 2 - square, square, 255 - step * CheckStepSize, Gray(140));
        }
    }

    void DrawCheckSquare(Graphics graphics, int x, int y, int size, int value, Color labelColor)
    {
        int inset = Math.Max(2, size / 10);
        using (var brush = new SolidBrush(Gray(value)))
            graphics.FillRectangle(brush, x + inset, y + inset, size - 2 * inset, size - 2 * inset);
        TextRenderer.DrawText(graphics, value.ToString(), labelFont, new Rectangle(x, y + size + DisplayScale.Scale(4), size, DisplayScale.Scale(24)), labelColor, TextFormatFlags.HorizontalCenter);
    }

    static Color Gray(int value)
    {
        return Color.FromArgb(value, value, value);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) labelFont.Dispose();
        base.Dispose(disposing);
    }
}
