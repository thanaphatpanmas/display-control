using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// The setting cards shared by a display's page and the Overview: one feature with its icon, range and slider, and
// section headers with a switch that locks every setting in the section.
static class FeatureCards
{
    const int EditorWidth = 416;
    static readonly Color RedGlyph = Color.FromArgb(232, 72, 85);
    static readonly Color GreenGlyph = Color.FromArgb(76, 175, 80);
    static readonly Color BlueGlyph = Color.FromArgb(0, 120, 212);

    public static SettingCard Create(MonitorService service, MonitorInfo monitor, MonitorFeature feature)
    {
        FeatureRange range = monitor.GetFeature(feature);
        var control = new FeatureControl(service, monitor, feature, false, showsLockButton: service.Locks != null) { Width = DisplayScale.Scale(EditorWidth) };
        string description = range == null ? Loc.T("monitor.notSupported") : "0 – " + range.Maximum;
        return new SettingCard(GlyphFor(feature), Loc.T("feature." + feature), description, control) { GlyphColor = GlyphColorFor(feature) };
    }

    // "Picture" or "Color (RGB)" with "Lock all [switch]" on the right; the switch is on while every listed feature the
    // monitor has is locked. Without locks (or any of the features) it is a plain section title.
    public static Control SectionHeader(MonitorService service, MonitorInfo monitor, string title, IEnumerable<MonitorFeature> features)
    {
        MonitorFeature[] supported = features.Where(f => monitor.GetFeature(f) != null).ToArray();
        if (service.Locks == null || supported.Length == 0) return TextLabels.Section(title);

        Label section = TextLabels.Section(title);
        var header = new Panel { BackColor = Theme.Background, Height = DisplayScale.Scale(32), Margin = new Padding(0, DisplayScale.Scale(12), 0, DisplayScale.Scale(4)) };
        var toggle = new ToggleSwitch { Dock = DockStyle.Right, AccessibleName = string.Format(Loc.T("lock.lockAllNamed"), title) };
        var caption = new Label
        {
            Text = Loc.T("lock.lockAll"),
            AutoSize = false,
            Dock = DockStyle.Right,
            Width = TextRenderer.MeasureText(Loc.T("lock.lockAll"), Theme.Body).Width + DisplayScale.Scale(12),
            ForeColor = Theme.SecondaryText,
            TextAlign = ContentAlignment.MiddleRight,
            UseMnemonic = false
        };
        header.Controls.Add(new Label { Text = title, Font = Theme.BodyStrong, ForeColor = Theme.Text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, AutoEllipsis = true });
        header.Controls.Add(caption);
        header.Controls.Add(toggle);
        section.Dispose();

        bool showing = false;
        Action show = delegate
        {
            showing = true;
            toggle.Checked = supported.All(f => service.IsLocked(monitor.Id, f));
            showing = false;
        };
        toggle.CheckedChanged += delegate
        {
            if (showing) return;
            foreach (MonitorFeature feature in supported) service.Locks.SetLocked(monitor.Id, feature, toggle.Checked);
            service.NotifySettingsChanged();
        };
        show();
        service.SettingsChanged += show; // a single slider's lock can turn "all locked" on or off
        header.Disposed += delegate { service.SettingsChanged -= show; };
        return header;
    }

    static string GlyphFor(MonitorFeature feature)
    {
        switch (feature)
        {
            case MonitorFeature.Brightness: return Glyphs.Brightness;
            case MonitorFeature.Contrast: return Glyphs.Contrast;
            default: return Glyphs.CircleFill;
        }
    }

    // Color.Empty draws the glyph in the text colour; the RGB rows show their channel's colour instead.
    static Color GlyphColorFor(MonitorFeature feature)
    {
        switch (feature)
        {
            case MonitorFeature.RedGain: return RedGlyph;
            case MonitorFeature.GreenGain: return GreenGlyph;
            case MonitorFeature.BlueGain: return BlueGlyph;
            default: return Color.Empty;
        }
    }
}
