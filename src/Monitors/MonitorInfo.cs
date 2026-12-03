using System;
using System.Collections.Generic;
using System.Drawing;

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
