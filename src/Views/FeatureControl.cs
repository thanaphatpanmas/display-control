using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// [−] slider [+] [value] for one monitor feature, optionally with a lock button. Every way of changing it moves one unit
// at a time or sets an exact number, and it follows changes made in other windows through MonitorService.ValueChanged.
// While the feature is locked everything but the lock button is disabled.
class FeatureControl : TableLayoutPanel
{
    readonly MonitorService service;
    readonly string monitorId;
    readonly MonitorFeature feature;
    readonly bool moveSyncedMonitors;
    readonly UnitSlider slider = new UnitSlider { Dock = DockStyle.Fill };
    readonly NumberBox valueBox = new NumberBox { Minimum = 0, TextAlign = HorizontalAlignment.Center };
    readonly InputFrame valueFrame;
    // Brightness only: estimated light. Fixed width so the slider doesn't jump as the number changes.
    readonly Label nitsLabel = new Label { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Anchor = AnchorStyles.Left, ForeColor = Theme.SecondaryText, Font = Theme.Caption, UseMnemonic = false };
    readonly List<Control> valueControls = new List<Control>();
    readonly string label;
    ThemedButton lockButton;
    bool isShowingValue;

    // moveSyncedMonitors is false on the sync page, where each monitor is matched by hand.
    public FeatureControl(MonitorService service, MonitorInfo monitor, MonitorFeature feature, bool compact, bool moveSyncedMonitors = true, bool showsLockButton = false)
    {
        this.service = service;
        monitorId = monitor.Id;
        this.feature = feature;
        this.moveSyncedMonitors = moveSyncedMonitors;
        FeatureRange range = monitor.GetFeature(feature);

        // The container sets the width; the height fits one row of controls.
        Height = DisplayScale.Scale(32);
        RowCount = 1;
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Margin = Padding.Empty;
        valueFrame = new InputFrame(valueBox) { Width = DisplayScale.Scale(58), Anchor = AnchorStyles.Left, Margin = new Padding(DisplayScale.Scale(6), 0, 0, 0) };
        slider.Margin = new Padding(DisplayScale.Scale(4), 0, DisplayScale.Scale(4), 0);

        label = Loc.T("feature." + feature) + " — " + monitor.Name;
        slider.AccessibleName = label;
        valueBox.AccessibleName = string.Format(Loc.T("control.exactValue"), label);

        var columns = new List<Control>();
        if (!compact) columns.Add(CreateStepButton(-1, label));
        columns.Add(slider);
        if (!compact) columns.Add(CreateStepButton(1, label));
        columns.Add(valueFrame);
        // Contrast rows in the app window keep the (empty) column so their slider lines up with brightness.
        if (feature == MonitorFeature.Brightness || !compact)
        {
            nitsLabel.Size = new Size(DisplayScale.Scale(compact ? 66 : 78), DisplayScale.Scale(28));
            nitsLabel.Margin = new Padding(DisplayScale.Scale(6), 0, 0, 0);
            columns.Add(nitsLabel);
        }
        // The estimate is information, not input; a disabled Label is drawn in the system grey, unreadable in dark mode.
        valueControls.AddRange(columns.Where(c => c != nitsLabel));
        if (showsLockButton && range != null) columns.Add(CreateLockButton());
        ColumnCount = columns.Count;
        foreach (Control column in columns)
        {
            ColumnStyles.Add(column == slider ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.AutoSize));
            Controls.Add(column, Controls.Count, 0);
        }

        if (range == null)
        {
            foreach (Control child in Controls) child.Enabled = false;
            return;
        }

        slider.Maximum = range.Maximum;
        valueBox.Maximum = range.Maximum;
        ShowValue(range.Current);
        slider.ValueChangedByUser += delegate { Apply(slider.Value); };
        valueBox.ValueChanged += delegate { if (!isShowingValue) Apply(valueBox.Value); };
        service.ValueChanged += OnServiceValueChanged;
        service.SettingsChanged += OnSettingsChanged;
        ShowLock();
    }

    public UnitSlider Slider { get { return slider; } }

    public bool IsLocked { get { return service.IsLocked(monitorId, feature); } }

    ThemedButton CreateLockButton()
    {
        lockButton = new ThemedButton
        {
            GlyphPointSize = 10f,
            IsIconOnly = true,
            Look = ButtonLook.Subtle,
            Size = new Size(DisplayScale.Scale(32), DisplayScale.Scale(32)),
            Margin = new Padding(DisplayScale.Scale(4), 0, 0, 0),
            Anchor = AnchorStyles.None
        };
        lockButton.Click += delegate
        {
            service.Locks.SetLocked(monitorId, feature, !IsLocked);
            service.NotifySettingsChanged();
        };
        return lockButton;
    }

    // A new peak value changes the estimate; a lock may have been switched here or elsewhere.
    void OnSettingsChanged()
    {
        ShowEstimate();
        ShowLock();
    }

    void ShowLock()
    {
        bool locked = IsLocked;
        foreach (Control control in valueControls) control.Enabled = !locked;
        if (lockButton == null) return;
        lockButton.Glyph = locked ? Glyphs.Lock : Glyphs.Unlock;
        lockButton.IsSelected = locked;
        lockButton.AccessibleName = string.Format(Loc.T(locked ? "lock.unlockOne" : "lock.lockOne"), label);
    }

    ThemedButton CreateStepButton(int units, string label)
    {
        var button = new ThemedButton
        {
            Glyph = units < 0 ? Glyphs.Remove : Glyphs.Add,
            GlyphPointSize = 10f,
            IsIconOnly = true,
            Look = ButtonLook.Subtle,
            Size = new Size(DisplayScale.Scale(32), DisplayScale.Scale(32)),
            Margin = Padding.Empty,
            Anchor = AnchorStyles.None,
            AccessibleName = string.Format(Loc.T(units < 0 ? "control.decrease" : "control.increase"), label)
        };
        button.Click += delegate { slider.StepBy(units); };
        return button;
    }

    void Apply(int value)
    {
        if (moveSyncedMonitors) service.Set(monitorId, feature, value);
        else service.SetWithoutSync(monitorId, feature, value);
    }

    public string MonitorId { get { return monitorId; } }

    // A refresh reads new values without raising ValueChanged; the panel passes them on instead of rebuilding.
    public void ShowValueOf(MonitorInfo monitor)
    {
        FeatureRange range = monitor.GetFeature(feature);
        if (range != null) ShowValue(range.Current);
    }

    void OnServiceValueChanged(string id, MonitorFeature changedFeature, int value)
    {
        if (id == monitorId && changedFeature == feature) ShowValue(value);
    }

    void ShowValue(int value)
    {
        isShowingValue = true;
        slider.Value = value;
        valueBox.Value = value;
        isShowingValue = false;
        ShowEstimate();
    }

    void ShowEstimate()
    {
        if (feature != MonitorFeature.Brightness) return;
        double? nits = service.EstimateNits(monitorId, slider.Value);
        nitsLabel.Text = nits.HasValue ? string.Format(Loc.T("nits.estimate"), FormatNits(nits.Value)) : string.Empty;
    }

    public static string FormatNits(double nits)
    {
        return nits < 10 ? nits.ToString("0.#") : Math.Round(nits).ToString("0");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            service.ValueChanged -= OnServiceValueChanged;
            service.SettingsChanged -= OnSettingsChanged;
        }
        base.Dispose(disposing);
    }
}
