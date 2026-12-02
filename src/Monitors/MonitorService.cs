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
        lock (gate)
        {
            refreshRequested = true;
            EnsureWorker();
            Monitor.Pulse(gate);
        }
    }

    // Set by the owner from the saved settings; null means no sync / no luminance estimates.
    public SyncProfile Sync { get; set; }
    public Luminance Luminance { get; set; }

    public event Action SettingsChanged;

    // Called after Sync or Luminance was edited, so menus and panels can update and the settings can be saved.
    public void NotifySettingsChanged()
    {
        if (SettingsChanged != null) SettingsChanged();
    }

    // Saves every monitor's current level of the feature as one sync match point; the first point switches sync on.
    // Returns how many points the feature now has, or 0 when fewer than two monitors support it.
    public int SaveMatchPoint(MonitorFeature feature)
    {
        List<MonitorInfo> monitors = Monitors.Where(m => m.GetFeature(feature) != null).ToList();
        if (Sync == null || monitors.Count < 2) return 0;
        bool first = Sync.GetPoints(feature).Count == 0;
        Sync.AddPoint(feature, monitors.ToDictionary(m => m.Id, m => m.GetFeature(feature).Current));
        if (first) Sync.SetEnabled(feature, true);
        NotifySettingsChanged();
        return Sync.GetPoints(feature).Count;
    }

    public double? EstimateNits(string id, int level)
    {
        MonitorInfo monitor = Monitors.FirstOrDefault(m => m.Id == id);
        return monitor == null || Luminance == null ? null : Luminance.EstimateNits(monitor, level);
    }

    // Sets one monitor and, when sync is on for the feature, moves the matched monitors with it.
    public void Set(string id, MonitorFeature feature, int value)
    {
        SetWithoutSync(id, feature, value);
        if (Sync == null) return;
        foreach (KeyValuePair<string, int> target in Sync.TargetsFor(feature, id, value, Monitors))
        {
            // Several source levels can map to the same target level; skip the needless DDC/CI write.
            if (Monitors.First(m => m.Id == target.Key).GetFeature(feature).Current == target.Value) continue;
            SetWithoutSync(target.Key, feature, target.Value);
        }
    }

    // Applies the value to the cached snapshot and tells every view at once; the hardware write follows on the worker.
    // Used directly while calibrating sync, where each monitor must move on its own.
    public void SetWithoutSync(string id, MonitorFeature feature, int value)
    {
        MonitorInfo monitor = Monitors.FirstOrDefault(m => m.Id == id);
        FeatureRange range = monitor == null ? null : monitor.GetFeature(feature);
        if (range == null) throw new InvalidOperationException(id + " cannot change " + feature);
        if (value < 0 || value > range.Maximum) throw new ArgumentOutOfRangeException("value", value, "0 to " + range.Maximum);

        range.Current = value;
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
            Tuple<string, MonitorFeature> key = null;
            int value = 0;
            lock (gate)
            {
                while (!stopping && !refreshRequested && pendingWrites.Count == 0) Monitor.Wait(gate);
                if (stopping) break;
                if (refreshRequested)
                {
                    refresh = true;
                    refreshRequested = false;
                }
                else
                {
                    pendingWrites.TryTake(out key, out value);
                }
            }

            if (refresh) RunRefresh();
            else RunWrite(key.Item1, key.Item2, value);
        }
        ReleaseHandles();
    }

    void RunRefresh()
    {
        List<MonitorInfo> monitors;
        try
        {
            monitors = ReadMonitors();
        }
        catch (Exception error)
        {
            // An unexpected Win32/WMI failure must not kill the worker; show what was found before.
            Post(delegate { throw new InvalidOperationException("Reading monitors failed", error); });
            return;
        }
        Post(delegate
        {
            Monitors = monitors;
            HasLoaded = true;
            if (MonitorsChanged != null) MonitorsChanged();
        });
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
                    Edid = index < devices.Count ? EdidInfo.ReadFor(id) : null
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

    void Post(SendOrPostCallback action)
    {
        uiContext.Post(action, null);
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
