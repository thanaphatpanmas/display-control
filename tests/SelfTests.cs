using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Runs without touching the mouse or keyboard and never changes a monitor setting: pure logic is asserted,
// monitors are only read, and UI is rendered to PNG files in tests\out for inspection.
static class SelfTests
{
    const int OffScreenCoordinate = -20000;
    const int ShowNoActivate = 4;
    const int HideWindow = 0;
    const int RefreshTimeoutMilliseconds = 15000;

    static readonly string OutputFolder = Path.Combine("tests", "out");
    static readonly List<string> Failures = new List<string>();
    static int checkCount;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr windowHandle, int command);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PrintWindow(IntPtr windowHandle, IntPtr deviceContext, int flags);

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmFlush();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr windowHandle, int message, IntPtr wParam, IntPtr lParam);

    const int PrintWindowRenderFullContent = 2;

    // The app window's host; the tests only render, so changes are just remembered.
    class TestHost : IMainWindowHost
    {
        public TestHost() { Settings = AppSettings.CreateDefault(); }
        public AppSettings Settings { get; private set; }
        public void ApplySettings(AppSettings settings) { Settings = settings; }
        public bool SetRunAsAdministrator(bool enabled) { Settings.RunAsAdministrator = enabled; return enabled; }
        public void CheckForUpdates() { }
    }

    [STAThread]
    static int Main()
    {
        NativeMethods.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        // As in Program.Main: labels draw with GDI, as TextRenderer measures; GDI+ draws Thai wider and clipped wrapped notes.
        Application.SetCompatibleTextRenderingDefault(false);
        Directory.CreateDirectory(OutputFolder);

        Run("Monitor ids", TestMonitorIds);
        Run("Latest-value queue", TestLatestValueQueue);
        Run("Sync mapping", TestSyncMapping);
        Run("EDID", TestEdid);
        Run("Brightness estimates", TestLuminance);
        Run("Settings file", TestSettingsStore);
        Run("Interrupted settings save", TestInterruptedSettingsSave);
        Run("Run as administrator", TestElevationSettings);
        Run("Localisation", TestLocalisation);
        Run("Update check", TestUpdateChecker);
        Run("Unit slider", TestUnitSlider);
        Run("Monitor service rules", TestMonitorServiceRules);
        Run("Monitor refresh notifications", TestMonitorRefreshNotifications);
        Run("Tray refresh coalescing", TestTrayRefreshCoalescing);
        Run("Connected monitors (read only)", TestConnectedMonitors);
        Run("Display scale", TestDisplayScale);
        Run("Tray left-click", TestTrayLeftClick);
        Run("Menu scale", TestMenuScale);
        Run("Rendered forms", TestRenderedForms);

        Console.WriteLine();
        Console.WriteLine("{0} checks, {1} failed", checkCount, Failures.Count);
        foreach (string failure in Failures) Console.WriteLine("  FAILED: " + failure);
        return Failures.Count == 0 ? 0 : 1;
    }

    static void Run(string name, Action test)
    {
        Console.WriteLine("== " + name);
        try
        {
            test();
        }
        catch (Exception error)
        {
            Check(false, name + " threw " + error.GetType().Name + ": " + error.Message);
        }
    }

    static void Check(bool condition, string description)
    {
        checkCount++;
        if (!condition) Failures.Add(description);
        Console.WriteLine("  {0} {1}", condition ? "ok  " : "FAIL", description);
    }

    // A tray menu lives as long as the app, so it is filled again when it opens at another display scale.
    static void TestMenuScale()
    {
        float original = DisplayScale.Factor;
        Action<ToolStripItemCollection> fill = items => ThemedMenu.AddItem(items, "Item", Glyphs.Settings, null);
        try
        {
            using (ContextMenuStrip menu = ThemedMenu.Create())
            {
                DisplayScale.UseDpi(96);
                ThemedMenu.FitToScale(menu, fill);
                ToolStripItem first = menu.Items[0];
                ThemedMenu.FitToScale(menu, fill);
                Check(menu.Items.Count == 1 && menu.Items[0] == first, "a menu opened again at the same scale keeps its items");

                DisplayScale.UseDpi(144);
                ThemedMenu.FitToScale(menu, fill);
                var item = (ToolStripMenuItem)menu.Items[0];
                Check(menu.Items.Count == 1 && item != first && first.IsDisposed, "a menu opened at another scale is filled again, without the old items");
                Check(item.Image.Width == 42 && item.Padding.Top == 9 && Math.Abs(menu.Font.Size - 21f) < 0.01f,
                    "a menu opened at 150% has its icon slot, item padding and font at 150%");
            }
        }
        finally
        {
            DisplayScale.UseDpi((uint)Math.Round(original * 96));
        }
    }

    static void TestMonitorIds()
    {
        string fromWin32 = MonitorIds.FromInterfaceName(@"\\?\DISPLAY#GSM77F0#7&31cd2f54&0&UID520#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}");
        string fromWmi = MonitorIds.FromWmiInstance(@"DISPLAY\GSM77F0\7&31cd2f54&0&UID520_0");
        Check(fromWin32 == @"DISPLAY\GSM77F0\7&31CD2F54&0&UID520", "Win32 interface name becomes a device id: " + fromWin32);
        Check(fromWin32 == fromWmi, "Win32 and WMI names of the same monitor match");
        Check(MonitorIds.FromWmiInstance(@"DISPLAY\ARZ3201\7&31cd2f54&0&UID516_0") != fromWin32, "different monitors do not match");
        Check(MonitorIds.FromInterfaceName("") == null && MonitorIds.FromWmiInstance(null) == null, "empty names give no id");
    }

    static void TestLatestValueQueue()
    {
        var queue = new LatestValueQueue<string>();
        for (int value = 0; value <= 40; value++) queue.Put("a", value);
        queue.Put("b", 7);
        queue.Put("a", 99);
        Check(queue.Count == 2, "41 drag values for one key collapse into one pending write");

        string key;
        int taken;
        Check(queue.TryTake(out key, out taken) && key == "a" && taken == 99, "the first key queued is served first, with its newest value");
        Check(queue.TryTake(out key, out taken) && key == "b" && taken == 7, "other keys keep their own value");
        Check(!queue.TryTake(out key, out taken) && queue.Count == 0, "an empty queue yields nothing");
        queue.Put("a", 1);
        Check(queue.TryTake(out key, out taken) && taken == 1, "a key can be queued again after it was taken");
    }

    static Dictionary<string, int> Point(int first, int second)
    {
        return new Dictionary<string, int> { { "SAMPLE\\1", first }, { "SAMPLE\\2", second } };
    }

    static void TestSyncMapping()
    {
        var one = new[] { Point(20, 56) };
        Check(SyncProfile.Map(one, "SAMPLE\\1", "SAMPLE\\2", 25, 100) == 61, "one point keeps the offset (20↔56: 25 → 61)");
        Check(SyncProfile.Map(one, "SAMPLE\\2", "SAMPLE\\1", 50, 100) == 14, "the mapping works in both directions (56↔20: 50 → 14)");
        Check(SyncProfile.Map(one, "SAMPLE\\1", "SAMPLE\\2", 90, 100) == 100 && SyncProfile.Map(one, "SAMPLE\\2", "SAMPLE\\1", 5, 100) == 0, "results are clamped to the target's range");

        var three = new[] { Point(0, 20), Point(20, 56), Point(100, 100) };
        Check(SyncProfile.Map(three, "SAMPLE\\1", "SAMPLE\\2", 20, 100) == 56, "a saved point maps exactly");
        Check(SyncProfile.Map(three, "SAMPLE\\1", "SAMPLE\\2", 10, 100) == 38, "between points: 0↔20 and 20↔56 give 10 → 38");
        Check(SyncProfile.Map(three, "SAMPLE\\1", "SAMPLE\\2", 60, 100) == 78, "between points: 20↔56 and 100↔100 give 60 → 78");
        Check(SyncProfile.Map(three, "SAMPLE\\2", "SAMPLE\\1", 38, 100) == 10, "reverse direction inverts the curve (38 → 10)");
        Check(SyncProfile.Map(new[] { Point(20, 40), Point(40, 60) }, "SAMPLE\\1", "SAMPLE\\2", 50, 100) == 70, "past the last point the last segment's slope continues");
        Check(SyncProfile.Map(new[] { Point(20, 40), Point(20, 44) }, "SAMPLE\\1", "SAMPLE\\2", 20, 100) == 44, "a later point at the same level replaces the earlier one");
        Check(SyncProfile.Map(three, "SAMPLE\\1", "SAMPLE\\9", 20, 100) == -1, "a monitor missing from every point is not mapped");

        var profile = new SyncProfile();
        var monitors = SampleMonitors();
        profile.AddPoint(Point(20, 56));
        Check(profile.TargetsFor("SAMPLE\\1", 30, monitors).Count == 0, "nothing follows while sync is off");
        profile.IsEnabled = true;
        List<KeyValuePair<string, int>> targets = profile.TargetsFor("SAMPLE\\1", 30, monitors);
        Check(targets.Count == 1 && targets[0].Key == "SAMPLE\\2" && targets[0].Value == 66, "the matched monitor follows; the source and uncontrollable monitors don't");
        SyncProfile copy = profile.Clone();
        profile.RemovePoint(0);
        Check(!profile.IsEnabled, "removing the last point switches sync off");
        Check(copy.IsActive && copy.Points.Count == 1, "Clone is independent");

        var locks = new FeatureLocks();
        locks.SetLocked("sample\\1", MonitorFeature.Brightness, true);
        Check(locks.IsLocked("SAMPLE\\1", MonitorFeature.Brightness) && !locks.IsLocked("SAMPLE\\1", MonitorFeature.Contrast), "a lock is per monitor and setting (ids compare case-insensitively)");
        FeatureLocks lockCopy = locks.Clone();
        locks.SetLocked("SAMPLE\\1", MonitorFeature.Brightness, false);
        Check(!locks.IsLocked("SAMPLE\\1", MonitorFeature.Brightness) && !locks.Entries.Any() && lockCopy.IsLocked("SAMPLE\\1", MonitorFeature.Brightness), "unlocking removes it; Clone is independent");
    }

    // A 256-byte EDID like an LG monitor's: base block with a name descriptor, then a CTA-861 block whose only data
    // block is HDR static metadata with the given luminance code values (0 = absent).
    static byte[] SampleEdid(byte maxCode, byte minCode)
    {
        var edid = new byte[256];
        new byte[] { 0, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0 }.CopyTo(edid, 0);
        edid[8] = 0x1E; edid[9] = 0x6D;          // "GSM"
        edid[10] = 0xF0; edid[11] = 0x77;        // product 77F0
        edid[17] = 33;                           // 2023
        edid[57] = 0xFC;                         // monitor name descriptor at 54
        System.Text.Encoding.ASCII.GetBytes("LG ULTRAFINE\n").CopyTo(edid, 59);
        edid[126] = 1;
        edid[128] = 0x02; edid[129] = 0x03; edid[130] = 4 + 7;
        new byte[] { (7 << 5) | 6, 0x06, 0x05, 0x01, maxCode, maxCode, minCode }.CopyTo(edid, 132);
        return edid;
    }

    static void TestEdid()
    {
        EdidInfo info = EdidInfo.Parse(SampleEdid(74, 56));
        Check(info != null && info.ManufacturerId == "GSM" && info.ProductCode == 0x77F0 && info.Year == 2023, "decodes maker, product and year");
        Check(info.ModelName == "LG ULTRAFINE", "reads the model name descriptor");
        Check(Math.Abs(info.MaxLuminance.Value - 248.37) < 0.01, "HDR peak: code 74 → 50·2^(74/32) ≈ 248.4 nits (" + info.MaxLuminance + ")");
        Check(Math.Abs(info.MinLuminance.Value - 0.1199) < 0.001, "HDR black: code 56 → max·(56/255)²/100 ≈ 0.12 nits (" + info.MinLuminance + ")");
        Check(EdidInfo.Parse(SampleEdid(0, 0)).MaxLuminance == null, "a zero code value means the monitor didn't say");
        byte[] baseOnly = SampleEdid(74, 56).Take(128).ToArray();
        Check(EdidInfo.Parse(baseOnly).MaxLuminance == null && EdidInfo.Parse(baseOnly).ModelName == "LG ULTRAFINE", "without an extension block there is no luminance, but the rest is read");
        Check(EdidInfo.Parse(new byte[10]) == null && EdidInfo.Parse(new byte[128]) == null && EdidInfo.Parse(null) == null, "rejects data that is not an EDID");
        Check(EdidInfo.ReadFor(@"DISPLAY\NOPE\0") == null, "an unknown monitor id has no EDID");
    }

    static void TestLuminance()
    {
        Check(Math.Abs(Luminance.Estimate(20, 100, 0.099, 591) - 118.3) < 0.1, "estimate: 20 of 100 between 0.1 and 591 nits ≈ 118");
        Check(Luminance.LevelFor(118.3, 100, 0.099, 591) == 20, "the level for an estimate inverts it");
        Check(Luminance.LevelFor(5000, 100, 0, 591) == 100 && Luminance.LevelFor(-1, 100, 0, 591) == 0, "levels stay within range");

        List<MonitorInfo> monitors = SampleMonitors();
        var luminance = new Luminance();
        Check(luminance.EstimateNits(monitors[0], 20) == null, "no estimate without a known peak");
        monitors[0].Edid = EdidInfo.Parse(SampleEdid(74, 56));
        Check(Math.Abs(luminance.EstimateNits(monitors[0], 100).Value - 248.37) < 0.01, "the EDID peak is used by default");
        luminance.SetPeakOverride("sample\\1", 350);
        Check(Math.Abs(luminance.EstimateNits(monitors[0], 100).Value - 350) < 1e-9, "a peak entered by the user wins (ids compare case-insensitively)");
        luminance.SetPeakOverride("SAMPLE\\1", 0);
        Check(luminance.GetPeakOverride("SAMPLE\\1") == null, "0 goes back to the reported value");
        Check(luminance.EstimateNits(monitors[2], 50) == null, "no estimate for a monitor without brightness control");

        Check(luminance.EstimatedMatchPoints(monitors.Take(2).ToList()) == null, "estimated sync needs a peak for every monitor");
        luminance.SetPeakOverride("SAMPLE\\2", 600);
        List<Dictionary<string, int>> points = luminance.EstimatedMatchPoints(monitors.Take(2).ToList());
        Check(points != null && points.Count == 2 && points[0]["SAMPLE\\1"] == 0 && points[0]["SAMPLE\\2"] == 0, "first estimated point: both at 0");
        Check(points[1]["SAMPLE\\1"] == 100 && points[1]["SAMPLE\\2"] == 41, "second: the dimmer monitor at 100 (≈248 nits), the brighter at the level giving the same (41)");
        Luminance copy = luminance.Clone();
        luminance.SetPeakOverride("SAMPLE\\2", null);
        Check(copy.GetPeakOverride("SAMPLE\\2") == 600, "Clone is independent");
    }

    static void TestTrayLeftClick()
    {
        Check(TrayApplicationContext.ShowTrayMenu != null, "NotifyIcon has the handler that opens its menu on a left-click");
    }

    static void TestElevationSettings()
    {
        string path = Path.Combine(Path.GetTempPath(), "display-control-admin-" + Guid.NewGuid() + ".ini");
        try
        {
            var settings = AppSettings.CreateDefault();
            Check(!settings.RunAsAdministrator, "app elevation defaults off");
            settings.RunAsAdministrator = true;
            SettingsStore.Save(settings, path);
            Check(SettingsStore.Load(path).RunAsAdministrator, "app elevation survives a settings round trip");
            var args = new[] { AppInfo.BackgroundArgument };
            Check(Elevation.ShouldRestartElevated(true, false, args) &&
                !Elevation.ShouldRestartElevated(true, true, args) &&
                !Elevation.ShouldRestartElevated(true, false, new[] { Elevation.RestartArgument }) &&
                Elevation.RestartArguments(args) == AppInfo.BackgroundArgument + " " + Elevation.RestartArgument,
                "elevation preserves background mode and a restarted copy never loops");
            using (var page = new SettingsPage(settings, delegate { }, value => false, delegate { }))
            {
                var toggle = (ToggleSwitch)typeof(SettingsPage).GetField("adminSwitch", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(page);
                Check(toggle.Checked, "the Settings switch shows the saved choice");
                toggle.Checked = false;
                toggle.Checked = true;
                Check(!toggle.Checked, "declining elevation restores the Settings switch");
            }
        }
        finally { File.Delete(path); }
    }

    static void TestInterruptedSettingsSave()
    {
        string folder = Path.Combine(Path.GetTempPath(), AppInfo.Name + "-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "settings.ini");
        try
        {
            AppSettings settings = AppSettings.CreateDefault();
            settings.Language = "en";
            SettingsStore.Save(settings, path);
            settings.Language = "th";
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                bool failed = false;
                try { SettingsStore.Save(settings, path); }
                catch (IOException) { failed = true; }
                Check(failed, "replacing a locked settings file reports failure");
            }

            Check(SettingsStore.Load(path).Language == "en", "a failed save preserves the earlier settings");
            Check(Directory.GetFiles(folder, "*.tmp").Length == 0, "a failed save removes its staging file");
            bool interrupted = false;
            try { AtomicSettingsFile.Write(path, InterruptedSettingsLines()); }
            catch (IOException) { interrupted = true; }
            Check(interrupted && SettingsStore.Load(path).Language == "en", "an interrupted write never publishes its partial contents");
            Check(Directory.GetFiles(folder, "*.tmp").Length == 0, "an interrupted write removes its staging file");

            SettingsStore.Save(settings, path);
            Check(SettingsStore.Load(path).Language == "th", "the settings can be saved again after the lock is released");
        }
        finally
        {
            File.Delete(path);
            Directory.Delete(folder);
        }
    }

    static IEnumerable<string> InterruptedSettingsLines()
    {
        yield return "Language=th";
        throw new IOException("Simulated write interruption");
    }

    static void TestSettingsStore()
    {
        string path = Path.Combine(Path.GetTempPath(), "display-control-test-" + Guid.NewGuid() + ".ini");
        try
        {
            AppSettings settings = AppSettings.CreateDefault();
            settings.Language = "th";
            SettingsStore.Save(settings, path);
            Check(SettingsStore.Load(path).Language == "th", "round-trips the language");
            Check(AppSettings.CreateDefault().Theme == ThemeChoice.System, "the theme follows Windows by default");
            settings.Theme = ThemeChoice.Dark;
            SettingsStore.Save(settings, path);
            Check(SettingsStore.Load(path).Theme == ThemeChoice.Dark, "round-trips the theme");
            Check(AppSettings.CreateDefault().LeftClick == LeftClickAction.Dialog, "a left click opens the centred window by default");
            settings.LeftClick = LeftClickAction.Menu;
            SettingsStore.Save(settings, path);
            Check(SettingsStore.Load(path).LeftClick == LeftClickAction.Menu, "round-trips the left-click choice");
            File.WriteAllLines(path, new[] { "LeftClick=1" });
            Check(SettingsStore.Load(path).LeftClick == LeftClickAction.Dialog, "ignores a left-click choice that isn't one");
            settings.LeftClick = LeftClickAction.Dialog;
            File.WriteAllLines(path, new[] { "Theme=Purple" });
            Check(SettingsStore.Load(path).Theme == ThemeChoice.System, "ignores an unknown theme");
            File.WriteAllLines(path, new[] { "Theme=2" });
            Check(SettingsStore.Load(path).Theme == ThemeChoice.System, "ignores a theme written as a number");

            File.WriteAllLines(path, new[] { "Language=fr", "garbage line", "=x", "Unknown=1" });
            Check(SettingsStore.Load(path).Language == AppSettings.CreateDefault().Language, "ignores an unsupported language and junk lines");
            Check(SettingsStore.Load(path + ".missing").Language == AppSettings.CreateDefault().Language, "a missing file yields defaults");

            string realId = @"DISPLAY\GSM77F0\7&31CD2F54&0&UID520";
            Check(SettingsStore.Load(path).OverviewFeatures.SetEquals(new[] { MonitorFeature.Brightness }) && SettingsStore.Load(path).LightsShortcut == AppSettings.DefaultLightsShortcut, "the Overview shows brightness and the lights shortcut is set by default");

            settings.Sync.AddPoint(new Dictionary<string, int> { { realId, 56 }, { @"\\.\DISPLAY1#0", 20 } });
            settings.Sync.AddPoint(new Dictionary<string, int> { { realId, 100 }, { @"\\.\DISPLAY1#0", 100 } });
            settings.Sync.IsEnabled = true;
            settings.Luminance.SetPeakOverride(realId, 350);
            settings.Locks.SetLocked(realId, MonitorFeature.Brightness, true);
            settings.Locks.SetLocked(realId, MonitorFeature.BlueGain, true);
            settings.OverviewFeatures = new HashSet<MonitorFeature> { MonitorFeature.Contrast, MonitorFeature.RedGain };
            settings.LightsOff[realId] = 42;
            settings.LightsShortcut = Keys.Control | Keys.Shift | Keys.F9;
            SettingsStore.Save(settings, path);
            AppSettings loaded = SettingsStore.Load(path);
            Check(loaded.Luminance.GetPeakOverride(realId) == 350, "round-trips a peak brightness entered for a monitor");
            Check(loaded.Sync.IsActive, "round-trips whether sync is on");
            Check(loaded.Sync.Points.Count == 2 && loaded.Sync.Points[0][realId] == 56 && loaded.Sync.Points[0][@"\\.\DISPLAY1#0"] == 20, "round-trips match points with real monitor ids");
            Check(loaded.Locks.IsLocked(realId, MonitorFeature.Brightness) && loaded.Locks.IsLocked(realId, MonitorFeature.BlueGain) && !loaded.Locks.IsLocked(realId, MonitorFeature.Contrast), "round-trips locks per monitor and setting");
            Check(loaded.OverviewFeatures.SetEquals(new[] { MonitorFeature.Contrast, MonitorFeature.RedGain }), "round-trips what the Overview shows");
            Check(loaded.LightsOff[realId] == 42 && loaded.LightsShortcut == (Keys.Control | Keys.Shift | Keys.F9), "round-trips the brightness to restore and the lights shortcut");

            Check(loaded.Presets.Count == 0, "there are no presets by default");
            settings.Presets.Add(new DisplayPreset { Name = "Remote | Mac", Layout = PresetLayout.Only, OnlyMonitorId = realId, OnlyMonitorName = "LG|ULTRAFINE", Light = PresetLight.Off, Shortcut = Keys.Control | Keys.Alt | Keys.R,
                Resolutions = { new PresetResolution { MonitorId = realId, MonitorName = "LG|ULTRAFINE", Width = 1920, Height = 1080 } } });
            settings.Presets.Add(new DisplayPreset { Name = "ที่บ้าน", Layout = PresetLayout.Extend, Light = PresetLight.On });
            settings.Presets.Add(new DisplayPreset { Name = "Desk", Layout = PresetLayout.Extend, Resolutions =
                { new PresetResolution { MonitorId = realId, MonitorName = "LG;27", Width = 2560, Height = 1440 }, new PresetResolution { MonitorId = "OTHER\\1", MonitorName = "TV @ home", Width = 1280, Height = 720 } } });
            settings.Presets.Add(new DisplayPreset { Name = "Big", Layout = PresetLayout.Extend, Resolutions =
                { new PresetResolution { MonitorId = realId, MonitorName = "LG", Width = 3840, Height = 2160, ScalePercent = 150 }, new PresetResolution { MonitorId = "OTHER\\1", MonitorName = "TV", ScalePercent = 300 } } });
            SettingsStore.Save(settings, path);
            string savedText = File.ReadAllText(path);
            List<DisplayPreset> presets = SettingsStore.Load(path).Presets;
            Check(presets.Count == 4 && presets[0].Name == "Remote | Mac" && presets[0].Layout == PresetLayout.Only && presets[0].OnlyMonitorId == realId && presets[0].OnlyMonitorName == "LGULTRAFINE"
                && presets[0].Resolutions.Count == 1 && presets[0].Resolutions[0].Width == 1920 && presets[0].Resolutions[0].Height == 1080 && presets[0].ChangesResolution && presets[0].Light == PresetLight.Off && presets[0].Shortcut == (Keys.Control | Keys.Alt | Keys.R),
                "round-trips a preset in order, with a '|' in its name (dropped from the display's name)");
            Check(presets[1].Name == "ที่บ้าน" && presets[1].Layout == PresetLayout.Extend && presets[1].Light == PresetLight.On && presets[1].Shortcut == Keys.None && presets[1].OnlyMonitorId == null && !presets[1].ChangesResolution,
                "round-trips a Thai name and a preset without a display, resolution or shortcut");
            Check(presets[2].Resolutions.Count == 2 && presets[2].ResolutionOf(realId).Width == 2560 && presets[2].ResolutionOf(realId).MonitorName == "LG27"
                && presets[2].ResolutionOf("OTHER\\1").Height == 720 && presets[2].ResolutionOf("OTHER\\1").MonitorName == "TV @ home" && presets[2].ResolutionsToApply().Count == 2,
                "round-trips a resolution per display (a ';' is dropped from the display's name)");
            Check(presets[3].ResolutionOf(realId).Width == 3840 && presets[3].ResolutionOf(realId).ScalePercent == 150 && !presets[3].ResolutionOf("OTHER\\1").HasSize
                && presets[3].ResolutionOf("OTHER\\1").ScalePercent == 300 && presets[2].ResolutionOf(realId).ScalePercent == 0, "round-trips a scale per display, with or without a resolution");
            Check(savedText.Contains("2560x1440@") && savedText.Contains("3840x2160x150@") && savedText.Contains("0x0x300@"), "writes the scale only when there is one, so presets without one stay as 1.6.0 reads them");
            File.WriteAllLines(path, new[] { "Preset=Only|Off|1366x768|0|TV\\1|TV|Old", "Preset=Only|Off|0x0|0|TV\\1|TV|Old" });
            presets = SettingsStore.Load(path).Presets;
            Check(presets.Count == 2 && presets[0].ResolutionOf("TV\\1").Width == 1366 && presets[0].ResolutionOf("TV\\1").MonitorName == "TV" && !presets[1].ChangesResolution,
                "reads the single resolution of test builds as the resolution of the \"only\" display");
            var mixed = new DisplayPreset { Layout = PresetLayout.Only, OnlyMonitorId = "A", Resolutions = { new PresetResolution { MonitorId = "a", Width = 800, Height = 600 }, new PresetResolution { MonitorId = "B", Width = 640, Height = 480 } } };
            Check(mixed.ResolutionsToApply().Single().Width == 800, "an \"only\" preset sets the resolution of the display left on and no other");
            mixed.Layout = PresetLayout.Duplicate;
            Check(!mixed.ChangesResolution, "Duplicate sets no resolution");
            mixed.Layout = PresetLayout.Keep;
            Check(mixed.ResolutionsToApply().Count == 2, "Leave as is and Extend set every display's");
            DisplayPreset mixedCopy = mixed.Clone();
            mixedCopy.SetResolution("B", "B", Size.Empty);
            mixedCopy.Resolutions[0].Width = 1;
            Check(mixed.Resolutions.Count == 2 && mixed.Resolutions[0].Width == 800 && mixedCopy.Resolutions.Count == 1, "a copy has its own resolutions");
            var scaled = new DisplayPreset();
            scaled.SetScale("A", "A", 300);
            Check(scaled.ResolutionOf("a").ScalePercent == 300 && !scaled.ResolutionOf("a").HasSize && scaled.ChangesResolution, "a scale alone is something to set");
            scaled.SetResolution("A", "A", new Size(3840, 2160));
            scaled.SetScale("A", "A", 250);
            Check(scaled.Resolutions.Count == 1 && scaled.ResolutionOf("A").Width == 3840 && scaled.ResolutionOf("A").ScalePercent == 250, "setting the resolution keeps the scale, and the other way round");
            scaled.SetResolution("A", "A", Size.Empty);
            Check(scaled.ResolutionOf("A").ScalePercent == 250, "leaving the resolution as is keeps the scale");
            scaled.SetScale("A", "A", 0);
            Check(scaled.Resolutions.Count == 0 && !scaled.ChangesResolution, "a display left entirely as it is has no entry");

            // Which preset is in use, from the displays that are on.
            var big = new MonitorInfo { Id = "A", Bounds = new Rectangle(0, 0, 3840, 2160), Brightness = new FeatureRange(50, 100) };
            var small = new MonitorInfo { Id = "B", Bounds = new Rectangle(3840, 0, 1920, 1080) };
            var mirror = new MonitorInfo { Id = "B", Bounds = big.Bounds };
            Func<string, bool> allOn = id => true, allOff = id => false;
            var extend = new DisplayPreset { Layout = PresetLayout.Extend, Light = PresetLight.On };
            var only = new DisplayPreset { Layout = PresetLayout.Only, OnlyMonitorId = "a", Light = PresetLight.Off, Resolutions = { new PresetResolution { MonitorId = "A", Width = 1920, Height = 1080 } } };
            Check(extend.IsInUse(new[] { big, small }, allOn) && !extend.IsInUse(new[] { big, mirror }, allOn) && !extend.IsInUse(new[] { big }, allOn) && !extend.IsInUse(new[] { big, small }, allOff),
                "Extend is in use with two displays side by side and its light");
            Check(new DisplayPreset { Layout = PresetLayout.Duplicate }.IsInUse(new[] { big, mirror }, allOn) && !new DisplayPreset { Layout = PresetLayout.Duplicate }.IsInUse(new[] { big, small }, allOn),
                "Duplicate is in use when the displays share their bounds");
            var oneAtHd = new MonitorInfo { Id = "A", Bounds = new Rectangle(0, 0, 1920, 1080), Brightness = big.Brightness };
            var oneOnItsSide = new MonitorInfo { Id = "A", Bounds = new Rectangle(0, 0, 1080, 1920), RotationDegrees = 90, Brightness = big.Brightness };
            Check(only.IsInUse(new[] { oneAtHd }, allOff) && only.IsInUse(new[] { oneOnItsSide }, allOff) && !only.IsInUse(new[] { big }, allOff) && !only.IsInUse(new[] { oneAtHd }, allOn)
                && !only.IsInUse(new[] { oneAtHd, small }, allOff), "\"only\" needs that display alone, at its resolution (either way round) and with its light");
            var atScale = new DisplayPreset { Layout = PresetLayout.Only, OnlyMonitorId = "A", Resolutions = { new PresetResolution { MonitorId = "A", ScalePercent = 300 } } };
            Check(atScale.IsInUse(new[] { new MonitorInfo { Id = "A", Bounds = big.Bounds, ScalePercent = 300 } }, allOn) && !atScale.IsInUse(new[] { new MonitorInfo { Id = "A", Bounds = big.Bounds, ScalePercent = 150 } }, allOn),
                "a preset with a scale is in use only at that scale, at any resolution when it leaves the resolution");
            Check(!new DisplayPreset().IsInUse(new[] { big }, allOn) && new DisplayPreset { Light = PresetLight.On }.IsInUse(new[] { big, small }, allOn),
                "a preset that changes nothing is never in use; a lights-only one is when the lights match");
            File.WriteAllLines(path, Enumerable.Range(1, DisplayPreset.MaximumCount + 2).Select(n => "Preset=Keep|Off|0x0|0|||P" + n).ToArray());
            Check(SettingsStore.Load(path).Presets.Count == DisplayPreset.MaximumCount, "reads at most " + DisplayPreset.MaximumCount + " presets");

            File.WriteAllLines(path, new[] { "PeakNits.X=abc", "PeakNits.Y=-5", "PeakNits.=300", "Sync.Brightness=True", "SyncPoint.Brightness=A:1", "SyncPoint.Brightness=A:1|B:x", "SyncPoint.Contrast=A:-3|B:4",
                "Lock.A=Gamma,7", "Lock.=Brightness", "Overview=,Gamma", "LightOff.A=-1", "LightsShortcut=65",
                "Preset=Only|Off|0x0|0||X|No display", "Preset=Sideways|Off|0x0|0|||A", "Preset=1|Off|0x0|0|||A", "Preset=Keep|Dim|0x0|0|||A", "Preset=Keep|Off|wide|0|||A",
                "Preset=Keep|Off|-1x5|0|||A", "Preset=Extend|Off|800x600@@X|0|||A", "Preset=Extend|Off|0x0@X@X|0|||A", "Preset=Extend|Off|800x600@X@X;axb@Y@Y|0|||A",
                "Preset=Extend|Off|0x0x123@X@X|0|||A", "Preset=Extend|Off|800x0x300@X@X|0|||A", "Preset=Extend|Off|800x600x@X@X|0|||A", "Preset=Extend|Off|800x600x150x2@X@X|0|||A", "Preset=Keep|Off|0x0|65|||A", "Preset=Keep|Off|0x0|0|||  ", "Preset=Keep|Off|0x0|0|||" + new string('a', DisplayPreset.MaximumNameLength + 1), "Preset=Keep|Off" });
            AppSettings broken = SettingsStore.Load(path);
            Check(broken.Sync.Points.Count == 0, "drops points with one monitor or bad or negative levels");
            Check(!broken.Sync.IsEnabled, "sync stays off when none of its points could be read");
            Check(!broken.Luminance.PeakOverrides.Any(), "ignores peak values that are not positive numbers or have no monitor");
            Check(!broken.Locks.Entries.Any() && broken.OverviewFeatures.SetEquals(new[] { MonitorFeature.Brightness }), "ignores unknown features in locks and the Overview, which never ends up empty");
            Check(broken.LightsOff.Count == 0 && broken.LightsShortcut == AppSettings.DefaultLightsShortcut, "ignores a negative level to restore and a shortcut without Ctrl or Alt");
            Check(broken.Presets.Count == 0, "drops presets with an unknown arrangement or light, a bad size, scale or shortcut, no or too long a name, missing fields, or \"only\" without a display");

            File.WriteAllLines(path, new[] { "Sync.Contrast=True", "SyncPoint.Contrast=A:3|B:4", "SyncPoint.RedGain=A:3|B:4", "SyncPoint.Brightness=A:5|B:6", "LightsShortcut=0" });
            AppSettings older = SettingsStore.Load(path);
            Check(older.Sync.Points.Count == 1 && older.Sync.Points[0]["A"] == 5 && !older.Sync.IsEnabled, "contrast and colour sync from older versions are dropped; brightness points are kept");
            Check(older.LightsShortcut == Keys.None, "the shortcut can be turned off");

            AppSettings copy = settings.Clone();
            copy.Language = "en";
            copy.Sync.IsEnabled = false;
            copy.Locks.SetLocked(realId, MonitorFeature.Brightness, false);
            copy.OverviewFeatures.Clear();
            copy.LightsOff.Clear();
            copy.Presets[0].Name = "changed";
            copy.Presets.RemoveAt(1);
            Check(settings.Language == "th" && settings.Sync.IsEnabled && settings.Locks.IsLocked(realId, MonitorFeature.Brightness) && settings.OverviewFeatures.Count == 2 && settings.LightsOff.Count == 1
                && settings.Presets.Count == 4 && settings.Presets[0].Name == "Remote | Mac", "Clone is independent, including sync, locks, the Overview, lights and presets");
            Check(StartupRegistration.CommandLine.EndsWith(" " + AppInfo.BackgroundArgument), "the Run value starts the app in the background");
        }
        finally
        {
            File.Delete(path);
        }
    }

    static void TestLocalisation()
    {
        var usedKeys = new HashSet<string>();
        // Loc.T("key") directly, or a key handed to a helper that calls Loc.T, e.g. AddCard(Glyphs.Globe, "settings.language", ...).
        // The literal must be the whole argument; "prefix." + value is covered by the enum loops below.
        const string pattern = "(?:Loc\\.T|Add(?:Row|Card|Detail|Command))\\((?:[^\"()]*, )?\"([a-z]+\\.[A-Za-z.]*[A-Za-z])\"\\s*[,)]";
        foreach (string file in Directory.GetFiles("src", "*.cs", SearchOption.AllDirectories))
            foreach (Match match in Regex.Matches(File.ReadAllText(file), pattern))
                usedKeys.Add(match.Groups[1].Value);
        foreach (MonitorFeature feature in Enum.GetValues(typeof(MonitorFeature))) usedKeys.Add("feature." + feature);
        foreach (MonitorBackend backend in Enum.GetValues(typeof(MonitorBackend))) usedKeys.Add("backend." + backend);
        foreach (TestPattern testPattern in Enum.GetValues(typeof(TestPattern)))
        {
            usedKeys.Add("pattern." + testPattern);
            usedKeys.Add("pattern.help." + testPattern);
        }
        // Keys chosen with ?: are not found by the pattern above.
        foreach (string key in new[] { "control.decrease", "control.increase", "monitors.none", "monitors.loading", "crash.fatal", "crash.recovered", "common.on", "common.off",
            "lock.lockOne", "lock.unlockOne", "monitor.unsupported", "overview.nothingToShow",
            "preset.newTitle", "preset.editTitle", "preset.showDetails", "preset.hideDetails", "preset.lightOff", "preset.lightOn" })
            usedKeys.Add(key);

        var known = new HashSet<string>(Loc.Keys);
        string[] missing = usedKeys.Where(key => !known.Contains(key)).ToArray();
        Check(missing.Length == 0, "every key used in code has a translation" + (missing.Length == 0 ? "" : ": " + string.Join(", ", missing)));
        string[] unused = known.Where(key => !usedKeys.Contains(key)).ToArray();
        Check(unused.Length == 0, "every translation is used" + (unused.Length == 0 ? "" : ": " + string.Join(", ", unused)));
        Check(usedKeys.Count > 30, "found " + usedKeys.Count + " keys in use");

        Loc.Language = "th";
        Check(Loc.T("common.on") == "เปิด", "Thai text comes through the compiler intact");
        Loc.Language = "en";
        Check(Loc.T("common.on") == "On" && Loc.T("no.such.key") == "no.such.key", "English text, unknown keys echo back");
    }

    static void TestUpdateChecker()
    {
        Check(UpdateChecker.ParseTag("v1.2") == new Version(1, 2, 0) && UpdateChecker.ParseTag("1.2.3-beta") == new Version(1, 2, 3), "parses v-prefixed and pre-release tags");
        Check(UpdateChecker.ParseTag("latest") == null && UpdateChecker.ParseTag(null) == null, "rejects tags that are not versions");
        Check(UpdateChecker.ParseTag(AppInfo.Version) != null, "AppInfo.Version is a valid version");

        string page = AppInfo.RepositoryUrl + "/releases/tag/v99.0.0";
        UpdateChecker.Release newer = UpdateChecker.ParseRelease("{\"tag_name\":\"v99.0.0\",\"html_url\":\"" + page + "\",\"assets\":[]}");
        Check(newer != null && newer.PageUrl == page && UpdateChecker.IsNewerThanCurrent(newer), "a higher release is offered");
        UpdateChecker.Release same = UpdateChecker.ParseRelease("{\"tag_name\":\"v" + AppInfo.Version + "\",\"html_url\":\"" + page + "\"}");
        Check(!UpdateChecker.IsNewerThanCurrent(same) && !UpdateChecker.IsNewerThanCurrent(null), "the same version or no release is not offered");
        Check(UpdateChecker.ParseRelease("{\"tag_name\":\"v99.0.0\",\"html_url\":\"https://example.com/x\"}") == null, "ignores a page outside this repository");

        string download = UpdateChecker.DownloadUrlPrefix + "v99.0.0/";
        string assets = "[{\"name\":\"DisplayControl-Setup-99.0.0.exe\",\"browser_download_url\":\"" + download + "DisplayControl-Setup-99.0.0.exe\"},"
            + "{\"name\":\"SHA256SUMS.txt\",\"browser_download_url\":\"" + download + "SHA256SUMS.txt\"}]";
        UpdateChecker.Release installable = UpdateChecker.ParseRelease("{\"tag_name\":\"v99.0.0\",\"html_url\":\"" + page + "\",\"assets\":" + assets + "}");
        Check(installable.InstallerName == "DisplayControl-Setup-99.0.0.exe" && installable.InstallerUrl == download + "DisplayControl-Setup-99.0.0.exe" && installable.ChecksumsUrl == download + "SHA256SUMS.txt", "finds the installer and checksums of the release");
        string foreignAssets = assets.Replace(UpdateChecker.DownloadUrlPrefix, "https://example.com/");
        Check(UpdateChecker.ParseRelease("{\"tag_name\":\"v99.0.0\",\"html_url\":\"" + page + "\",\"assets\":" + foreignAssets + "}").InstallerUrl == null, "ignores downloads hosted elsewhere");
        string noSums = "[{\"name\":\"DisplayControl-Setup-99.0.0.exe\",\"browser_download_url\":\"" + download + "DisplayControl-Setup-99.0.0.exe\"}]";
        Check(UpdateChecker.ParseRelease("{\"tag_name\":\"v99.0.0\",\"html_url\":\"" + page + "\",\"assets\":" + noSums + "}").InstallerUrl == null, "no checksum file means no in-app install");

        string hash = new string('a', 64);
        string sums = hash + "  DisplayControl-1.0.0-portable.zip\n" + hash.Replace('a', 'B') + "  DisplayControl-Setup-99.0.0.exe\r\n";
        Check(UpdateInstaller.ExpectedHash(sums, "DisplayControl-Setup-99.0.0.exe") == hash.Replace('a', 'b'), "reads the installer's line from SHA256SUMS.txt");
        Check(UpdateInstaller.ExpectedHash(sums, "missing.exe") == null && UpdateInstaller.ExpectedHash("xyz  DisplayControl-Setup-99.0.0.exe", "DisplayControl-Setup-99.0.0.exe") == null, "rejects missing or malformed hashes");

        string file = Path.Combine(Path.GetTempPath(), "display-control-hash-test.txt");
        File.WriteAllText(file, "abc");
        Check(UpdateInstaller.Sha256Of(file) == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", "SHA-256 matches the known value for \"abc\"");
        File.Delete(file);
    }

    static void TestUnitSlider()
    {
        using (var slider = new UnitSlider { Maximum = 100 })
        {
            int userChanges = 0;
            slider.ValueChangedByUser += delegate { userChanges++; };
            slider.Value = 20;
            Check(userChanges == 0, "setting Value from code is not reported as a user change");
            Check(slider.StepBy(1) && slider.Value == 21 && userChanges == 1, "one step moves exactly one unit");
            Check(slider.StepBy(-1) && slider.Value == 20, "one step back returns to the previous value");
            slider.Value = 100;
            Check(!slider.StepBy(1) && slider.Value == 100 && userChanges == 2, "stepping past the maximum does nothing");
            slider.Value = -5;
            Check(slider.Value == 0, "values below zero are clamped");
            slider.Maximum = 50;
            slider.Value = 80;
            Check(slider.Value == 50, "values above a lowered maximum are clamped");
        }
    }

    static void TestMonitorServiceRules()
    {
        using (var service = new MonitorService())
        {
            SetMonitors(service, SampleMonitors());
            string changed = null;
            service.ValueChanged += delegate(string id, MonitorFeature feature, int value) { changed = id + "/" + feature + "/" + value; };

            Check(Throws<ArgumentOutOfRangeException>(() => service.Set("SAMPLE\\1", MonitorFeature.Brightness, 101)), "rejects a value above the monitor's maximum");
            Check(Throws<ArgumentOutOfRangeException>(() => service.Set("SAMPLE\\1", MonitorFeature.Brightness, -1)), "rejects a negative value");
            Check(Throws<InvalidOperationException>(() => service.Set("SAMPLE\\3", MonitorFeature.Brightness, 10)), "rejects a monitor without control");
            Check(Throws<InvalidOperationException>(() => service.Set("no such monitor", MonitorFeature.Contrast, 10)), "rejects an unknown monitor");
            Check(changed == null, "rejected values are not announced");
            // The sample monitor has no hardware behind it, so the write that follows fails harmlessly on the worker.
            service.Set("SAMPLE\\1", MonitorFeature.Brightness, 21);
            Check(changed == "SAMPLE\\1/Brightness/21" && service.Monitors[0].Brightness.Current == 21, "an accepted value updates the snapshot and is announced at once");
        }

        using (var service = new MonitorService())
        {
            SetMonitors(service, SampleMonitors());
            service.Sync = new SyncProfile();
            service.Sync.AddPoint(Point(0, 20));
            service.Sync.AddPoint(Point(100, 100));
            service.Sync.IsEnabled = true;
            var announced = new List<string>();
            service.ValueChanged += delegate(string id, MonitorFeature feature, int value) { announced.Add(id + "=" + value); };

            service.Set("SAMPLE\\1", MonitorFeature.Brightness, 40);
            Check(announced.SequenceEqual(new[] { "SAMPLE\\1=40", "SAMPLE\\2=52" }), "with sync on, the matched monitor follows (0↔20, 100↔100: 40 → 52): " + string.Join(", ", announced));
            announced.Clear();
            service.Set("SAMPLE\\1", MonitorFeature.Brightness, 40);
            Check(announced.SequenceEqual(new[] { "SAMPLE\\1=40" }), "a follower already at its level is not written again");
            announced.Clear();
            service.Set("SAMPLE\\1", MonitorFeature.Brightness, 51);
            Check(announced.SequenceEqual(new[] { "SAMPLE\\1=51", "SAMPLE\\2=61" }), "one unit on the source moves the target by its mapped amount");
            announced.Clear();
            service.SetWithoutSync("SAMPLE\\1", MonitorFeature.Brightness, 30);
            Check(announced.SequenceEqual(new[] { "SAMPLE\\1=30" }), "calibration moves one monitor only");
            announced.Clear();
            service.Set("SAMPLE\\2", MonitorFeature.Brightness, 61);
            Check(announced.SequenceEqual(new[] { "SAMPLE\\2=61", "SAMPLE\\1=51" }), "any monitor can lead");
            announced.Clear();
            announced.Clear();
            service.Set("SAMPLE\\1", MonitorFeature.RedGain, 40);
            Check(announced.SequenceEqual(new[] { "SAMPLE\\1=40" }), "only brightness syncs; colour moves one monitor");
            announced.Clear();
            service.Sync.IsEnabled = false;
            service.Set("SAMPLE\\1", MonitorFeature.Brightness, 70);
            Check(announced.Count == 1, "turning sync off stops the others following");

            int notified = 0;
            service.SettingsChanged += delegate { notified++; };
            service.Sync = new SyncProfile();
            Check(service.SaveMatchPoint() == 1 && service.Sync.IsActive && notified == 1, "saving the first match point switches sync on and announces it");
            Dictionary<string, int> saved = service.Sync.Points[0];
            Check(saved.Count == 2 && saved["SAMPLE\\1"] == 70 && saved["SAMPLE\\2"] == 61, "a match point holds every monitor with brightness control, at its current level");
        }

        using (var service = new MonitorService())
        {
            SetMonitors(service, SampleMonitors());
            service.Sync = new SyncProfile();
            service.Sync.AddPoint(Point(0, 20));
            service.Sync.AddPoint(Point(100, 100));
            service.Sync.IsEnabled = true;
            service.Locks = new FeatureLocks();
            service.LightsOff = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var announced = new List<string>();
            service.ValueChanged += delegate(string id, MonitorFeature feature, int value) { announced.Add(id + "=" + value); };

            service.Locks.SetLocked("SAMPLE\\2", MonitorFeature.Brightness, true);
            service.Set("SAMPLE\\2", MonitorFeature.Brightness, 80);
            Check(announced.Count == 0 && service.Monitors[1].Brightness.Current == 60, "a locked setting can't be changed");
            service.Set("SAMPLE\\1", MonitorFeature.Brightness, 40);
            Check(announced.SequenceEqual(new[] { "SAMPLE\\1=40" }), "a locked monitor doesn't follow sync");
            announced.Clear();
            service.Set("SAMPLE\\2", MonitorFeature.BlueGain, 44);
            Check(announced.SequenceEqual(new[] { "SAMPLE\\2=44" }), "other settings of a locked monitor still change");

            // Light: off remembers the level and goes to 0, on puts it back, also for a locked brightness.
            announced.Clear();
            service.SetLight("SAMPLE\\2", false);
            Check(!service.IsLightOn("SAMPLE\\2") && service.Monitors[1].Brightness.Current == 0 && service.LightsOff["SAMPLE\\2"] == 60, "switching a light off sets brightness to 0 and remembers 60, even while locked");
            service.SetLight("SAMPLE\\2", true);
            Check(service.IsLightOn("SAMPLE\\2") && service.Monitors[1].Brightness.Current == 60 && announced.SequenceEqual(new[] { "SAMPLE\\2=0", "SAMPLE\\2=60" }), "switching it back on restores 60");
            service.Locks.SetLocked("SAMPLE\\2", MonitorFeature.Brightness, false);

            announced.Clear();
            service.SetLight("SAMPLE\\2", false);
            service.Set("SAMPLE\\1", MonitorFeature.Brightness, 50);
            Check(announced.SequenceEqual(new[] { "SAMPLE\\2=0", "SAMPLE\\1=50" }), "sync doesn't turn a light back on");
            service.Sync.IsEnabled = false;
            service.Set("SAMPLE\\2", MonitorFeature.Brightness, 30);
            Check(service.IsLightOn("SAMPLE\\2") && !service.LightsOff.ContainsKey("SAMPLE\\2"), "raising the brightness by hand switches the light on and forgets the old level");

            service.ToggleAllLights();
            Check(!service.IsLightOn("SAMPLE\\1") && !service.IsLightOn("SAMPLE\\2") && service.Monitors[0].Brightness.Current == 0, "the shortcut switches every light off");
            service.ToggleAllLights();
            Check(service.IsLightOn("SAMPLE\\1") && service.Monitors[0].Brightness.Current == 50 && service.Monitors[1].Brightness.Current == 30, "pressed again, every light comes back at its own level");
            service.SetLight("SAMPLE\\1", false);
            service.ToggleAllLights();
            Check(!service.IsLightOn("SAMPLE\\1") && !service.IsLightOn("SAMPLE\\2"), "with any light on, the shortcut switches them all off");
            service.ToggleAllLights();
            Check(service.LightsOff.Count == 0 && service.Monitors[0].Brightness.Current == 50, "a light that was already off comes back at the level it had");
        }

        // Presets that leave the displays as they are; arranging displays is not tested, since it would change real ones.
        using (var service = new MonitorService())
        {
            SetMonitors(service, SampleMonitors());
            service.LightsOff = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var applied = new List<string>();
            service.PresetApplied += delegate(DisplayPreset preset, string error) { applied.Add(preset.Name + ":" + (error ?? "ok")); };

            service.ApplyPreset(new DisplayPreset { Name = "Dark", Light = PresetLight.Off });
            Check(!service.IsLightOn("SAMPLE\\1") && !service.IsLightOn("SAMPLE\\2") && service.Monitors[0].Brightness.Current == 0 && applied.SequenceEqual(new[] { "Dark:ok" }),
                "a preset that leaves the displays alone switches every light off at once and reports it");
            service.ApplyPreset(new DisplayPreset { Name = "Same" });
            Check(!service.IsLightOn("SAMPLE\\1") && applied.Last() == "Same:ok", "\"Leave as is\" for the light changes no light");
            service.ApplyPreset(new DisplayPreset { Name = "Bright", Light = PresetLight.On });
            Check(service.LightsOff.Count == 0 && service.Monitors[0].Brightness.Current == 20 && service.Monitors[1].Brightness.Current == 60, "a preset with the light on brings every display back to its level");
        }
    }

    static void TestMonitorRefreshNotifications()
    {
        using (var service = new MonitorService())
        {
            int notifications = 0;
            service.MonitorsChanged += delegate { notifications++; };
            service.PublishMonitors(new MonitorInfo[0]);
            service.PublishMonitors(new MonitorInfo[0]);
            Check(service.HasLoaded && notifications == 1, "the first empty refresh completes loading just once");

            var first = new MonitorInfo { Id = "sample", Brightness = new FeatureRange(40, 100), Resolutions = new[] { new Size(1920, 1080) } };
            service.PublishMonitors(new[] { first });
            using (var form = new MainForm(service, new TestHost()))
            {
                var currentView = typeof(MainForm).GetField("currentView", BindingFlags.Instance | BindingFlags.NonPublic);
                object view = currentView.GetValue(form);
                var next = new MonitorInfo { Id = "sample", Brightness = new FeatureRange(40, 100), Resolutions = new[] { new Size(1920, 1080) } };
                for (int i = 0; i < 20; i++) service.PublishMonitors(new[] { next });
                Check(notifications == 2 && ReferenceEquals(view, currentView.GetValue(form)), "20 identical refreshes keep the current page and publish no changes");

                next.Brightness.Current = 41;
                service.PublishMonitors(new[] { next });
                Check(notifications == 3 && service.Monitors[0].Brightness.Current == 41, "an externally changed brightness reaches the open page");
                var newMode = new MonitorInfo { Id = "sample", Brightness = new FeatureRange(41, 100), Resolutions = new[] { new Size(2560, 1440) } };
                service.PublishMonitors(new[] { newMode });
                Check(notifications == 4 && service.Monitors[0].Resolutions[0].Width == 2560, "a changed resolution list reaches the open page");
            }
        }
    }

    sealed class HeldMonitorResult : SynchronizationContext
    {
        public readonly TaskCompletionSource<bool> Posted = new TaskCompletionSource<bool>();
        public readonly TaskCompletionSource<bool> Release = new TaskCompletionSource<bool>();

        public override void Post(SendOrPostCallback callback, object state)
        {
            Posted.TrySetResult(true);
            Release.Task.Wait(RefreshTimeoutMilliseconds);
        }
    }

    static void TestTrayRefreshCoalescing()
    {
        var result = new HeldMonitorResult();
        var previous = SynchronizationContext.Current;
        MonitorService service;
        try
        {
            SynchronizationContext.SetSynchronizationContext(result);
            service = new MonitorService();
        }
        finally { SynchronizationContext.SetSynchronizationContext(previous); }

        using (service)
        {
            service.Refresh();
            try
            {
                bool posted = result.Posted.Task.Wait(RefreshTimeoutMilliseconds);
                Check(posted, "the first hardware read reaches its completion handler");
                if (!posted) return;

                var pending = typeof(MonitorService).GetField("refreshRequested", BindingFlags.Instance | BindingFlags.NonPublic);
                for (int i = 0; i < 10; i++) service.RefreshIfIdle();
                Check(!(bool)pending.GetValue(service), "reopening tray controls during a refresh queues no duplicate read");
                service.Refresh();
                Check((bool)pending.GetValue(service), "a manual refresh can still queue another read");
            }
            finally { result.Release.TrySetResult(true); }
        }
    }

    // Reads the real monitors without changing anything. CI machines usually have none that answer DDC/CI.
    static void TestConnectedMonitors()
    {
        // The crash in 1.2.0's log: a refresh finished, its result waited in the message queue while the app exited, and
        // then updated the disposed tray icon. Without pumping, the result stays queued until after Dispose. A refresh takes
        // well under 5 s here; were it slower, the check would pass without proving anything rather than fail.
        bool lateResult = false;
        var exiting = new MonitorService();
        exiting.MonitorsChanged += delegate { lateResult = true; };
        exiting.Refresh();
        Thread.Sleep(5000);
        exiting.Dispose();
        PumpFor(300);
        Check(!lateResult, "a refresh that finishes as the app exits changes nothing afterwards");

        using (var service = new MonitorService())
        {
            bool done = false;
            service.MonitorsChanged += delegate { done = true; };
            service.Refresh();
            // Results are posted to this thread's WinForms context, so keep pumping messages while waiting.
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(RefreshTimeoutMilliseconds);
            while (!done && DateTime.UtcNow < deadline)
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
            Check(done, "a refresh finishes");
            foreach (MonitorInfo monitor in service.Monitors)
            {
                Console.WriteLine("       {0}: {1}x{2} @{3} Hz, {4}%, {5}, brightness {6}, contrast {7}", monitor.Name, monitor.Bounds.Width, monitor.Bounds.Height, monitor.RefreshRate, monitor.ScalePercent, monitor.Backend,
                    monitor.Brightness == null ? "-" : monitor.Brightness.Current + "/" + monitor.Brightness.Maximum,
                    monitor.Contrast == null ? "-" : monitor.Contrast.Current + "/" + monitor.Contrast.Maximum);
                EdidInfo edid = monitor.Edid;
                Console.WriteLine("         EDID: {0}", edid == null ? "none" : string.Format("{0} {1:X4} '{2}' {3}, peak {4} nits, black {5} nits", edid.ManufacturerId, edid.ProductCode, edid.ModelName, edid.Year,
                    edid.MaxLuminance.HasValue ? edid.MaxLuminance.Value.ToString("0.#") : "-", edid.MinLuminance.HasValue ? edid.MinLuminance.Value.ToString("0.###") : "-"));
            }
            Check(service.Monitors.Select(m => m.Id).Distinct().Count() == service.Monitors.Count, "found " + service.Monitors.Count + " monitor(s), each with its own id");
            Check(service.Monitors.Count(m => m.IsPrimary) <= 1, "at most one main display");

            List<string> connected = DisplayLayout.ConnectedMonitorIds();
            Console.WriteLine("       Display configuration: {0}", string.Join(", ", connected.ToArray()));
            List<MonitorInfo> named = service.Monitors.Where(m => !m.Id.Contains("#")).ToList(); // ids made from a Windows device name
            Check(named.All(m => connected.Contains(m.Id)), "the display configuration names every display by the same id as the monitor list");
            Check(service.Monitors.All(m => m.Resolutions != null && m.Resolutions.Count > 0 && m.Resolutions.Distinct().Count() == m.Resolutions.Count), "each display lists its resolutions, without repeats");
            Console.WriteLine("       Scale from the display configuration: {0}", string.Join(", ", named.Select(m => m.Name + " " + DisplayLayout.ReadScalePercent(m.Id) + "%").ToArray()));
            Check(named.All(m => DisplayLayout.ReadScalePercent(m.Id) == m.ScalePercent), "the scale steps of the display configuration give the scale each display has");
        }
    }

    static void TestDisplayScale()
    {
        float original = DisplayScale.Factor;
        try
        {
            DisplayScale.UseDpi(144);
            Check(DisplayScale.Scale(10) == 15 && Math.Abs(Theme.Body.Size - 21f) < 0.01f && Theme.Body.Unit == GraphicsUnit.Pixel, "a 150% display scales sizes and fonts by 1.5");
            DisplayScale.UseDpi(96);
            Check(DisplayScale.Scale(10) == 10 && Math.Abs(Theme.Title.Size - 28f) < 0.01f, "fonts follow a new scale");
            DisplayScale.UseDpi(0);
            Check(DisplayScale.Factor == 1f, "an unreadable DPI keeps the current scale");
        }
        finally
        {
            DisplayScale.UseDpi((uint)Math.Round(original * 96));
        }
        using (var button = new ThemedButton())
            Check(Theme.HandCursor.Handle == NativeMethods.LoadCursor(IntPtr.Zero, (IntPtr)NativeMethods.IdcHand) && Theme.HandCursor.Handle != Cursors.Hand.Handle && button.Cursor == Theme.HandCursor,
                "controls point with Windows' own hand, which follows the display scale, not WinForms' 32 px one");
    }

    static void TestRenderedForms()
    {
        var host = new TestHost();
        using (var service = new MonitorService())
        {
            List<MonitorInfo> sample = SampleMonitors();
            sample[0].Edid = EdidInfo.Parse(SampleEdid(74, 56));
            sample[1].Edid = EdidInfo.Parse(SampleEdid(0, 0)); // reports no luminance
            service.Luminance = new Luminance();
            service.Luminance.SetPeakOverride("SAMPLE\\2", 300);
            service.Locks = host.Settings.Locks;
            service.OverviewFeatures = host.Settings.OverviewFeatures;
            service.LightsOff = host.Settings.LightsOff;
            service.Presets = host.Settings.Presets;
            service.Presets.Add(new DisplayPreset { Name = "Remote", Layout = PresetLayout.Only, OnlyMonitorId = "SAMPLE\\1", OnlyMonitorName = "Studio Display 27", Light = PresetLight.Off, Shortcut = Keys.Control | Keys.Alt | Keys.R,
                Resolutions = { new PresetResolution { MonitorId = "SAMPLE\\1", MonitorName = "Studio Display 27", Width = 1920, Height = 1080, ScalePercent = 300 } } });
            service.Presets.Add(new DisplayPreset { Name = "Home", Layout = PresetLayout.Extend, Light = PresetLight.On });
            SetMonitors(service, sample);
            foreach (bool isDark in new[] { false, true })
            {
                Theme.Override(isDark);
                string theme = isDark ? "dark" : "light";
                foreach (string language in new[] { "en", "th" })
                {
                    Loc.Language = language;
                    using (var mainForm = new MainForm(service, host))
                    {
                        RenderForm(mainForm, "overview-" + language + "-" + theme);
                        Check(mainForm.CurrentPage == MainPage.Overview && FindAll<FeatureControl>(mainForm).Count == 2 && FindAll<LightSwitch>(mainForm).Count == 2,
                            "the window opens on the Overview: brightness and a light switch for each controllable display");
                        mainForm.ShowMonitor("SAMPLE\\1");
                        RenderForm(mainForm, "main-" + language + "-" + theme);
                        RenderScrolled(mainForm, "main-" + language + "-" + theme);
                        mainForm.ShowSettingsPage();
                        RenderForm(mainForm, "settings-" + language + "-" + theme);
                        mainForm.ShowPresetsPage();
                        RenderForm(mainForm, "presets-" + language + "-" + theme);
                        PresetsPage presetsPage = FindAll<PresetsPage>(mainForm).Single();
                        ClickAndWait(presetsPage, Loc.T("preset.showDetails"));
                        RenderForm(mainForm, "presets-details-" + language + "-" + theme);
                        using (ContextMenuStrip menu = CreateRowMenu(presetsPage, service.Presets[0]))
                            RenderMenu(menu, "presets-menu-" + language + "-" + theme);
                        ChooseFromMenu(presetsPage, service.Presets[0], Loc.T("preset.edit"));
                        RenderForm(mainForm, "presets-edit-" + language + "-" + theme);
                    }
                    using (var panel = new TrayPanel(service))
                    {
                        RenderPanel(panel, "tray-panel-" + language + "-" + theme);
                        List<ThemedButton> presetButtons = FindAll<ThemedButton>(panel).Where(b => b.Text == "Remote" || b.Text == "Home").ToList();
                        Check(presetButtons.Count == 2 && presetButtons[0].Width == presetButtons[1].Width
                            && Math.Abs(2 * presetButtons[0].Width + DisplayScale.Scale(8) - (DisplayScale.Scale(380) - 2 * DisplayScale.Scale(12))) <= 1,
                            "the tray panel has a button per preset, sharing the width");
                        Check(presetButtons[1].Text == "Home" && presetButtons[1].Look == ButtonLook.Accent && presetButtons[1].Glyph == Glyphs.CheckMark && presetButtons[0].Look == ButtonLook.Standard,
                            "the tray panel marks the preset in use");
                    }
                }
            }
            Theme.Override(false);
            var extraPresets = new[] { "Desk", "TV", "Travel" }.Select(name => new DisplayPreset { Name = name }).ToList();
            service.Presets.AddRange(extraPresets);
            foreach (bool isDark in new[] { false, true })
            {
                Theme.Override(isDark);
                foreach (string language in new[] { "en", "th" })
                {
                    Loc.Language = language;
                    using (var dialog = new TrayDialog(service))
                    {
                        RenderDrawn(dialog, "tray-dialog-" + language + "-" + (isDark ? "dark" : "light"));
                        Check(dialog.ClientSize == new Size(DisplayScale.Scale(440), DisplayScale.Scale(520)), "the window is 440 × 520 at 100%, like Snapshot's and Script Tray's");
                        Control body = dialog.Panel.Parent;
                        Check(dialog.Panel.Width == body.ClientSize.Width && FindAll<FeatureControl>(dialog.Panel).All(c => c.Right <= dialog.Panel.Width),
                            "the tray panel fills the window's width, beside the scrollbar when there is one");
                        ThemedButton close = FindAll<ThemedButton>(dialog).Single(b => b.AccessibleName == Loc.T("tray.close"));
                        Check(close.IsIconOnly && close.Width == DisplayScale.Scale(32) && close.Height == close.Width,
                            "the close button's hover target is a 32 × 32 square");
                        Point closeCorner = dialog.PointToClient(close.PointToScreen(new Point(close.Width, 0)));
                        Check(closeCorner.X == dialog.ClientSize.Width - DisplayScale.Scale(16) && closeCorner.Y == DisplayScale.Scale(16) && close.Parent.Bottom <= body.Top,
                            "the close button sits at the top right, 16 px in, above the panel");
                        Check(dialog.Icon == ThemedForm.AppIcon, "the window shows the app's icon");
                    }
                }
            }
            Theme.Override(false);
            Loc.Language = "en";
            using (var dialog = new TrayDialog(service) { Location = new Point(OffScreenCoordinate, OffScreenCoordinate) })
            {
                dialog.Show();
                PumpFor(50);
                FindAll<ThemedButton>(dialog).Single(b => b.AccessibleName == Loc.T("tray.close")).PerformClick();
                Check(dialog.IsDisposed, "the close button closes the window");
            }
            using (var panel = new TrayPanel(service))
            {
                RenderPanel(panel, "tray-panel-five-presets");
                var names = new HashSet<string>(service.Presets.Select(p => p.Name));
                List<ThemedButton> presetButtons = FindAll<ThemedButton>(panel).Where(b => names.Contains(b.Text)).ToList();
                Check(presetButtons.Count == 5 && presetButtons.Take(3).Select(b => b.Top).Distinct().Count() == 1 && presetButtons[3].Top > presetButtons[0].Top
                    && presetButtons[3].Top == presetButtons[4].Top && presetButtons[3].Width > presetButtons[0].Width,
                    "five presets fill two rows, three then two");
            }
            foreach (DisplayPreset extra in extraPresets) service.Presets.Remove(extra);
            Loc.Language = "en";
            TestPresetsPage(service, host);

            service.Sync = new SyncProfile();
            foreach (string language in new[] { "en", "th" })
            {
                Loc.Language = language;
                using (var mainForm = new MainForm(service, host))
                {
                    mainForm.ShowSyncPage();
                    RenderForm(mainForm, "sync-empty-" + language);
                }
            }
            Loc.Language = "en";
            service.Sync.AddPoint(Point(5, 30));
            service.Sync.AddPoint(Point(20, 56));
            service.Sync.AddPoint(Point(80, 100));
            service.Sync.IsEnabled = true;
            foreach (bool isDark in new[] { false, true })
            {
                Theme.Override(isDark);
                using (var mainForm = new MainForm(service, host))
                {
                    mainForm.ShowSyncPage();
                    RenderForm(mainForm, "sync-points-" + (isDark ? "dark" : "light"));
                    RenderScrolled(mainForm, "sync-points-" + (isDark ? "dark" : "light"));
                    Check(FindAll<FeatureControl>(mainForm).Count == 2 && FindAll<FeatureControl>(mainForm).All(c => c.Slider.AccessibleName.StartsWith(Loc.T("feature.Brightness"))), "the sync page has one brightness slider per monitor and nothing else");
                    Check(FindAll<ListBox>(mainForm).Single(l => l.Enabled).Items.Count == 3, "the sync page lists the saved brightness points");
                    mainForm.ShowMonitor("SAMPLE\\1");
                    RenderForm(mainForm, "main-synced-" + (isDark ? "dark" : "light"));
                }
            }
            Theme.Override(false);
            service.Sync = new SyncProfile();

            // Everything on the Overview, one brightness locked and one light off.
            service.OverviewFeatures.UnionWith(MonitorInfo.AllFeatures);
            service.Locks.SetLocked("SAMPLE\\1", MonitorFeature.Brightness, true);
            service.SetLight("SAMPLE\\2", false);
            using (var mainForm = new MainForm(service, host))
            {
                RenderForm(mainForm, "overview-everything");
                RenderScrolled(mainForm, "overview-everything");
                Check(FindAll<FeatureControl>(mainForm).Count == 9, "the Overview shows every chosen slider the displays have (5 + 4)");
                Check(FindAll<LightSwitch>(mainForm).Count(s => !s.Checked) == 1, "a light that is off shows as off");
                mainForm.ShowMonitor("SAMPLE\\1");
                RenderForm(mainForm, "main-locked");
                List<FeatureControl> controls = FindAll<FeatureControl>(mainForm);
                Check(controls.Count(c => !c.Slider.Enabled) == 1 && controls.Single(c => !c.Slider.Enabled).IsLocked, "a locked slider is disabled; the others are not");
                Check(FindAll<Label>(controls.Single(c => c.IsLocked)).All(l => l.Enabled), "the nits estimate of a locked slider stays enabled, so it keeps its readable colour");
                Check(FindAll<ToggleSwitch>(mainForm).Count(t => !(t is LightSwitch)) == 2, "the Picture and Color sections each have a lock-all switch");
                ToggleSwitch lockColor = FindAll<ToggleSwitch>(mainForm).Where(t => !(t is LightSwitch)).Last();
                lockColor.Checked = true;
                Check(MonitorInfo.ColorFeatures.All(f => service.IsLocked("SAMPLE\\1", f)) && !service.IsLocked("SAMPLE\\1", MonitorFeature.Contrast), "the section switch locks every colour slider and nothing else");
                Check(FindAll<FeatureControl>(mainForm).Count(c => !c.Slider.Enabled) == 4, "the colour sliders turn disabled at once");
                lockColor.Checked = false;
            }
            using (var panel = new TrayPanel(service))
            {
                RenderPanel(panel, "tray-panel-everything");
                Check(FindAll<FeatureControl>(panel).Count == 9 && FindAll<LightSwitch>(panel).Count == 2, "the tray panel shows the Overview's sliders and a light switch per display");
            }
            using (ContextMenuStrip menu = TrayPanel.CreateMenu())
            {
                var panel = new TrayPanel(service);
                TrayPanel.Host(menu, panel);
                Check(menu.Items.Count == 1 && ((ToolStripControlHost)menu.Items[0]).Control == panel && menu.Items[0].Size == panel.Size, "the tray menu hosts the panel at its size");
                Check(!FindAll<ThemedButton>(panel).Any(b => new[] { "menu.open", "menu.settings", "menu.checkUpdates", "menu.exit" }.Any(key => b.Text == Loc.T(key))),
                    "the panel holds no app commands; they are on the right click");
            }
            // The tray icon's right click runs NotifyIcon.ShowContextMenu; this repeats it with the app window open, the case
            // in which the old custom panel window closed by itself.
            using (var appWindow = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 300, 200) })
            using (var icon = new NotifyIcon())
            using (ContextMenuStrip menu = TrayPanel.CreateMenu())
            {
                TrayPanel.Host(menu, new TrayPanel(service));
                icon.ContextMenuStrip = menu;
                appWindow.Show();
                appWindow.Activate();
                PumpFor(200);
                typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(icon, null);
                PumpFor(600);
                Check(menu.Visible, "the tray panel opens and stays open while the app window is open");
                const int WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202;
                PostMessage(appWindow.Handle, WM_LBUTTONDOWN, new IntPtr(1), new IntPtr(50 << 16 | 50));
                PostMessage(appWindow.Handle, WM_LBUTTONUP, IntPtr.Zero, new IntPtr(50 << 16 | 50));
                PumpFor(200);
                Check(!menu.Visible, "a click in the app window closes the tray panel");
            }
            // Opening the menu refreshes the monitors, and the main window rebuilds its buttons; removing its focused
            // button used to focus the next one, which brought the window up and closed the menu.
            using (var mainForm = new MainForm(service, host) { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = System.Drawing.Point.Empty })
            using (var taskbar = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 200, 100) })
            using (var icon = new NotifyIcon())
            using (ContextMenuStrip menu = TrayPanel.CreateMenu())
            {
                TrayPanel.Host(menu, new TrayPanel(service));
                icon.ContextMenuStrip = menu;
                mainForm.Show();
                mainForm.Activate();
                FindAll<ThemedButton>(mainForm).First(b => b.Text == Loc.T("overview.title")).Focus();
                // Clicking the tray icon first takes activation away from the app window.
                taskbar.Show();
                taskbar.Activate();
                PumpFor(200);
                typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(icon, null);
                PumpFor(300);
                RaiseMonitorsChanged(service);
                PumpFor(300);
                Check(menu.Visible && !mainForm.ContainsFocus, "a refresh while the tray panel is open leaves the panel open and the main window in the background");
            }
            using (var panel = new TrayPanel(service))
            {
                FeatureControl first = FindAll<FeatureControl>(panel).First();
                IList<MonitorInfo> refreshed = SampleMonitors();
                refreshed.First(m => m.Id == first.MonitorId).Brightness.Current = 33;
                SetMonitors(service, refreshed);
                RaiseMonitorsChanged(service);
                Check(FindAll<FeatureControl>(panel).First() == first && first.Slider.Value == 33, "a refresh with the same displays keeps the panel's rows (no flicker) and shows the new values");
                refreshed.First(m => m.Id == first.MonitorId).Name = "Renamed";
                RaiseMonitorsChanged(service);
                Check(FindAll<FeatureControl>(panel).First() != first, "a refresh that changes the displays rebuilds the panel");
                SetMonitors(service, sample);
            }
            service.SetLight("SAMPLE\\2", true);
            service.Locks.SetLocked("SAMPLE\\1", MonitorFeature.Brightness, false);
            service.OverviewFeatures.ExceptWith(MonitorInfo.AllFeatures.Skip(1));

            // Rendered off-screen like the other forms; the sample monitor is 1920 × 1080.
            foreach (string language in new[] { "en", "th" })
            {
                Loc.Language = language;
                using (var patternForm = new MatchPatternForm(service, sample[0]))
                {
                    patternForm.Bounds = sample[1].Bounds;
                    foreach (TestPattern pattern in Enum.GetValues(typeof(TestPattern)))
                    {
                        if (language == "th" && pattern != TestPattern.White) continue;
                        patternForm.ShowPattern(pattern);
                        RenderForm(patternForm, "pattern-" + pattern + "-" + language);
                    }
                    Check(patternForm.Pattern == TestPattern.White || language == "en", "pattern windows switch patterns");
                    Check(FindAll<FeatureControl>(patternForm).Count == 5, "the pattern window has brightness, contrast and RGB for its monitor");
                    patternForm.ControlsVisible = false;
                    RenderForm(patternForm, "pattern-hidden-controls-" + language);
                }
            }
            Loc.Language = "en";

            using (var mainForm = new MainForm(service, host))
            {
                mainForm.ShowMonitor("SAMPLE\\3");
                RenderForm(mainForm, "main-unsupported-monitor");
                Check(FindAll<FeatureControl>(mainForm).Count == 0, "a monitor without control shows no sliders");
                mainForm.ShowMonitor("SAMPLE\\2");
                Check(FindAll<FeatureControl>(mainForm).Count == 5, "a DDC/CI monitor shows brightness, contrast and RGB");
                Check(FindAll<FeatureControl>(mainForm).Count(c => !c.Slider.Enabled) == 1, "contrast is disabled where the monitor lacks it");
                mainForm.ShowMonitor("SAMPLE\\1");
                mainForm.ShowMonitor("SAMPLE\\2");
                // A failed write after switching pages used to hit an error label disposed with the previous page.
                typeof(MainForm).GetMethod("ShowWriteError", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(mainForm, new object[] { "SAMPLE\\2", MonitorFeature.Brightness, "test" });
                Check(FindAll<Label>(mainForm).Any(l => !l.IsDisposed && l.ForeColor == Theme.Danger && l.Text.EndsWith(": test")), "a write error still shows after switching monitors");

                mainForm.ShowSettingsPage();
                host.Settings.Language = "en";
                Loc.Language = "th";
                mainForm.RebuildForLanguage();
                Check(mainForm.CurrentPage == MainPage.Settings && FindAll<Label>(mainForm).Any(l => l.Text == Loc.T("settings.title")), "a language change rebuilds the window on the same page");
                Loc.Language = "en";
            }
        }

        using (Icon trayIcon = TrayIcons.CreateAppIcon())
            SaveEnlarged(trayIcon.ToBitmap(), "tray-icon");
        using (Icon trayIcon = TrayIcons.CreateAppIcon(true))
            SaveEnlarged(trayIcon.ToBitmap(), "tray-icon-lights-off");
        using (var icon = new Icon(Path.Combine("assets", "DisplayControl.ico"), 256, 256))
            icon.ToBitmap().Save(Path.Combine(OutputFolder, "app-icon.png"));
        Check(true, "forms rendered to " + OutputFolder);
    }

    // The page's own rules, on the two presets of TestRenderedForms ("Remote": only display 1 at 1920 × 1080 and 300%, Ctrl+Alt+R;
    // "Home": extend, light on).
    static void TestPresetsPage(MonitorService service, TestHost host)
    {
        MethodInfo pressKeys = typeof(ShortcutBox).GetMethod("Change", BindingFlags.Instance | BindingFlags.NonPublic);
        DisplayPreset remote = service.Presets[0], home = service.Presets[1];
        using (var mainForm = new MainForm(service, host))
        {
            mainForm.ShowPresetsPage();
            RenderForm(mainForm, "presets-list"); // creates the handles the page posts its rebuilds to
            PresetsPage page = FindAll<PresetsPage>(mainForm).Single();
            Check(service.ActivePreset == home && FindAll<SettingCard>(page)[2].Description.StartsWith(Loc.T("preset.inUse"))
                && !FindAll<SettingCard>(page)[1].Description.StartsWith(Loc.T("preset.inUse")), "the row of the preset in use says so (Home: the sample displays are side by side, lights on)");
            var bright = new DisplayPreset { Name = "Bright", Light = PresetLight.On };
            service.Presets.Add(bright);
            Check(service.ActivePreset == home, "of several presets in use, the first is shown");
            service.ApplyPreset(bright); // lights already on: nothing is written
            Check(service.ActivePreset == bright, "unless another one was applied last");
            service.Presets.Remove(bright);
            Check(service.ActivePreset == home, "a deleted preset is not in use");
            Check(FindAll<SettingCard>(page).Count == 3 && FindAll<ThemedComboBox>(page).Count == 0 && !page.IsEditing, "the list has the Add row and one row per preset, and nothing to edit");
            Check(FindAll<SettingCard>(page).Skip(1).All(row => FindAll<ThemedButton>(row).Count == 3)
                && FindAll<ThemedButton>(page).Count(b => b.Text == Loc.T("preset.apply")) == 2, "each row has three buttons: Apply, More and the chevron");

            Check(!IsMenuCommandEnabled(page, remote, Loc.T("preset.moveUp")) && IsMenuCommandEnabled(page, remote, Loc.T("preset.moveDown"))
                && IsMenuCommandEnabled(page, home, Loc.T("preset.moveUp")) && !IsMenuCommandEnabled(page, home, Loc.T("preset.moveDown")),
                "in the More menu the first preset can't move up and the last can't move down");
            int saves = 0;
            Action countSave = delegate { saves++; };
            service.SettingsChanged += countSave;
            ChooseFromMenu(page, home, Loc.T("preset.moveUp"));
            service.SettingsChanged -= countSave;
            Check(service.Presets[0] == home && service.Presets[1] == remote && saves == 1
                && FindAll<ThemedButton>(FindAll<SettingCard>(page)[1]).Any(b => b.AccessibleName == string.Format(Loc.T("preset.more"), "Home")), "moving Home up puts it first, saves the order and redraws the list");
            ChooseFromMenu(page, home, Loc.T("preset.moveDown"));
            Check(service.Presets[0] == remote && service.Presets[1] == home, "and moving it down puts it back");

            ClickAndWait(page, Loc.T("preset.showDetails"));
            Check(FindAll<TextBox>(page).Any(t => t.Text == "1920 × 1080") && FindAll<TextBox>(page).Any(t => t.Text == "300%") && FindAll<ThemedButton>(page).Count(b => b.AccessibleName == Loc.T("preset.hideDetails")) == 1,
                "the chevron opens one preset's details, with its resolution and scale");
            ClickAndWait(page, Loc.T("preset.hideDetails"));
            Check(FindAll<CardPanel>(page).Count == 0, "and closes them again");

            // Edit: nothing changes until Save; a clash or an empty name keeps the editor open.
            ChooseFromMenu(page, home, Loc.T("preset.edit"));
            Check(page.IsEditing && FindAll<ThemedComboBox>(page).Count == 7, "Edit opens the editor, with a resolution per display that offers some and a scale per display");
            TextBox nameBox = FindAll<TextBox>(page).First(t => !(t is ShortcutBox));
            ShortcutBox shortcut = FindAll<ShortcutBox>(page).Single();
            nameBox.Text = "At home";
            pressKeys.Invoke(shortcut, new object[] { Keys.Control | Keys.Alt | Keys.R });
            ClickAndWait(page, Loc.T("preset.save"));
            Check(page.IsEditing && home.Name == "Home" && home.Shortcut == Keys.None, "a shortcut another preset uses is not saved, and the editor stays open");
            pressKeys.Invoke(shortcut, new object[] { host.Settings.LightsShortcut });
            ClickAndWait(page, Loc.T("preset.save"));
            Check(page.IsEditing && home.Shortcut == Keys.None, "nor is the lights shortcut");
            pressKeys.Invoke(shortcut, new object[] { Keys.Control | Keys.Alt | Keys.H });
            nameBox.Text = "  ";
            ClickAndWait(page, Loc.T("preset.save"));
            Check(page.IsEditing && home.Name == "Home", "an empty name is not saved");
            nameBox.Text = "At home";
            FindBox(page, Loc.T("light.title")).SelectedIndex = (int)PresetLight.Off;
            Check(home.Light == PresetLight.On && home.Shortcut == Keys.None, "changes wait for Save");
            ClickAndWait(page, Loc.T("preset.cancel"));
            Check(!page.IsEditing && home.Name == "Home" && home.Light == PresetLight.On, "Cancel drops them");
            ChooseFromMenu(page, home, Loc.T("preset.edit"));
            FindAll<TextBox>(page).First(t => !(t is ShortcutBox)).Text = "At home";
            pressKeys.Invoke(FindAll<ShortcutBox>(page).Single(), new object[] { Keys.Control | Keys.Alt | Keys.H });
            ClickAndWait(page, Loc.T("preset.save"));
            Check(!page.IsEditing && service.Presets[1] == home && home.Name == "At home" && home.Shortcut == (Keys.Control | Keys.Alt | Keys.H), "Save changes the preset itself and goes back to the list");
            home.Name = "Home";
            home.Shortcut = Keys.None;

            // Displays and resolutions, on a copy of Remote. Studio Display 27 offers 3 sizes, Portable 15.6 offers 2.
            string studioName = string.Format(Loc.T("preset.resolutionOf"), "Studio Display 27"), portableName = string.Format(Loc.T("preset.resolutionOf"), "Portable 15.6");
            ChooseFromMenu(page, remote, Loc.T("preset.edit"));
            ThemedComboBox displays = FindBox(page, Loc.T("preset.displays")), studio = FindBox(page, studioName), portable = FindBox(page, portableName);
            Check(displays.Items.Count == 6 && displays.Text == string.Format(Loc.T("preset.only"), "Studio Display 27"), "Displays offers leave as is, extend, duplicate and each display alone");
            Check(studio.Items.Count == 4 && studio.Text == "1920 × 1080" && portable.Items.Count == 3 && portable.SelectedIndex == 0,
                "each display offers its own resolutions and shows the chosen one");
            Check(IsShown(CardOf(studio)) && !IsShown(CardOf(portable)), "\"only\" shows the resolution of the display left on");
            displays.SelectedIndex = 1;
            Check(IsShown(CardOf(studio)) && IsShown(CardOf(portable)), "Extend shows every display's");
            portable.SelectedIndex = 2;
            displays.SelectedIndex = 2;
            Check(!IsShown(CardOf(studio)) && !IsShown(CardOf(portable)) && FindAll<Label>(page).Any(l => l.Text == Loc.T("preset.duplicateResolution") && IsShown(l)),
                "Duplicate shows none and says why");
            displays.SelectedIndex = 1;
            Check(portable.Text == "1280 × 720" && remote.Layout == PresetLayout.Only && remote.Resolutions.Count == 1, "choices outlast a change of arrangement, and the preset itself is untouched while editing");
            ClickAndWait(page, Loc.T("preset.save"));
            Check(remote.Layout == PresetLayout.Extend && remote.Resolutions.Count == 2 && remote.ResolutionOf("SAMPLE\\1").Width == 1920 && remote.ResolutionOf("SAMPLE\\2").Width == 1280
                && remote.ResolutionOf("SAMPLE\\2").MonitorName == "Portable 15.6", "Save stores a resolution per display");
            Check(FindAll<SettingCard>(page).Any(c => c.Description != null && c.Description.Contains(string.Format(Loc.T("preset.resolutionCount"), 2))), "the row counts the displays that get a resolution");

            ChooseFromMenu(page, remote, Loc.T("preset.edit"));
            FindBox(page, Loc.T("preset.displays")).SelectedIndex = 4; // only Portable 15.6
            ClickAndWait(page, Loc.T("preset.save"));
            Check(remote.OnlyMonitorId == "SAMPLE\\2" && remote.Resolutions.Count == 1 && remote.ResolutionOf("SAMPLE\\2").Height == 720, "Save keeps only the resolutions the arrangement uses");

            remote.SetResolution("SAMPLE\\2", "Portable 15.6", new Size(3840, 2160));
            ChooseFromMenu(page, remote, Loc.T("preset.edit"));
            Check(FindBox(page, portableName).SelectedIndex == 0, "a resolution the display doesn't offer is dropped");
            ClickAndWait(page, Loc.T("preset.cancel"));
            remote.Layout = PresetLayout.Only;
            remote.OnlyMonitorId = "SAMPLE\\1";
            remote.OnlyMonitorName = "Studio Display 27";
            remote.Resolutions.Clear();
            remote.SetResolution("SAMPLE\\1", "Studio Display 27", new Size(1920, 1080));

            // Scale: every scale Windows has, for the displays the arrangement sets.
            ChooseFromMenu(page, remote, Loc.T("preset.edit"));
            ThemedComboBox studioScale = FindBox(page, string.Format(Loc.T("preset.scaleOf"), "Studio Display 27")), portableScale = FindBox(page, string.Format(Loc.T("preset.scaleOf"), "Portable 15.6"));
            Check(studioScale.Items.Count == DisplayPreset.ScalePercents.Length + 1 && studioScale.SelectedIndex == 0 && CardOf(studioScale).Description == string.Format(Loc.T("preset.scaleNow"), "150%"),
                "each display offers every scale, starting with leave as is, and says its scale now");
            Check(IsShown(CardOf(studioScale)) && !IsShown(CardOf(portableScale)), "\"only\" shows the scale of the display left on");
            Check(new[] { "preset.resolution", "preset.scale", "preset.scaleHint" }.All(key => FindAll<Label>(page).Any(l => l.Text == Loc.T(key) && IsShown(l))),
                "the resolutions and the scales each have their own title, and the scales a note");
            FindBox(page, Loc.T("preset.displays")).SelectedIndex = 2;
            Check(!IsShown(CardOf(studioScale)) && !FindAll<Label>(page).Any(l => l.Text == Loc.T("preset.scale") && IsShown(l)), "Duplicate shows no scale");
            FindBox(page, Loc.T("preset.displays")).SelectedIndex = 3; // only Studio Display 27
            studioScale.SelectedIndex = Array.IndexOf(DisplayPreset.ScalePercents, 300) + 1;
            FindBox(page, studioName).SelectedIndex = 0;
            ClickAndWait(page, Loc.T("preset.save"));
            Check(remote.Resolutions.Count == 1 && !remote.ResolutionOf("SAMPLE\\1").HasSize && remote.ResolutionOf("SAMPLE\\1").ScalePercent == 300
                && FindAll<SettingCard>(page).Any(c => c.Description != null && c.Description.Contains(string.Format(Loc.T("preset.only"), "Studio Display 27") + "  ·  300%")), "Save stores a scale without a resolution, and the row names it");
            remote.SetResolution("SAMPLE\\1", "Studio Display 27", new Size(1920, 1080));

            // Add: a new preset joins the list only when saved.
            ClickAndWait(page, Loc.T("preset.addButton"));
            Check(page.IsEditing && service.Presets.Count == 2, "Add opens an empty editor without adding anything yet");
            ClickAndWait(page, Loc.T("preset.cancel"));
            ClickAndWait(page, Loc.T("preset.addButton"));
            ClickAndWait(page, Loc.T("preset.save"));
            Check(service.Presets.Count == 3 && service.Presets[2].Name == string.Format(Loc.T("preset.newName"), 3) && FindAll<SettingCard>(page).Count == 4, "saving a new preset adds it to the list");
            service.Presets.RemoveAt(2);
        }

        var gone = new DisplayPreset { Name = "Old TV", Layout = PresetLayout.Only, OnlyMonitorId = "GONE\\1", OnlyMonitorName = "Old TV",
            Resolutions = { new PresetResolution { MonitorId = "GONE\\1", MonitorName = "Old TV", Width = 1366, Height = 768 } } };
        service.Presets.Add(gone);
        using (var mainForm = new MainForm(service, host))
        {
            mainForm.ShowPresetsPage();
            RenderForm(mainForm, "presets-list-disconnected");
            PresetsPage page = FindAll<PresetsPage>(mainForm).Single();
            ChooseFromMenu(page, gone, Loc.T("preset.edit"));
            ThemedComboBox goneBox = FindBox(page, string.Format(Loc.T("preset.resolutionOf"), "Old TV"));
            Check(FindBox(page, Loc.T("preset.displays")).Text == string.Format(Loc.T("preset.only"), "Old TV") && goneBox.Text == "1366 × 768" && IsShown(CardOf(goneBox)),
                "a preset for a display that isn't on keeps its display and resolution");
            FindBox(page, Loc.T("preset.displays")).SelectedIndex = 1;
            Check(IsShown(CardOf(goneBox)), "and shows that display's resolution with Extend too");
            RenderForm(mainForm, "presets-edit-extend");
        }
        service.Presets.Remove(gone);
    }

    static ThemedComboBox FindBox(Control root, string name)
    {
        return FindAll<ThemedComboBox>(root).Single(b => b.AccessibleName == name);
    }

    static SettingCard CardOf(Control control)
    {
        while (!(control is SettingCard)) control = control.Parent;
        return (SettingCard)control;
    }

    // Whether the control is set to be shown; Visible reads false for everything on a hidden form.
    static bool IsShown(Control control)
    {
        MethodInfo getState = typeof(Control).GetMethod("GetState", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(int) }, null);
        return (bool)getState.Invoke(control, new object[] { 0x2 });
    }

    // Runs a command from a preset row's More menu (built as the button builds it), then lets the page's rebuild run.
    static void ChooseFromMenu(PresetsPage page, DisplayPreset preset, string command)
    {
        using (ContextMenuStrip menu = CreateRowMenu(page, preset))
            menu.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == command).PerformClick();
        PumpFor(100);
    }

    static bool IsMenuCommandEnabled(PresetsPage page, DisplayPreset preset, string command)
    {
        using (ContextMenuStrip menu = CreateRowMenu(page, preset))
            return menu.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == command).Enabled;
    }

    // Shown far off-screen like the forms, then drawn; a menu has no window frame for PrintWindow to add.
    static void RenderMenu(ContextMenuStrip menu, string name)
    {
        menu.Show(new Point(OffScreenCoordinate, OffScreenCoordinate));
        PumpFor(50);
        using (var bitmap = new Bitmap(menu.Width, menu.Height))
        {
            menu.DrawToBitmap(bitmap, new Rectangle(0, 0, menu.Width, menu.Height));
            bitmap.Save(Path.Combine(OutputFolder, name + ".png"));
        }
        menu.Close();
    }

    static ContextMenuStrip CreateRowMenu(PresetsPage page, DisplayPreset preset)
    {
        return (ContextMenuStrip)typeof(PresetsPage).GetMethod("CreateRowMenu", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(page, new object[] { preset });
    }

    // Clicks the button with this text or accessible name, then lets the page's posted rebuild run. PerformClick does
    // nothing on a hidden window (RenderForm hides it again), so the click is raised directly.
    static void ClickAndWait(Control root, string name)
    {
        ThemedButton button = FindAll<ThemedButton>(root).First(b => b.Text == name || b.AccessibleName == name);
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(button, new object[] { EventArgs.Empty });
        PumpFor(100);
    }

    // Saves the rest of a long page, one screen at a time.
    static void RenderScrolled(MainForm form, string name)
    {
        StackPanel page = FindAll<StackPanel>(form).Last(p => p.Dock == DockStyle.Fill && p.Parent != null && p.Parent.Dock == DockStyle.Fill);
        int screen = 1;
        while (page.VerticalScroll.Visible && page.VerticalScroll.Value + page.ClientSize.Height < page.DisplayRectangle.Height)
        {
            page.AutoScrollPosition = new System.Drawing.Point(0, -page.AutoScrollPosition.Y + page.ClientSize.Height);
            screen++;
            RenderForm(form, name + "-" + screen);
            if (screen > 6) break;
        }
        page.AutoScrollPosition = System.Drawing.Point.Empty;
    }

    // 1: brightness, contrast and RGB. 2: brightness and RGB, no contrast. 3: nothing controllable.
    static List<MonitorInfo> SampleMonitors()
    {
        var monitors = new List<MonitorInfo>
        {
            new MonitorInfo { Id = "SAMPLE\\1", Name = "Studio Display 27", IsPrimary = true, Bounds = new Rectangle(0, 0, 3840, 2160), ScalePercent = 150, RefreshRate = 144, Backend = MonitorBackend.DdcCi, Brightness = new FeatureRange(20, 100), Contrast = new FeatureRange(45, 100) },
            new MonitorInfo { Id = "SAMPLE\\2", Name = "Portable 15.6", Bounds = new Rectangle(-1920, 0, 1920, 1080), ScalePercent = 100, RefreshRate = 60, Backend = MonitorBackend.DdcCi, Brightness = new FeatureRange(60, 100) },
            new MonitorInfo { Id = "SAMPLE\\3", Name = "Generic PnP Monitor", Bounds = new Rectangle(3840, 0, 2560, 1440), ScalePercent = 125, RefreshRate = 60, Backend = MonitorBackend.None }
        };
        monitors[0].Resolutions = new List<Size> { new Size(3840, 2160), new Size(2560, 1440), new Size(1920, 1080) };
        monitors[1].Resolutions = new List<Size> { new Size(1920, 1080), new Size(1280, 720) };
        int[][] gains = { new[] { 45, 50, 50 }, new[] { 50, 50, 43 } };
        for (int monitor = 0; monitor < 2; monitor++)
            for (int channel = 0; channel < 3; channel++)
                monitors[monitor].SetFeature(MonitorInfo.ColorFeatures[channel], new FeatureRange(gains[monitor][channel], 100));
        return monitors;
    }

    static void PumpFor(int milliseconds)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (waited.ElapsedMilliseconds < milliseconds)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
    }

    static void RaiseMonitorsChanged(MonitorService service)
    {
        var handler = (Action)typeof(MonitorService).GetField("MonitorsChanged", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(service);
        if (handler != null) handler();
    }

    static void SetMonitors(MonitorService service, IList<MonitorInfo> monitors)
    {
        typeof(MonitorService).GetProperty("Monitors").SetValue(service, monitors);
        typeof(MonitorService).GetProperty("HasLoaded").SetValue(service, true);
    }

    static bool Throws<T>(Action action) where T : Exception
    {
        try
        {
            action();
            return false;
        }
        catch (T)
        {
            return true;
        }
    }

    static List<T> FindAll<T>(Control root) where T : Control
    {
        var found = new List<T>();
        foreach (Control child in root.Controls)
        {
            var match = child as T;
            if (match != null) found.Add(match);
            found.AddRange(FindAll<T>(child));
        }
        return found;
    }

    // The tray panel is shown inside a menu; for the picture it sits in a plain borderless window of its size.
    static void RenderPanel(TrayPanel panel, string name)
    {
        using (var form = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, AutoScaleMode = AutoScaleMode.None, ClientSize = panel.Size })
        {
            form.Controls.Add(panel);
            RenderForm(form, name);
            form.Controls.Remove(panel);
        }
    }

    // For a frameless window far off-screen in the dark theme, PrintWindow leaves some child windows pure black, while
    // DrawToBitmap misses native drop-downs; pure black is in neither theme's palette, so its holes are filled from the drawing.
    static void RenderDrawn(Form form, string name)
    {
        RenderForm(form, name);
        string path = Path.Combine(OutputFolder, name + ".png");
        Bitmap printed;
        using (var saved = new Bitmap(path)) printed = new Bitmap(saved);
        using (printed)
        using (var drawn = new Bitmap(form.Width, form.Height))
        {
            form.DrawToBitmap(drawn, new Rectangle(0, 0, form.Width, form.Height));
            int black = Color.Black.ToArgb();
            for (int y = 0; y < printed.Height; y++)
                for (int x = 0; x < printed.Width; x++)
                    if (printed.GetPixel(x, y).ToArgb() == black) printed.SetPixel(x, y, drawn.GetPixel(x, y));
            printed.Save(path);
        }
    }

    static void RenderForm(Form form, string name)
    {
        // Child controls only paint once the window is shown, so it is shown far off-screen without activation.
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(OffScreenCoordinate, OffScreenCoordinate);
        form.CreateControl();
        ShowWindow(form.Handle, ShowNoActivate);
        Application.DoEvents();
        form.PerformLayout();
        form.Refresh();
        // PrintWindow reads what DWM has composed (including the themed title bar), so wait for it to catch up with the paint.
        DwmFlush();
        DwmFlush();
        using (var bitmap = new Bitmap(form.Width, form.Height))
        {
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                IntPtr deviceContext = graphics.GetHdc();
                bool printed = PrintWindow(form.Handle, deviceContext, PrintWindowRenderFullContent);
                graphics.ReleaseHdc(deviceContext);
                if (!printed || IsBlank(bitmap)) form.DrawToBitmap(bitmap, new Rectangle(0, 0, form.Width, form.Height));
            }
            bitmap.Save(Path.Combine(OutputFolder, name + ".png"));
        }
        ShowWindow(form.Handle, HideWindow);
    }

    // Samples the middle row; a window DWM hasn't composed yet comes back solid black.
    static bool IsBlank(Bitmap bitmap)
    {
        int y = bitmap.Height / 2;
        // From inside the edges: a frameless window draws its own outline there.
        for (int x = 2; x < bitmap.Width - 2; x += 7)
            if (bitmap.GetPixel(x, y).ToArgb() != Color.Black.ToArgb()) return false;
        return true;
    }

    static void SaveEnlarged(Bitmap icon, string name)
    {
        using (var enlarged = new Bitmap(icon.Width * 8, icon.Height * 8))
        using (Graphics graphics = Graphics.FromImage(enlarged))
        {
            graphics.Clear(Color.DimGray);
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.DrawImage(icon, 0, 0, enlarged.Width, enlarged.Height);
            enlarged.Save(Path.Combine(OutputFolder, name + ".png"));
        }
    }
}
