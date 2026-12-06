using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

// Settings a monitor can have. The gains are the red/green/blue levels of the monitor's own colour adjustment.
enum MonitorFeature
{
    Brightness,
    Contrast,
    RedGain,
    GreenGain,
    BlueGain
}

enum MonitorBackend
{
    None,
    DdcCi,
    Wmi
}

class FeatureRange
{
    public int Current { get; set; }
    public int Maximum { get; private set; }

    public FeatureRange(int current, int maximum)
    {
        Current = current;
        Maximum = maximum;
    }
}

// A snapshot of one connected monitor, taken by MonitorService.Refresh. Only Current values change afterwards.
class MonitorInfo
{
    public static readonly MonitorFeature[] AllFeatures = (MonitorFeature[])Enum.GetValues(typeof(MonitorFeature));
    public static readonly MonitorFeature[] PictureFeatures = { MonitorFeature.Brightness, MonitorFeature.Contrast };
    public static readonly MonitorFeature[] ColorFeatures = { MonitorFeature.RedGain, MonitorFeature.GreenGain, MonitorFeature.BlueGain };

    readonly Dictionary<MonitorFeature, FeatureRange> features = new Dictionary<MonitorFeature, FeatureRange>();

    public string Id { get; set; }
    public string Name { get; set; }
    public bool IsPrimary { get; set; }
    public Rectangle Bounds { get; set; }
    public int ScalePercent { get; set; }
    public int RefreshRate { get; set; }
    public int RotationDegrees { get; set; }
    public MonitorBackend Backend { get; set; }
    public EdidInfo Edid { get; set; } // null when Windows has none for this monitor
    // Resolutions Windows offers for this display, largest first; null when unknown.
    public IList<Size> Resolutions { get; set; }

    public bool HasSameReadings(MonitorInfo other)
    {
        if (Id != other.Id || Name != other.Name || IsPrimary != other.IsPrimary || Bounds != other.Bounds ||
            ScalePercent != other.ScalePercent || RefreshRate != other.RefreshRate ||
            RotationDegrees != other.RotationDegrees || Backend != other.Backend ||
            !SameEdid(Edid, other.Edid))
            return false;
        if (Resolutions == null ? other.Resolutions != null :
            other.Resolutions == null || !Resolutions.SequenceEqual(other.Resolutions))
            return false;

        foreach (MonitorFeature feature in AllFeatures)
        {
            FeatureRange current = GetFeature(feature);
            FeatureRange next = other.GetFeature(feature);
            if (current == null ? next != null : next == null ||
                current.Current != next.Current || current.Maximum != next.Maximum)
                return false;
        }
        return true;
    }

    static bool SameEdid(EdidInfo first, EdidInfo second)
    {
        if (ReferenceEquals(first, second)) return true;
        return first != null && second != null && first.ManufacturerId == second.ManufacturerId &&
            first.ProductCode == second.ProductCode && first.ModelName == second.ModelName &&
            first.Year == second.Year && first.MaxLuminance == second.MaxLuminance &&
            first.MinLuminance == second.MinLuminance;
    }

    public FeatureRange Brightness
    {
        get { return GetFeature(MonitorFeature.Brightness); }
        set { SetFeature(MonitorFeature.Brightness, value); }
    }

    public FeatureRange Contrast
    {
        get { return GetFeature(MonitorFeature.Contrast); }
        set { SetFeature(MonitorFeature.Contrast, value); }
    }

    // Null when the monitor does not support the feature.
    public FeatureRange GetFeature(MonitorFeature feature)
    {
        FeatureRange range;
        return features.TryGetValue(feature, out range) ? range : null;
    }

    public void SetFeature(MonitorFeature feature, FeatureRange range)
    {
        if (range == null) features.Remove(feature);
        else features[feature] = range;
    }
}
