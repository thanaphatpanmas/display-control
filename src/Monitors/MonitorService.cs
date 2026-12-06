using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

// Reads and controls every connected monitor. All hardware access runs on one worker thread, because DDC/CI calls
// block for tens of milliseconds and must not overlap; results and events are posted back to the UI thread.
class MonitorService : IDisposable
{
    // MCCS VCP codes: luminance, contrast, and the red/green/blue video gains.
    static readonly Dictionary<MonitorFeature, byte> VcpCodes = new Dictionary<MonitorFeature, byte>
    {
        { MonitorFeature.Brightness, 0x10 },
        { MonitorFeature.Contrast, 0x12 },
        { MonitorFeature.RedGain, 0x16 },
        { MonitorFeature.GreenGain, 0x18 },
        { MonitorFeature.BlueGain, 0x1A }
    };
    const int StopTimeoutMilliseconds = 2000;
    // Displays that were just switched on or changed resolution may not answer DDC/CI at once.
    const int SettleMilliseconds = 2000;

    class Control
    {
        public MonitorBackend Backend;
        public IntPtr PhysicalHandle;
        public string WmiInstance;
        public Dictionary<MonitorFeature, int> Maximums = new Dictionary<MonitorFeature, int>();
    }

    readonly SynchronizationContext uiContext;
    readonly object gate = new object();
    readonly LatestValueQueue<Tuple<string, MonitorFeature>> pendingWrites = new LatestValueQueue<Tuple<string, MonitorFeature>>();
    Thread worker;
    bool refreshRequested;
    bool refreshInProgress;
    DisplayPreset pendingPreset;
    DisplayPreset lastAppliedPreset;
    bool stopping;

    // Worker thread only.
    Dictionary<string, Control> controls = new Dictionary<string, Control>();
    readonly List<IntPtr> physicalHandles = new List<IntPtr>();

    // UI thread only.
    public IList<MonitorInfo> Monitors { get; private set; }
    public bool HasLoaded { get; private set; }

    public event Action MonitorsChanged;
    public event Action<string, MonitorFeature, int> ValueChanged;
    public event Action<string, MonitorFeature, string> WriteFailed;

    public MonitorService()
    {
        uiContext = SynchronizationContext.Current ?? new SynchronizationContext();
        Monitors = new List<MonitorInfo>();
    }

    public void Refresh()
    {
        RequestRefresh(false);
    }

    // A tray opening can use readings already on their way.
    public void RefreshIfIdle()
    {
        RequestRefresh(true);
    }

    void RequestRefresh(bool onlyWhenIdle)
    {
        lock (gate)
        {
            if (stopping || (onlyWhenIdle && (refreshRequested || refreshInProgress || pendingPreset != null))) return;
            refreshRequested = true;
            EnsureWorker();
            Monitor.Pulse(gate);
        }
    }

    // Set by the owner from the saved settings; null means no sync / no luminance estimates / nothing locked.
    public SyncProfile Sync { get; set; }
    public Luminance Luminance { get; set; }
    public FeatureLocks Locks { get; set; }

    // The sliders the Overview page and the tray panel show for each display; brightness when the owner sets none.
    public HashSet<MonitorFeature> OverviewFeatures { get; set; }

    public bool IsShownInOverview(MonitorFeature feature)
    {
        return OverviewFeatures == null ? feature == MonitorFeature.Brightness : OverviewFeatures.Contains(feature);
    }

    // Monitor id -> the brightness to go back to, for monitors whose light was switched off (brightness 0).
    // Kept in the settings so the level survives a restart; null means the light switch is not offered.
    public Dictionary<string, int> LightsOff { get; set; }

    public bool IsLightOn(string id)
    {
        return LightsOff == null || !LightsOff.ContainsKey(id);
    }

    // Off: remembers the brightness and sets it to 0. On: puts the remembered brightness back. Only this monitor moves,
    // even with sync on. A locked brightness can still be switched off: the lock keeps the level the light returns to.
    public void SetLight(string id, bool on)
    {
        MonitorInfo monitor = Monitors.FirstOrDefault(m => m.Id == id);
        if (LightsOff == null || monitor == null || monitor.Brightness == null || on == IsLightOn(id)) return;
        if (on)
        {
            int level = LightsOff[id];
            LightsOff.Remove(id);
            // A light switched off while already at 0 has nothing to go back to; half brightness is visible but not glaring.
            Write(id, MonitorFeature.Brightness, level > 0 ? Math.Min(level, monitor.Brightness.Maximum) : monitor.Brightness.Maximum / 2);
        }
        else
        {
            LightsOff[id] = monitor.Brightness.Current;
            Write(id, MonitorFeature.Brightness, 0);
        }
        NotifySettingsChanged();
    }

    // The shortcut: if any light is on, all go off; otherwise all come back.
    public void ToggleAllLights()
    {
        List<MonitorInfo> monitors = Monitors.Where(m => m.Brightness != null).ToList();
        bool turnOn = monitors.All(m => !IsLightOn(m.Id));
        foreach (MonitorInfo monitor in monitors) SetLight(monitor.Id, turnOn);
    }

    // Named sets of display changes, shown in the tray panel and on the Presets page; null means none are offered.
    public List<DisplayPreset> Presets { get; set; }

    // Raised on the UI thread once a preset has been applied, with null or what Windows refused.
    public event Action<DisplayPreset, string> PresetApplied;

    // The displays and resolutions first, on the worker and followed by a refresh because the set of displays changes; then
    // the lights of the displays that are on. The lights are set even when Windows refused the arrangement. A preset asked
    // for while another one is waiting replaces it.
    public void ApplyPreset(DisplayPreset preset)
    {
        lastAppliedPreset = preset;
        if (preset.Layout == PresetLayout.Keep && !preset.ChangesResolution)
        {
            FinishPreset(preset, null);
            return;
        }
        lock (gate)
        {
            pendingPreset = preset.Clone();
            EnsureWorker();
            Monitor.Pulse(gate);
        }
    }

    // The preset the displays match now: the one applied last while it still matches (several can), otherwise the first
    // that does; null when none does.
    public DisplayPreset ActivePreset
    {
        get
        {
            if (Presets == null) return null;
            List<DisplayPreset> matching = Presets.Where(p => p.IsInUse(Monitors, IsLightOn)).ToList();
            return matching.Contains(lastAppliedPreset) ? lastAppliedPreset : matching.FirstOrDefault();
        }
    }

    void FinishPreset(DisplayPreset preset, string error)
    {
        if (preset.Light != PresetLight.Keep)
            foreach (MonitorInfo monitor in Monitors.Where(m => m.Brightness != null).ToList()) SetLight(monitor.Id, preset.Light == PresetLight.On);
        if (PresetApplied != null) PresetApplied(preset, error);
    }

    public event Action SettingsChanged;

    // Called after Sync, Luminance or Locks was edited, so menus and panels can update and the settings can be saved.
    public void NotifySettingsChanged()
    {
        if (SettingsChanged != null) SettingsChanged();
    }

    public bool IsLocked(string id, MonitorFeature feature)
    {
        return Locks != null && Locks.IsLocked(id, feature);
    }

    // Saves every monitor's current brightness as one sync match point; the first point switches sync on.
    // Returns how many points there are now, or 0 when fewer than two monitors have brightness control.
    public int SaveMatchPoint()
    {
        List<MonitorInfo> monitors = Monitors.Where(m => m.Brightness != null).ToList();
        if (Sync == null || monitors.Count < 2) return 0;
        bool first = Sync.Points.Count == 0;
        Sync.AddPoint(monitors.ToDictionary(m => m.Id, m => m.Brightness.Current));
        if (first) Sync.IsEnabled = true;
        NotifySettingsChanged();
        return Sync.Points.Count;
    }

    public double? EstimateNits(string id, int level)
    {
        MonitorInfo monitor = Monitors.FirstOrDefault(m => m.Id == id);
        return monitor == null || Luminance == null ? null : Luminance.EstimateNits(monitor, level);
    }

    // Sets one monitor and, for brightness with sync on, moves the matched monitors with it. Locked monitors and
    // monitors whose light is off stay put.
    public void Set(string id, MonitorFeature feature, int value)
    {
        SetWithoutSync(id, feature, value);
        if (Sync == null || feature != MonitorFeature.Brightness || IsLocked(id, feature)) return;
        foreach (KeyValuePair<string, int> target in Sync.TargetsFor(id, value, Monitors))
        {
            // Several source levels can map to the same target level; skip the needless DDC/CI write.
            if (IsLocked(target.Key, feature) || !IsLightOn(target.Key) || Monitors.First(m => m.Id == target.Key).Brightness.Current == target.Value) continue;
            SetWithoutSync(target.Key, feature, target.Value);
        }
    }

    // Applies the value to the cached snapshot and tells every view at once; the hardware write follows on the worker.
    // Used directly while calibrating sync, where each monitor must move on its own. A locked setting is left as it is.
    public void SetWithoutSync(string id, MonitorFeature feature, int value)
    {
        MonitorInfo monitor = Monitors.FirstOrDefault(m => m.Id == id);
        FeatureRange range = monitor == null ? null : monitor.GetFeature(feature);
        if (range == null) throw new InvalidOperationException(id + " cannot change " + feature);
        if (value < 0 || value > range.Maximum) throw new ArgumentOutOfRangeException("value", value, "0 to " + range.Maximum);
        if (IsLocked(id, feature)) return;
        // Raising the brightness by hand switches the light back on; the remembered level is no longer wanted.
        bool lightCameOn = feature == MonitorFeature.Brightness && value > 0 && !IsLightOn(id);
        if (lightCameOn) LightsOff.Remove(id);
        Write(id, feature, value);
        if (lightCameOn) NotifySettingsChanged();
    }

    // The value must be valid for the monitor.
    void Write(string id, MonitorFeature feature, int value)
    {
        Monitors.First(m => m.Id == id).GetFeature(feature).Current = value;
        lock (gate)
        {
            pendingWrites.Put(Tuple.Create(id, feature), value);
            EnsureWorker();
            Monitor.Pulse(gate);
        }
        if (ValueChanged != null) ValueChanged(id, feature, value);
    }

    public void Dispose()
    {
        Thread running;
        lock (gate)
        {
            stopping = true;
            running = worker;
            Monitor.Pulse(gate);
        }
        if (running != null) running.Join(StopTimeoutMilliseconds);
    }

    void EnsureWorker()
    {
        if (worker != null || stopping) return;
        worker = new Thread(WorkerLoop) { IsBackground = true, Name = "Monitor control" };
        worker.Start();
    }

    void WorkerLoop()
    {
        while (true)
        {
            bool refresh = false;
            DisplayPreset preset = null;
            Tuple<string, MonitorFeature> key = null;
            int value = 0;
            lock (gate)
            {
                while (!stopping && !refreshRequested && pendingPreset == null && pendingWrites.Count == 0) Monitor.Wait(gate);
                if (stopping) break;
                if (pendingPreset != null)
                {
                    // The preset ends with a refresh of its own.
                    preset = pendingPreset;
                    pendingPreset = null;
                    refreshRequested = false;
                }
                else if (refreshRequested)
                {
                    refresh = true;
                    refreshRequested = false;
                }
                else
                {
                    pendingWrites.TryTake(out key, out value);
                }
                refreshInProgress = refresh || preset != null;
            }

            if (!refresh && preset == null)
            {
                RunWrite(key.Item1, key.Item2, value);
                continue;
            }
            try
            {
                if (preset != null) RunPreset(preset);
                else RunRefresh(null);
            }
            finally
            {
                lock (gate) refreshInProgress = false;
            }
        }
        ReleaseHandles();
    }

    void RunPreset(DisplayPreset preset)
    {
        string error = null;
        try
        {
            DisplayLayout.Apply(preset);
            Thread.Sleep(SettleMilliseconds);
        }
        catch (Exception failure)
        {
            error = failure.Message;
        }
        RunRefresh(delegate { FinishPreset(preset, error); });
    }

    // afterwards runs on the UI thread once the new monitors are in place (or reading them failed).
    void RunRefresh(Action afterwards)
    {
        List<MonitorInfo> monitors;
        try
        {
            monitors = ReadMonitors();
        }
        catch (Exception error)
        {
            // An unexpected Win32/WMI failure must not kill the worker; show what was found before.
            Post(delegate
            {
                if (afterwards != null) afterwards();
                throw new InvalidOperationException("Reading monitors failed", error);
            });
            return;
        }
        Post(delegate
        {
            PublishMonitors(monitors);
            if (afterwards != null) afterwards();
        });
    }

    internal void PublishMonitors(IList<MonitorInfo> monitors)
    {
        if (HasLoaded && Monitors.Count == monitors.Count)
        {
            int index = 0;
            while (index < monitors.Count && Monitors[index].HasSameReadings(monitors[index])) index++;
            if (index == monitors.Count) return;
        }
        Monitors = monitors;
        HasLoaded = true;
        if (MonitorsChanged != null) MonitorsChanged();
    }

    void RunWrite(string id, MonitorFeature feature, int value)
    {
        string error = null;
        Control control;
        int maximum;
        if (!controls.TryGetValue(id, out control) || !control.Maximums.TryGetValue(feature, out maximum)) error = "not available";
        else if (value < 0 || value > maximum) error = "out of range";
        else
        {
            try
            {
                if (control.Backend == MonitorBackend.DdcCi)
                {
                    if (!NativeMethods.SetVCPFeature(control.PhysicalHandle, VcpCodes[feature], (uint)value))
                        error = "the monitor did not accept the change (DDC/CI)";
                }
                else
                {
                    WmiMonitors.SetBrightness(control.WmiInstance, value);
                }
            }
            catch (Exception failure)
            {
                error = failure.Message;
            }
        }
        if (error != null) Post(delegate { if (WriteFailed != null) WriteFailed(id, feature, error); });
    }

    List<MonitorInfo> ReadMonitors()
    {
        ReleaseHandles();
        controls = new Dictionary<string, Control>();

        var wmiById = new Dictionary<string, WmiMonitors.Entry>();
        foreach (WmiMonitors.Entry entry in WmiMonitors.Read())
            wmiById[MonitorIds.FromWmiInstance(entry.InstanceName)] = entry;

        var monitors = new List<MonitorInfo>();
        foreach (IntPtr monitorHandle in EnumerateMonitorHandles())
        {
            var info = new NativeMethods.MonitorInfoEx { Size = Marshal.SizeOf(typeof(NativeMethods.MonitorInfoEx)) };
            if (!NativeMethods.GetMonitorInfo(monitorHandle, ref info)) continue;

            List<NativeMethods.DisplayDevice> devices = ActiveMonitorDevices(info.DeviceName);
            NativeMethods.PhysicalMonitor[] physical = PhysicalMonitors(monitorHandle);
            physicalHandles.AddRange(physical.Select(p => p.Handle));
            var mode = new NativeMethods.DevMode { Size = (short)Marshal.SizeOf(typeof(NativeMethods.DevMode)) };
            bool hasMode = NativeMethods.EnumDisplaySettings(info.DeviceName, NativeMethods.EnumCurrentSettings, ref mode);
            List<Size> resolutions = DisplayLayout.ReadResolutions(info.DeviceName);

            // Mirrored outputs share one HMONITOR; devices and physical monitors come in the same order.
            int count = Math.Max(devices.Count, physical.Length);
            for (int index = 0; index < count; index++)
            {
                string id = index < devices.Count ? MonitorIds.FromInterfaceName(devices[index].DeviceId) : null;
                if (id == null) id = info.DeviceName + "#" + index;
                WmiMonitors.Entry wmi;
                wmiById.TryGetValue(id, out wmi);

                var monitor = new MonitorInfo
                {
                    Id = id,
                    Name = FirstNonEmpty(wmi == null ? null : wmi.FriendlyName, index < devices.Count ? devices[index].DeviceString : null, index < physical.Length ? physical[index].Description : null, "Display " + (monitors.Count + 1)),
                    IsPrimary = (info.Flags & NativeMethods.MonitorInfoPrimary) != 0,
                    Bounds = Rectangle.FromLTRB(info.Monitor.Left, info.Monitor.Top, info.Monitor.Right, info.Monitor.Bottom),
                    ScalePercent = ScalePercentOf(monitorHandle),
                    RefreshRate = hasMode ? mode.DisplayFrequency : 0,
                    RotationDegrees = hasMode ? mode.DisplayOrientation * 90 : 0,
                    Edid = index < devices.Count ? EdidInfo.ReadFor(id) : null,
                    Resolutions = resolutions
                };
                if (index < physical.Length) AttachDdcCi(monitor, physical[index].Handle);
                if (monitor.Backend == MonitorBackend.None && wmi != null && wmi.Brightness.HasValue) AttachWmi(monitor, wmi);
                monitors.Add(monitor);
            }
        }
        return monitors;
    }

    void AttachDdcCi(MonitorInfo monitor, IntPtr handle)
    {
        var control = new Control { Backend = MonitorBackend.DdcCi, PhysicalHandle = handle };
        foreach (MonitorFeature feature in MonitorInfo.AllFeatures)
        {
            int codeType;
            uint current, maximum;
            if (!NativeMethods.GetVCPFeatureAndVCPFeatureReply(handle, VcpCodes[feature], out codeType, out current, out maximum) || maximum == 0) continue;
            monitor.SetFeature(feature, new FeatureRange((int)Math.Min(current, maximum), (int)maximum));
            control.Maximums[feature] = (int)maximum;
        }
        if (control.Maximums.Count == 0) return;
        monitor.Backend = MonitorBackend.DdcCi;
        controls[monitor.Id] = control;
    }

    void AttachWmi(MonitorInfo monitor, WmiMonitors.Entry wmi)
    {
        monitor.Backend = MonitorBackend.Wmi;
        monitor.Brightness = new FeatureRange(wmi.Brightness.Value, WmiMonitors.BrightnessMaximum);
        var control = new Control { Backend = MonitorBackend.Wmi, WmiInstance = wmi.InstanceName };
        control.Maximums[MonitorFeature.Brightness] = WmiMonitors.BrightnessMaximum;
        controls[monitor.Id] = control;
    }

    void ReleaseHandles()
    {
        foreach (IntPtr handle in physicalHandles) NativeMethods.DestroyPhysicalMonitor(handle);
        physicalHandles.Clear();
    }

    // A result that arrives after Dispose is dropped: the app is exiting and the tray icon and windows are already gone
    // (setting the icon of a disposed NotifyIcon crashed while the installer closed the app).
    void Post(SendOrPostCallback action)
    {
        uiContext.Post(delegate(object state)
        {
            bool isStopping;
            lock (gate) isStopping = stopping;
            if (!isStopping) action(state);
        }, null);
    }

    static List<IntPtr> EnumerateMonitorHandles()
    {
        var handles = new List<IntPtr>();
        NativeMethods.MonitorEnumCallback callback = delegate(IntPtr handle, IntPtr deviceContext, IntPtr clip, IntPtr parameter)
        {
            handles.Add(handle);
            return true;
        };
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        return handles;
    }

    static List<NativeMethods.DisplayDevice> ActiveMonitorDevices(string adapterName)
    {
        var devices = new List<NativeMethods.DisplayDevice>();
        for (int index = 0; ; index++)
        {
            var device = new NativeMethods.DisplayDevice { Size = Marshal.SizeOf(typeof(NativeMethods.DisplayDevice)) };
            if (!NativeMethods.EnumDisplayDevices(adapterName, index, ref device, NativeMethods.EnumDisplayDevicesInterfaceName)) break;
            if ((device.StateFlags & NativeMethods.DisplayDeviceActive) != 0) devices.Add(device);
        }
        return devices;
    }

    static NativeMethods.PhysicalMonitor[] PhysicalMonitors(IntPtr monitorHandle)
    {
        uint count;
        if (!NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(monitorHandle, out count) || count == 0) return new NativeMethods.PhysicalMonitor[0];
        var monitors = new NativeMethods.PhysicalMonitor[count];
        return NativeMethods.GetPhysicalMonitorsFromHMONITOR(monitorHandle, count, monitors) ? monitors : new NativeMethods.PhysicalMonitor[0];
    }

    static int ScalePercentOf(IntPtr monitorHandle)
    {
        uint dpiX, dpiY;
        if (NativeMethods.GetDpiForMonitor(monitorHandle, NativeMethods.MonitorDpiEffective, out dpiX, out dpiY) != 0) return 100;
        return (int)Math.Round(dpiX * 100 / 96.0);
    }

    static string FirstNonEmpty(params string[] values)
    {
        return values.First(value => !string.IsNullOrWhiteSpace(value)).Trim();
    }
}
