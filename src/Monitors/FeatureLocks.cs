using System;
using System.Collections.Generic;
using System.Linq;

// Settings the user locked per monitor, so they can't be changed by accident: their controls are disabled and sync
// doesn't move them. Monitor ids compare case-insensitively, like Windows device ids.
class FeatureLocks
{
    readonly Dictionary<string, HashSet<MonitorFeature>> locked = new Dictionary<string, HashSet<MonitorFeature>>(StringComparer.OrdinalIgnoreCase);

    public bool IsLocked(string id, MonitorFeature feature)
    {
        HashSet<MonitorFeature> features;
        return locked.TryGetValue(id, out features) && features.Contains(feature);
    }

    public void SetLocked(string id, MonitorFeature feature, bool value)
    {
        HashSet<MonitorFeature> features;
        if (!locked.TryGetValue(id, out features))
        {
            if (!value) return;
            features = locked[id] = new HashSet<MonitorFeature>();
        }
        if (value) features.Add(feature);
        else features.Remove(feature);
        if (features.Count == 0) locked.Remove(id);
    }

    // Monitor id -> its locked features, for saving.
    public IEnumerable<KeyValuePair<string, MonitorFeature[]>> Entries
    {
        get { return locked.Select(entry => new KeyValuePair<string, MonitorFeature[]>(entry.Key, entry.Value.OrderBy(f => f).ToArray())); }
    }

    public FeatureLocks Clone()
    {
        var copy = new FeatureLocks();
        foreach (KeyValuePair<string, HashSet<MonitorFeature>> entry in locked)
            copy.locked[entry.Key] = new HashSet<MonitorFeature>(entry.Value);
        return copy;
    }
}
