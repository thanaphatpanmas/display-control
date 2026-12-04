using System;
using System.Drawing;
using System.Windows.Forms;

// The tray icon's left click with Settings → "When the icon is clicked" → window (the default): the tray panel in a window
// centred on the display with the pointer, the same size as Snapshot's and Script Tray's (440 × 520). The panel scrolls when
// it is taller. The close button or Esc closes it, and so does choosing a preset.
class TrayDialog : ThemedForm
{
    const int EdgeMargin = 16;
    const int ControlHeight = 32;
    const int DialogWidth = 440;
    const int DialogHeight = 520;
    const int PanelPadding = 12; // TrayPanel's own inset of its rows

    readonly TrayPanel panel;

    public TrayDialog(MonitorService service)
    {
        Text = AppInfo.Name;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        KeyPreview = true;
        ClientSize = new Size(DisplayScale.Scale(DialogWidth), DisplayScale.Scale(DialogHeight));
        // The panel insets its rows itself, so the sides give only the rest of the edge margin.
        int side = DisplayScale.Scale(EdgeMargin - PanelPadding);
        Padding = new Padding(side, DisplayScale.Scale(EdgeMargin), side, DisplayScale.Scale(EdgeMargin));

        var body = new StackPanel { Dock = DockStyle.Fill };
        Controls.Add(body);
        Controls.Add(new Panel { Dock = DockStyle.Top, Height = DisplayScale.Scale(8) });
        Controls.Add(CreateHeader());
        panel = new TrayPanel(service, body.ClientSize.Width);
        panel.CloseRequested += delegate { BeginInvoke(new Action(Close)); };
        body.Controls.Add(panel);
        // The client width leaves out the scrollbar while there is one, so the rows always fit the visible width.
        body.Layout += delegate { panel.ContentWidth = body.ClientSize.Width; };

        StartPosition = FormStartPosition.Manual;
        Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
    }

    public TrayPanel Panel { get { return panel; } }

    // As in Script Tray's picker: the title on the left and the close button on the right, in one row.
    Control CreateHeader()
    {
        int controlHeight = DisplayScale.Scale(ControlHeight);
        int side = DisplayScale.Scale(PanelPadding);
        int gapBelow = DisplayScale.Scale(4);
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = controlHeight + gapBelow,
            Padding = new Padding(side, 0, side, gapBelow)
        };
        var closeButton = new ThemedButton
        {
            Glyph = Glyphs.Close,
            Look = ButtonLook.Subtle,
            IsIconOnly = true,
            AccessibleName = Loc.T("tray.close"),
            Size = new Size(controlHeight, controlHeight),
            Dock = DockStyle.Right
        };
        closeButton.Click += delegate { Close(); };
        var title = new Label
        {
            Text = AppInfo.Name,
            Dock = DockStyle.Fill,
            Font = Theme.Subtitle,
            ForeColor = Theme.Text,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false
        };
        header.Controls.Add(title);
        header.Controls.Add(closeButton);
        return header;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode != Keys.Escape) return;
        e.Handled = true;
        e.SuppressKeyPress = true;
        Close();
    }

    // A thin outline, since the window has no frame (Windows 11 adds its own rounded border and shadow on top).
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (var pen = new Pen(Theme.ControlBorder))
            e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.RoundCorners(Handle);
    }
}
