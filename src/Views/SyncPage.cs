using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// The "Sync brightness" page of the app window, in the order it is used: how it works, then 1. make the displays look
// the same (sliders that move one display at a time), 2. save that as a match point, 3. switch sync on.
class SyncPage : StackPanel
{
    const int EditorWidth = 380;
    const int PointListHeight = 96;

    readonly MonitorService service;
    ToggleSwitch toggle;
    ListBox pointList;

    public SyncPage(MonitorService service)
    {
        this.service = service;
        Padding = new Padding(DisplayScale.Scale(32), DisplayScale.Scale(24), DisplayScale.Scale(32), DisplayScale.Scale(32));
        MaxContentWidth = 900;

        Controls.Add(TextLabels.Title(Loc.T("sync.title")));
        Controls.Add(TextLabels.Section(Loc.T("sync.howTitle")));
        Controls.Add(TextLabels.Note(Loc.T("sync.how")));

        List<MonitorInfo> monitors = service.Monitors.Where(m => m.Brightness != null).ToList();
        if (monitors.Count < 2)
        {
            Controls.Add(TextLabels.Note(Loc.T("sync.needsTwo")));
            return;
        }

        Controls.Add(TextLabels.Section(Loc.T("sync.matchStep")));
        Controls.Add(TextLabels.Note(Loc.T("sync.matchHint")));
        var patternsButton = new ThemedButton { Text = Loc.T("pattern.open"), Glyph = Glyphs.Picture };
        patternsButton.Size = patternsButton.GetPreferredSize(Size.Empty);
        patternsButton.Click += delegate { MatchSession.Start(service); };
        Controls.Add(new SettingCard(Glyphs.Picture, Loc.T("sync.patternsTitle"), Loc.T("sync.patternsHint"), patternsButton));
        foreach (MonitorInfo monitor in monitors)
        {
            var control = new FeatureControl(service, monitor, MonitorFeature.Brightness, false, false) { Width = DisplayScale.Scale(EditorWidth) };
            Controls.Add(new SettingCard(Glyphs.Monitor, monitor.Name, null, control));
        }

        Controls.Add(TextLabels.Section(Loc.T("sync.saveStep")));
        Controls.Add(TextLabels.Note(Loc.T("sync.saveHint")));
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        var saveButton = new ThemedButton { Text = Loc.T("sync.savePoint"), Glyph = Glyphs.Save, Look = ButtonLook.Accent, Margin = Padding.Empty };
        saveButton.Size = saveButton.GetPreferredSize(Size.Empty);
        saveButton.Click += delegate { service.SaveMatchPoint(); };
        buttons.Controls.Add(saveButton);
        if (service.Luminance != null)
        {
            var estimateButton = new ThemedButton { Text = Loc.T("sync.fromEstimates"), Margin = new Padding(DisplayScale.Scale(8), 0, 0, 0) };
            estimateButton.Size = estimateButton.GetPreferredSize(Size.Empty);
            estimateButton.Click += delegate { UseEstimatedPoints(monitors); };
            buttons.Controls.Add(estimateButton);
        }
        buttons.Size = buttons.PreferredSize;
        Controls.Add(new SettingCard(Glyphs.List, Loc.T("sync.points"), null, buttons));
        Controls.Add(CreatePointList());

        Controls.Add(TextLabels.Section(Loc.T("sync.turnOnStep")));
        toggle = new ToggleSwitch();
        toggle.CheckedChanged += delegate
        {
            if (toggle.Checked == service.Sync.IsEnabled) return;
            service.Sync.IsEnabled = toggle.Checked;
            service.NotifySettingsChanged();
        };
        Controls.Add(new SettingCard(Glyphs.Sync, Loc.T("sync.brightnessSwitch"), Loc.T("sync.switchHint"), toggle));

        ShowSyncState();
        service.SettingsChanged += ShowSyncState;
    }

    // The saved points in a list (it scrolls, however many there are) with a remove button under it.
    Control CreatePointList()
    {
        var card = new CardPanel();
        pointList = new ListBox
        {
            Dock = DockStyle.Fill,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = DisplayScale.Scale(28),
            BorderStyle = BorderStyle.None,
            IntegralHeight = false,
            HorizontalScrollbar = true,
            BackColor = Theme.Card,
            ForeColor = Theme.Text,
            Font = Theme.Body
        };
        ListBox points = pointList;
        points.HandleCreated += delegate { if (Theme.IsDark) NativeMethods.SetWindowTheme(points.Handle, "DarkMode_Explorer", null); };
        points.DrawItem += DrawPoint;

        var removeButton = new ThemedButton { Text = Loc.T("sync.removePoint"), Glyph = Glyphs.Delete, Enabled = false, Dock = DockStyle.Right };
        removeButton.Width = removeButton.GetPreferredSize(Size.Empty).Width;
        points.SelectedIndexChanged += delegate { removeButton.Enabled = points.SelectedIndex >= 0 && service.Sync.Points.Count > 0; };
        removeButton.Click += delegate
        {
            if (points.SelectedIndex < 0) return;
            service.Sync.RemovePoint(points.SelectedIndex);
            service.NotifySettingsChanged();
        };
        var bar = new Panel { Dock = DockStyle.Bottom, Height = DisplayScale.Scale(40), Padding = new Padding(0, DisplayScale.Scale(8), 0, 0) };
        bar.Controls.Add(removeButton);

        card.Controls.Add(points);
        card.Controls.Add(bar);
        card.Height = DisplayScale.Scale(PointListHeight) + bar.Height + card.Padding.Vertical;
        return card;
    }

    void DrawPoint(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var list = (ListBox)sender;
        bool selected = (e.State & DrawItemState.Selected) != 0 && list.Enabled;
        Color background = selected ? Theme.SubtleHover : Theme.Card;
        if (selected) Theme.FillRounded(e.Graphics, e.Bounds, DisplayScale.Scale(4), background, Color.Transparent);
        else using (var brush = new SolidBrush(background)) e.Graphics.FillRectangle(brush, e.Bounds);
        var textBounds = new Rectangle(e.Bounds.X + DisplayScale.Scale(8), e.Bounds.Y, e.Bounds.Width - DisplayScale.Scale(8), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), list.Font, textBounds, list.Enabled ? Theme.Text : Theme.SecondaryText,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }

    // Replaces the points with the two that make sync follow the "≈ nits" estimates; the user then refines by eye.
    void UseEstimatedPoints(List<MonitorInfo> monitors)
    {
        List<Dictionary<string, int>> estimated = service.Luminance.EstimatedMatchPoints(monitors);
        if (estimated == null)
        {
            MessageBox.Show(FindForm(), Loc.T("sync.fromEstimatesNeedsPeak"), AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (service.Sync.Points.Count > 0 &&
            MessageBox.Show(FindForm(), Loc.T("sync.replacePoints"), AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        service.Sync.ClearPoints();
        foreach (Dictionary<string, int> point in estimated) service.Sync.AddPoint(point);
        service.Sync.IsEnabled = true;
        service.NotifySettingsChanged();
    }

    void ShowSyncState()
    {
        IList<Dictionary<string, int>> saved = service.Sync.Points;
        toggle.Enabled = saved.Count > 0;
        toggle.Checked = service.Sync.IsEnabled;

        pointList.BeginUpdate();
        pointList.Items.Clear();
        foreach (Dictionary<string, int> point in saved)
            pointList.Items.Add(DescribePoint(point));
        if (pointList.Items.Count == 0) pointList.Items.Add(Loc.T("sync.noPoints"));
        pointList.Enabled = saved.Count > 0;
        pointList.EndUpdate();
    }

    // "ARZOPA-315 20  =  LG ULTRAFINE 56"; a monitor that is not connected now is shown by its id.
    string DescribePoint(Dictionary<string, int> point)
    {
        return string.Join("  =  ", point.Select(level =>
        {
            MonitorInfo monitor = service.Monitors.FirstOrDefault(m => m.Id == level.Key);
            return (monitor == null ? level.Key : monitor.Name) + " " + level.Value;
        }).ToArray());
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) service.SettingsChanged -= ShowSyncState;
        base.Dispose(disposing);
    }
}
