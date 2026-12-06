using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

class AppSettings
{
    public string Language { get; set; }
    public ThemeChoice Theme { get; set; }
    public SyncProfile Sync { get; set; }
    public Luminance Luminance { get; set; }
    public FeatureLocks Locks { get; set; }
    // What the Overview page shows for each display.
    public HashSet<MonitorFeature> OverviewFeatures { get; set; }
    // Monitor id -> brightness to go back to, for monitors whose light is off.
    public Dictionary<string, int> LightsOff { get; set; }
    // Switches every display's light off or back on from anywhere; Keys.None for no shortcut.
    public Keys LightsShortcut { get; set; }
    // In the order they are shown; at most DisplayPreset.MaximumCount.
    public List<DisplayPreset> Presets { get; set; }
    // What a left click on the tray icon shows; a right click always shows the app menu.
    public LeftClickAction LeftClick { get; set; }
    public bool RunAsAdministrator { get; set; }

    public static readonly Keys DefaultLightsShortcut = Keys.Control | Keys.Alt | Keys.L;

    public static AppSettings CreateDefault()
    {
        return new AppSettings
        {
            Language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "th" ? "th" : "en",
            Sync = new SyncProfile(),
            Luminance = new Luminance(),
            Locks = new FeatureLocks(),
            OverviewFeatures = new HashSet<MonitorFeature> { MonitorFeature.Brightness },
            LightsOff = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            LightsShortcut = DefaultLightsShortcut,
            Presets = new List<DisplayPreset>()
        };
    }

    public AppSettings Clone()
    {
        var copy = (AppSettings)MemberwiseClone();
        copy.Sync = Sync.Clone();
        copy.Luminance = Luminance.Clone();
        copy.Locks = Locks.Clone();
        copy.OverviewFeatures = new HashSet<MonitorFeature>(OverviewFeatures);
        copy.LightsOff = new Dictionary<string, int>(LightsOff, StringComparer.OrdinalIgnoreCase);
        copy.Presets = Presets.Select(p => p.Clone()).ToList();
        return copy;
    }
}

// Plain "Key=Value" lines: unknown or invalid entries fall back to defaults so a hand-edited file can't break startup.
// Sync keys keep their ".Brightness" suffix from when every feature could sync; other features' sync lines are dropped.
static class SettingsStore
{
    const string SyncKey = "Sync.Brightness";
    const string SyncPointKey = "SyncPoint.Brightness";
    const string PeakNitsPrefix = "PeakNits.";
    const string LockPrefix = "Lock.";
    const string OverviewKey = "Overview";
    const string LightOffPrefix = "LightOff.";
    const string LightsShortcutKey = "LightsShortcut";
    const string PresetKey = "Preset";
    const int PresetFieldCount = 7;

    public static AppSettings Load()
    {
        return Load(AppInfo.SettingsFilePath);
    }

    public static AppSettings Load(string filePath)
    {
        AppSettings settings = AppSettings.CreateDefault();
        if (!File.Exists(filePath)) return settings;

        bool syncEnabled = false;
        foreach (string line in File.ReadAllLines(filePath))
        {
            int separatorIndex = line.IndexOf('=');
            if (separatorIndex <= 0) continue;
            string key = line.Substring(0, separatorIndex).Trim(), value = line.Substring(separatorIndex + 1).Trim();
            bool flag;
            if (key == SyncKey) syncEnabled = bool.TryParse(value, out flag) && flag;
            else Apply(settings, key, value);
        }
        // Applied last: switching sync on is only kept when its points were read too.
        settings.Sync.IsEnabled = syncEnabled && settings.Sync.Points.Count > 0;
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
            "Language=" + settings.Language,
            "Theme=" + settings.Theme,
            "RunAsAdministrator=" + settings.RunAsAdministrator,
            "LeftClick=" + settings.LeftClick
        };
        lines.Add(SyncKey + "=" + settings.Sync.IsEnabled);
        // One line per match point: <monitor id>:<level>|<monitor id>:<level>…  (ids contain no ':' or '|')
        foreach (Dictionary<string, int> point in settings.Sync.Points)
            lines.Add(SyncPointKey + "=" + string.Join("|", point.Select(level => level.Key + ":" + level.Value).ToArray()));
        foreach (KeyValuePair<string, int> peak in settings.Luminance.PeakOverrides)
            lines.Add(PeakNitsPrefix + peak.Key + "=" + peak.Value);
        foreach (KeyValuePair<string, MonitorFeature[]> locked in settings.Locks.Entries)
            lines.Add(LockPrefix + locked.Key + "=" + JoinFeatures(locked.Value));
        lines.Add(OverviewKey + "=" + JoinFeatures(settings.OverviewFeatures.OrderBy(f => f)));
        foreach (KeyValuePair<string, int> light in settings.LightsOff)
            lines.Add(LightOffPrefix + light.Key + "=" + light.Value);
        lines.Add(LightsShortcutKey + "=" + (int)settings.LightsShortcut);
        foreach (DisplayPreset preset in settings.Presets)
            lines.Add(PresetKey + "=" + FormatPreset(preset));
        File.WriteAllLines(filePath, lines.ToArray());
    }

    static void Apply(AppSettings settings, string key, string value)
    {
        if (key == SyncPointKey)
        {
            Dictionary<string, int> point = ParsePoint(value);
            if (point != null) settings.Sync.AddPoint(point);
            return;
        }
        if (key.StartsWith(LockPrefix) && key.Length > LockPrefix.Length)
        {
            foreach (MonitorFeature feature in ParseFeatures(value)) settings.Locks.SetLocked(key.Substring(LockPrefix.Length), feature, true);
            return;
        }
        if (key == OverviewKey)
        {
            // An empty or unreadable list keeps the default, so the Overview never ends up blank.
            List<MonitorFeature> features = ParseFeatures(value);
            if (features.Count > 0) settings.OverviewFeatures = new HashSet<MonitorFeature>(features);
            return;
        }
        int number;
        if (key.StartsWith(LightOffPrefix) && key.Length > LightOffPrefix.Length)
        {
            if (int.TryParse(value, out number) && number >= 0) settings.LightsOff[key.Substring(LightOffPrefix.Length)] = number;
            return;
        }
        if (key == PresetKey)
        {
            DisplayPreset preset = ParsePreset(value);
            if (preset != null && settings.Presets.Count < DisplayPreset.MaximumCount) settings.Presets.Add(preset);
            return;
        }
        if (key == LightsShortcutKey)
        {
            if (int.TryParse(value, out number) && (number == 0 || ShortcutBox.IsValid((Keys)number))) settings.LightsShortcut = (Keys)number;
            return;
        }
        if (key.StartsWith(PeakNitsPrefix) && key.Length > PeakNitsPrefix.Length)
        {
            if (int.TryParse(value, out number) && number > 0) settings.Luminance.SetPeakOverride(key.Substring(PeakNitsPrefix.Length), number);
            return;
        }
        switch (key)
        {
            case "Language": if (value == "en" || value == "th") settings.Language = value; break;
            case "Theme": ThemeChoice theme; if (Enum.IsDefined(typeof(ThemeChoice), value) && Enum.TryParse(value, out theme)) settings.Theme = theme; break;
            case "RunAsAdministrator": bool admin; if (bool.TryParse(value, out admin)) settings.RunAsAdministrator = admin; break;
            case "LeftClick": LeftClickAction leftClick; if (Enum.IsDefined(typeof(LeftClickAction), value) && Enum.TryParse(value, out leftClick)) settings.LeftClick = leftClick; break;
        }
    }

    // <layout>|<light>|<resolutions>|<shortcut>|<monitor id>|<monitor name>|<name>. The name comes last so it may hold
    // '|'; a monitor name can't, so its '|' are dropped. Resolutions are <width>x<height>[x<scale %>]@<monitor id>@<monitor
    // name>, joined by ';', whose monitor names lose their ';'; 0x0 leaves the resolution as is. The scale is written only
    // when set, so presets without one stay readable by 1.6.0.
    static string FormatPreset(DisplayPreset preset)
    {
        string resolutions = string.Join(";", preset.Resolutions.Select(r =>
            r.Width + "x" + r.Height + (r.ScalePercent > 0 ? "x" + r.ScalePercent : string.Empty) + "@" + r.MonitorId + "@" + (r.MonitorName ?? string.Empty).Replace("|", string.Empty).Replace(";", string.Empty)).ToArray());
        return string.Join("|", new[]
        {
            preset.Layout.ToString(), preset.Light.ToString(), resolutions, ((int)preset.Shortcut).ToString(),
            preset.OnlyMonitorId ?? string.Empty, (preset.OnlyMonitorName ?? string.Empty).Replace("|", string.Empty), preset.Name
        });
    }

    // Anything unreadable drops the whole preset; an "only" preset needs its display.
    static DisplayPreset ParsePreset(string value)
    {
        string[] fields = value.Split(new[] { '|' }, PresetFieldCount);
        if (fields.Length != PresetFieldCount) return null;
        PresetLayout layout;
        PresetLight light;
        int shortcut;
        string name = fields[6].Trim();
        if (!Enum.IsDefined(typeof(PresetLayout), fields[0]) || !Enum.TryParse(fields[0], out layout)) return null;
        if (!Enum.IsDefined(typeof(PresetLight), fields[1]) || !Enum.TryParse(fields[1], out light)) return null;
        if (!int.TryParse(fields[3], out shortcut) || (shortcut != 0 && !ShortcutBox.IsValid((Keys)shortcut))) return null;
        if (name.Length == 0 || name.Length > DisplayPreset.MaximumNameLength || (layout == PresetLayout.Only && fields[4].Length == 0)) return null;
        var preset = new DisplayPreset
        {
            Name = name,
            Layout = layout,
            Light = light,
            Shortcut = (Keys)shortcut,
            OnlyMonitorId = fields[4].Length == 0 ? null : fields[4],
            OnlyMonitorName = fields[5].Length == 0 ? null : fields[5]
        };
        return ParseResolutions(fields[2], preset) ? preset : null;
    }

    // Test builds wrote one <width>x<height> for the display of an "only" preset; it is read as that display's.
    static bool ParseResolutions(string field, DisplayPreset preset)
    {
        foreach (string entry in field.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = entry.Split(new[] { '@' }, 3);
            string[] size = parts[0].Split('x');
            int width, height, scale = 0;
            if (size.Length < 2 || size.Length > 3 || !int.TryParse(size[0], out width) || !int.TryParse(size[1], out height) || width < 0 || height < 0) return false;
            if (size.Length == 3 && (!int.TryParse(size[2], out scale) || !DisplayPreset.ScalePercents.Contains(scale))) return false;
            if (parts.Length == 1)
            {
                if (preset.Layout == PresetLayout.Only) preset.SetResolution(preset.OnlyMonitorId, preset.OnlyMonitorName, new Size(width, height));
                continue;
            }
            if (parts.Length != 3 || parts[1].Length == 0 || (width == 0) != (height == 0) || (width == 0 && scale == 0)) return false;
            string monitorName = parts[2].Length == 0 ? null : parts[2];
            preset.SetResolution(parts[1], monitorName, new Size(width, height));
            preset.SetScale(parts[1], monitorName, scale);
        }
        return true;
    }

    static string JoinFeatures(IEnumerable<MonitorFeature> features)
    {
        return string.Join(",", features.Select(f => f.ToString()).ToArray());
    }

    // Names that are not a feature are skipped; Enum.TryParse would also accept numbers, so those are skipped too.
    static List<MonitorFeature> ParseFeatures(string value)
    {
        var features = new List<MonitorFeature>();
        foreach (string name in value.Split(','))
        {
            MonitorFeature feature;
            string trimmed = name.Trim();
            if (Enum.IsDefined(typeof(MonitorFeature), trimmed) && Enum.TryParse(trimmed, out feature)) features.Add(feature);
        }
        return features;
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
