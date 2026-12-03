using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// How a preset arranges the displays. Keep leaves Windows' arrangement alone.
enum PresetLayout
{
    Keep,
    Extend,
    Duplicate,
    Only
}

enum PresetLight
{
    Keep,
    Off,
    On
}

// The resolution and scale a preset gives one display; either may be left as is (0). The name is shown while the display
// isn't on.
class PresetResolution
{
    public string MonitorId { get; set; }
    public string MonitorName { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int ScalePercent { get; set; }

    public bool HasSize
    {
        get { return Width > 0 && Height > 0; }
    }

    public PresetResolution Clone()
    {
        return (PresetResolution)MemberwiseClone();
    }
}

// A named set of display changes applied in one go, for example "Remote": only one display, 1920 × 1080, light off.
class DisplayPreset
{
    // Each preset is a button in the tray panel and may hold a system-wide shortcut, so the list stays short.
    public const int MaximumCount = 8;
    public const int MaximumNameLength = 40;
    // The scales Windows offers in Settings → Display, in its order; which of them a display takes depends on its resolution.
    public static readonly int[] ScalePercents = { 100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500 };

    public DisplayPreset()
    {
        Resolutions = new List<PresetResolution>();
    }

    public string Name { get; set; }
    public PresetLayout Layout { get; set; }
    // The display left on with PresetLayout.Only: its MonitorInfo.Id, and its name for when it isn't connected.
    public string OnlyMonitorId { get; set; }
    public string OnlyMonitorName { get; set; }
    // At most one per display; a display without one keeps its resolution and scale.
    public List<PresetResolution> Resolutions { get; set; }
    public PresetLight Light { get; set; }
    // Applies the preset from anywhere; Keys.None for no shortcut.
    public Keys Shortcut { get; set; }

    // Duplicate leaves the shared resolution and scale to Windows; Only sets just the display left on.
    public List<PresetResolution> ResolutionsToApply()
    {
        if (Layout == PresetLayout.Duplicate) return new List<PresetResolution>();
        if (Layout == PresetLayout.Only) return Resolutions.Where(r => IsSameMonitor(r.MonitorId, OnlyMonitorId)).ToList();
        return Resolutions.ToList();
    }

    public bool ChangesResolution
    {
        get { return ResolutionsToApply().Count > 0; }
    }

    // Whether the displays that are on look as this preset leaves them: the arrangement (mirrored displays share their
    // bounds), each resolution and scale of a display that is on, and the lights of the displays with brightness. A preset
    // that changes nothing is never in use.
    public bool IsInUse(IList<MonitorInfo> monitors, Func<string, bool> isLightOn)
    {
        if (monitors.Count == 0 || (Layout == PresetLayout.Keep && !ChangesResolution && Light == PresetLight.Keep)) return false;
        bool mirrored = monitors.Count > 1 && monitors.All(m => m.Bounds == monitors[0].Bounds);
        if (Layout == PresetLayout.Extend && (monitors.Count < 2 || mirrored)) return false;
        if (Layout == PresetLayout.Duplicate && !mirrored) return false;
        if (Layout == PresetLayout.Only && (monitors.Count != 1 || !IsSameMonitor(monitors[0].Id, OnlyMonitorId))) return false;
        foreach (PresetResolution resolution in ResolutionsToApply())
        {
            MonitorInfo monitor = monitors.FirstOrDefault(m => IsSameMonitor(m.Id, resolution.MonitorId));
            if (monitor == null) continue;
            if (resolution.HasSize && !HasSize(monitor, resolution.Width, resolution.Height)) return false;
            if (resolution.ScalePercent > 0 && monitor.ScalePercent != resolution.ScalePercent) return false;
        }
        return Light == PresetLight.Keep || monitors.Where(m => m.Brightness != null).All(m => isLightOn(m.Id) == (Light == PresetLight.On));
    }

    // A display turned on its side has its width and height swapped.
    static bool HasSize(MonitorInfo monitor, int width, int height)
    {
        Size size = monitor.Bounds.Size;
        return size == new Size(width, height) || (monitor.RotationDegrees % 180 == 90 && size == new Size(height, width));
    }

    public PresetResolution ResolutionOf(string monitorId)
    {
        return Resolutions.FirstOrDefault(r => IsSameMonitor(r.MonitorId, monitorId));
    }

    // Replaces the display's resolution and keeps its scale; an empty size leaves the resolution as is.
    public void SetResolution(string monitorId, string monitorName, Size size)
    {
        PresetResolution old = ResolutionOf(monitorId);
        SetDisplay(monitorId, monitorName, size, old == null ? 0 : old.ScalePercent);
    }

    // Replaces the display's scale and keeps its resolution; 0 leaves the scale as is.
    public void SetScale(string monitorId, string monitorName, int scalePercent)
    {
        PresetResolution old = ResolutionOf(monitorId);
        SetDisplay(monitorId, monitorName, old == null || !old.HasSize ? Size.Empty : new Size(old.Width, old.Height), scalePercent);
    }

    // A display left entirely as it is has no entry.
    void SetDisplay(string monitorId, string monitorName, Size size, int scalePercent)
    {
        Resolutions.RemoveAll(r => IsSameMonitor(r.MonitorId, monitorId));
        bool hasSize = size.Width > 0 && size.Height > 0;
        if (hasSize || scalePercent > 0)
            Resolutions.Add(new PresetResolution { MonitorId = monitorId, MonitorName = monitorName, Width = hasSize ? size.Width : 0, Height = hasSize ? size.Height : 0, ScalePercent = scalePercent });
    }

    public DisplayPreset Clone()
    {
        var copy = (DisplayPreset)MemberwiseClone();
        copy.Resolutions = Resolutions.Select(r => r.Clone()).ToList();
        return copy;
    }

    // Saving an edited copy keeps this object, which the tray panel and the shortcuts hold.
    public void CopyFrom(DisplayPreset other)
    {
        Name = other.Name;
        Layout = other.Layout;
        OnlyMonitorId = other.OnlyMonitorId;
        OnlyMonitorName = other.OnlyMonitorName;
        Resolutions = other.Resolutions.Select(r => r.Clone()).ToList();
        Light = other.Light;
        Shortcut = other.Shortcut;
    }

    public static bool IsSameMonitor(string first, string second)
    {
        return first != null && string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
    }
}
