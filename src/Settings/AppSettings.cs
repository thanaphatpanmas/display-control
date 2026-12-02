using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

class AppSettings
{
    public string Language { get; set; }
    public SyncProfile Sync { get; set; }
    public Luminance Luminance { get; set; }

    public static AppSettings CreateDefault()
    {
        return new AppSettings
        {
            Language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "th" ? "th" : "en",
            Sync = new SyncProfile(),
            Luminance = new Luminance()
        };
    }

    public AppSettings Clone()
    {
        var copy = (AppSettings)MemberwiseClone();
        copy.Sync = Sync.Clone();
        copy.Luminance = Luminance.Clone();
        return copy;
    }
}

// Plain "Key=Value" lines: unknown or invalid entries fall back to defaults so a hand-edited file can't break startup.
static class SettingsStore
{
    const string SyncPrefix = "Sync.";
    const string SyncPointPrefix = "SyncPoint.";
    const string PeakNitsPrefix = "PeakNits.";

    public static AppSettings Load()
    {
        return Load(AppInfo.SettingsFilePath);
    }

    public static AppSettings Load(string filePath)
    {
        AppSettings settings = AppSettings.CreateDefault();
        if (!File.Exists(filePath)) return settings;

        var enabledFeatures = new List<MonitorFeature>();
        foreach (string line in File.ReadAllLines(filePath))
        {
            int separatorIndex = line.IndexOf('=');
            if (separatorIndex <= 0) continue;
            Apply(settings, line.Substring(0, separatorIndex).Trim(), line.Substring(separatorIndex + 1).Trim(), enabledFeatures);
        }
        // Applied last: switching sync on is only kept when its points were read too.
        foreach (MonitorFeature feature in enabledFeatures)
            settings.Sync.SetEnabled(feature, settings.Sync.GetPoints(feature).Count > 0);
        return settings;
    }

    public static void Save(AppSettings settings)
    {
        Save(settings, AppInfo.SettingsFilePath);
    }

    public static void Save(AppSettings settings, string filePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath));
        var lines = new List<string>
        {
            "Language=" + settings.Language
        };
        foreach (MonitorFeature feature in Enum.GetValues(typeof(MonitorFeature)))
        {
            lines.Add(SyncPrefix + feature + "=" + settings.Sync.IsEnabled(feature));
            // One line per match point: <monitor id>:<level>|<monitor id>:<level>…  (ids contain no ':' or '|')
            foreach (Dictionary<string, int> point in settings.Sync.GetPoints(feature))
                lines.Add(SyncPointPrefix + feature + "=" + string.Join("|", point.Select(level => level.Key + ":" + level.Value).ToArray()));
        }
        foreach (KeyValuePair<string, int> peak in settings.Luminance.PeakOverrides)
            lines.Add(PeakNitsPrefix + peak.Key + "=" + peak.Value);
        File.WriteAllLines(filePath, lines.ToArray());
    }

    static void Apply(AppSettings settings, string key, string value, List<MonitorFeature> enabledFeatures)
    {
        MonitorFeature feature;
        bool flag;
        if (key.StartsWith(SyncPrefix) && Enum.TryParse(key.Substring(SyncPrefix.Length), out feature))
        {
            if (bool.TryParse(value, out flag) && flag) enabledFeatures.Add(feature);
            return;
        }
        if (key.StartsWith(SyncPointPrefix) && Enum.TryParse(key.Substring(SyncPointPrefix.Length), out feature))
        {
            Dictionary<string, int> point = ParsePoint(value);
            if (point != null) settings.Sync.AddPoint(feature, point);
            return;
        }
        int number;
        if (key.StartsWith(PeakNitsPrefix) && key.Length > PeakNitsPrefix.Length)
        {
            if (int.TryParse(value, out number) && number > 0) settings.Luminance.SetPeakOverride(key.Substring(PeakNitsPrefix.Length), number);
            return;
        }
        switch (key)
        {
            case "Language": if (value == "en" || value == "th") settings.Language = value; break;
        }
    }

    // A point needs at least two monitors with valid levels; anything malformed drops the whole point.
    static Dictionary<string, int> ParsePoint(string value)
    {
        var point = new Dictionary<string, int>();
        foreach (string part in value.Split('|'))
        {
            int colon = part.LastIndexOf(':');
            int level;
            if (colon <= 0 || !int.TryParse(part.Substring(colon + 1), out level) || level < 0) return null;
            point[part.Substring(0, colon)] = level;
        }
        return point.Count >= 2 ? point : null;
    }
}
