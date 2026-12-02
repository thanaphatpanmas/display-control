using System;
using System.Collections.Generic;
using System.Linq;

// Keeps monitors visually matched. The user saves "match points": levels at which the monitors looked equally
// bright (or equally contrasty) side by side. Moving one monitor then moves the others along the line through those
// points, because one unit of brightness is a different amount of light on each model.
class SyncProfile
{
    readonly Dictionary<MonitorFeature, bool> enabled = new Dictionary<MonitorFeature, bool>();
    readonly Dictionary<MonitorFeature, List<Dictionary<string, int>>> points = new Dictionary<MonitorFeature, List<Dictionary<string, int>>>();

    public SyncProfile()
    {
        foreach (MonitorFeature feature in Enum.GetValues(typeof(MonitorFeature)))
        {
            enabled[feature] = false;
            points[feature] = new List<Dictionary<string, int>>();
        }
    }

    // Sync only runs while it is switched on and there is something to map with.
    public bool IsActive(MonitorFeature feature)
    {
        return enabled[feature] && points[feature].Count > 0;
    }

    public bool IsEnabled(MonitorFeature feature)
    {
        return enabled[feature];
    }

    public void SetEnabled(MonitorFeature feature, bool value)
    {
        enabled[feature] = value;
    }

    // Each point maps monitor id -> level, as saved together.
    public IList<Dictionary<string, int>> GetPoints(MonitorFeature feature)
    {
        return points[feature].AsReadOnly();
    }

    public void AddPoint(MonitorFeature feature, IDictionary<string, int> levels)
    {
        points[feature].Add(new Dictionary<string, int>(levels));
    }

    public void ClearPoints(MonitorFeature feature)
    {
        points[feature].Clear();
        enabled[feature] = false;
    }

    public void RemovePoint(MonitorFeature feature, int index)
    {
        points[feature].RemoveAt(index);
        if (points[feature].Count == 0) enabled[feature] = false;
    }

    public SyncProfile Clone()
    {
        var copy = new SyncProfile();
        foreach (MonitorFeature feature in enabled.Keys)
        {
            copy.enabled[feature] = enabled[feature];
            foreach (Dictionary<string, int> point in points[feature]) copy.AddPoint(feature, point);
        }
        return copy;
    }

    // The levels the other monitors should take when `sourceId` is set to `value`. Monitors that lack the feature
    // or appear in no saved point together with the source are left alone.
    public List<KeyValuePair<string, int>> TargetsFor(MonitorFeature feature, string sourceId, int value, IEnumerable<MonitorInfo> monitors)
    {
        var targets = new List<KeyValuePair<string, int>>();
        if (!IsActive(feature)) return targets;
        foreach (MonitorInfo monitor in monitors)
        {
            FeatureRange range = monitor.GetFeature(feature);
            if (monitor.Id == sourceId || range == null) continue;
            int level = Map(points[feature], sourceId, monitor.Id, value, range.Maximum);
            if (level >= 0) targets.Add(new KeyValuePair<string, int>(monitor.Id, level));
        }
        return targets;
    }

    // Piecewise-linear through the saved (source, target) pairs, extended past the ends with the nearest segment's
    // slope and clamped to 0..targetMaximum. One point keeps a constant offset. Returns -1 when no point has both.
    public static int Map(IEnumerable<IDictionary<string, int>> savedPoints, string sourceId, string targetId, int value, int targetMaximum)
    {
        var byLevel = new SortedDictionary<int, int>();
        foreach (IDictionary<string, int> point in savedPoints)
        {
            int x, y;
            if (point.TryGetValue(sourceId, out x) && point.TryGetValue(targetId, out y)) byLevel[x] = y; // a later point at the same level wins
        }
        if (byLevel.Count == 0) return -1;

        var pairs = byLevel.ToList();
        double mapped;
        if (pairs.Count == 1)
        {
            mapped = pairs[0].Value + (value - pairs[0].Key);
        }
        else
        {
            int segment = 0;
            while (segment < pairs.Count - 2 && value > pairs[segment + 1].Key) segment++;
            KeyValuePair<int, int> low = pairs[segment], high = pairs[segment + 1];
            mapped = low.Value + (value - low.Key) * (high.Value - low.Value) / (double)(high.Key - low.Key);
        }
        return Math.Max(0, Math.Min(targetMaximum, (int)Math.Round(mapped, MidpointRounding.AwayFromZero)));
    }
}
