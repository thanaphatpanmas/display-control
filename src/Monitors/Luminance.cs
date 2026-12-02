using System;
using System.Collections.Generic;
using System.Linq;

// Estimated brightness in nits. Nothing here is measured: the peak comes from the EDID or from the user (spec sheet,
// review), and light is assumed to rise in a straight line from the black level at 0 to the peak at the maximum.
// Good enough to start matching monitors; the eye (sync match points) has the final say.
class Luminance
{
    readonly Dictionary<string, int> peakOverrides = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    public const int MaximumPeak = 10000;

    public IEnumerable<KeyValuePair<string, int>> PeakOverrides { get { return peakOverrides; } }

    public int? GetPeakOverride(string monitorId)
    {
        int peak;
        return peakOverrides.TryGetValue(monitorId, out peak) ? peak : (int?)null;
    }

    // Null or 0 goes back to the EDID value.
    public void SetPeakOverride(string monitorId, int? peak)
    {
        if (peak.HasValue && peak.Value > 0) peakOverrides[monitorId] = Math.Min(peak.Value, MaximumPeak);
        else peakOverrides.Remove(monitorId);
    }

    public Luminance Clone()
    {
        var copy = new Luminance();
        foreach (KeyValuePair<string, int> entry in peakOverrides) copy.peakOverrides[entry.Key] = entry.Value;
        return copy;
    }

    public double? PeakOf(MonitorInfo monitor)
    {
        int? peak = GetPeakOverride(monitor.Id);
        if (peak.HasValue) return peak.Value;
        return monitor.Edid == null ? null : monitor.Edid.MaxLuminance;
    }

    static double BlackOf(MonitorInfo monitor)
    {
        return monitor.Edid != null && monitor.Edid.MinLuminance.HasValue ? monitor.Edid.MinLuminance.Value : 0;
    }

    // Null when the monitor has no brightness control or no known peak.
    public double? EstimateNits(MonitorInfo monitor, int level)
    {
        double? peak = PeakOf(monitor);
        if (!peak.HasValue || monitor.Brightness == null) return null;
        return Estimate(level, monitor.Brightness.Maximum, BlackOf(monitor), peak.Value);
    }

    public static double Estimate(int level, int maximumLevel, double black, double peak)
    {
        return black + (peak - black) * level / (double)maximumLevel;
    }

    // The level whose estimate is closest to `nits`, within 0..maximumLevel.
    public static int LevelFor(double nits, int maximumLevel, double black, double peak)
    {
        if (peak <= black) return maximumLevel;
        double level = (nits - black) / (peak - black) * maximumLevel;
        return (int)Math.Max(0, Math.Min(maximumLevel, Math.Round(level, MidpointRounding.AwayFromZero)));
    }

    // Two brightness match points that make sync follow the estimates: everything at 0, and the dimmest monitor's
    // peak with the others at the level that gives the same estimated light. Null unless every monitor is estimable.
    public List<Dictionary<string, int>> EstimatedMatchPoints(IList<MonitorInfo> monitors)
    {
        if (monitors.Count < 2 || monitors.Any(m => EstimateNits(m, 0) == null)) return null;
        double sharedPeak = monitors.Min(m => PeakOf(m).Value);
        var dark = monitors.ToDictionary(m => m.Id, m => 0);
        var bright = monitors.ToDictionary(m => m.Id, m => LevelFor(sharedPeak, m.Brightness.Maximum, BlackOf(m), PeakOf(m).Value));
        return new List<Dictionary<string, int>> { dark, bright };
    }
}
