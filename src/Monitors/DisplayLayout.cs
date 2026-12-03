using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;

// Switches which displays are on (extend, duplicate, only one) and the resolution, through Windows' display
// configuration. Windows keeps each arrangement in its own database, so going back to "extend" brings back the
// positions and resolutions the displays had there. Called on the MonitorService worker thread only.
static class DisplayLayout
{
    const int QueryAttempts = 3;

    // Distinct resolutions the display behind a GDI device name (\\.\DISPLAY1) offers, largest first.
    public static List<Size> ReadResolutions(string gdiDeviceName)
    {
        var sizes = new HashSet<Size>();
        var mode = new NativeMethods.DevMode { Size = (short)Marshal.SizeOf(typeof(NativeMethods.DevMode)) };
        for (int index = 0; NativeMethods.EnumDisplaySettings(gdiDeviceName, index, ref mode); index++)
            if (mode.PixelsWidth > 0 && mode.PixelsHeight > 0) sizes.Add(new Size(mode.PixelsWidth, mode.PixelsHeight));
        return sizes.OrderByDescending(s => s.Width * s.Height).ThenByDescending(s => s.Width).ToList();
    }

    // Ids (as MonitorIds makes them) of every display connected now, switched on or not.
    public static List<string> ConnectedMonitorIds()
    {
        return QueryPaths(NativeMethods.QdcAllPaths).Where(p => p.TargetInfo.TargetAvailable != 0)
            .Select(p => MonitorIdOf(p.TargetInfo)).Where(id => id != null).Distinct().ToList();
    }

    // Throws Win32Exception or InvalidOperationException when Windows refuses the change.
    public static void Apply(DisplayPreset preset)
    {
        switch (preset.Layout)
        {
            case PresetLayout.Extend:
                Check(NativeMethods.SetDisplayConfig(0, null, 0, null, NativeMethods.SdcApply | NativeMethods.SdcTopologyExtend));
                break;
            case PresetLayout.Duplicate:
                Check(NativeMethods.SetDisplayConfig(0, null, 0, null, NativeMethods.SdcApply | NativeMethods.SdcTopologyClone));
                break;
            case PresetLayout.Only:
                ShowOnly(preset.OnlyMonitorId);
                break;
        }
        SetResolutions(preset);
    }

    // Every display gets its resolution even when another one fails; the first failure is reported. A display that isn't
    // on is skipped, unless it is the one an "only" preset switched on.
    static void SetResolutions(DisplayPreset preset)
    {
        Exception firstError = null;
        foreach (PresetResolution resolution in preset.ResolutionsToApply())
        {
            try
            {
                SetResolution(resolution.MonitorId, resolution.Width, resolution.Height, preset.Layout == PresetLayout.Only);
            }
            catch (Win32Exception ex)
            {
                if (firstError == null) firstError = ex;
            }
            catch (InvalidOperationException ex)
            {
                if (firstError == null) firstError = ex;
            }
        }
        if (firstError != null) throw firstError;
    }

    // One path, to the chosen display, with the modes left for Windows to fill in: first from what it remembers for
    // that display alone, otherwise its own choice, which it then remembers.
    static void ShowOnly(string monitorId)
    {
        NativeMethods.DisplayConfigPathInfo[] candidates = QueryPaths(NativeMethods.QdcAllPaths)
            .Where(p => p.TargetInfo.TargetAvailable != 0 && string.Equals(MonitorIdOf(p.TargetInfo), monitorId, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (candidates.Length == 0) throw new InvalidOperationException("the display is not connected");
        NativeMethods.DisplayConfigPathInfo path = candidates.FirstOrDefault(p => (p.Flags & NativeMethods.DisplayConfigPathActive) != 0);
        if ((path.Flags & NativeMethods.DisplayConfigPathActive) == 0) path = candidates[0];
        path.Flags = NativeMethods.DisplayConfigPathActive;
        path.SourceInfo.ModeInfoIndex = NativeMethods.DisplayConfigPathModeIndexInvalid;
        path.TargetInfo.ModeInfoIndex = NativeMethods.DisplayConfigPathModeIndexInvalid;
        var paths = new[] { path };

        int result = NativeMethods.SetDisplayConfig(1, paths, 0, null, NativeMethods.SdcApply | NativeMethods.SdcTopologySupplied | NativeMethods.SdcAllowPathOrderChanges);
        if (result == 0) return;
        Check(NativeMethods.SetDisplayConfig(1, paths, 0, null, NativeMethods.SdcApply | NativeMethods.SdcUseSuppliedDisplayConfig | NativeMethods.SdcAllowChanges | NativeMethods.SdcSaveToDatabase));
    }

    // Saved in the registry for the current arrangement only, so the other arrangements keep their resolutions.
    static void SetResolution(string monitorId, int width, int height, bool mustBeOn)
    {
        string gdiName = QueryPaths(NativeMethods.QdcOnlyActivePaths).Where(p => DisplayPreset.IsSameMonitor(MonitorIdOf(p.TargetInfo), monitorId))
            .Select(p => GdiNameOf(p.SourceInfo)).FirstOrDefault(name => name != null);
        if (gdiName == null)
        {
            if (mustBeOn) throw new InvalidOperationException("the display did not switch on");
            return;
        }

        var mode = new NativeMethods.DevMode { Size = (short)Marshal.SizeOf(typeof(NativeMethods.DevMode)) };
        var best = new NativeMethods.DevMode();
        bool found = false;
        for (int index = 0; NativeMethods.EnumDisplaySettings(gdiName, index, ref mode); index++)
        {
            if (mode.PixelsWidth != width || mode.PixelsHeight != height || (found && mode.DisplayFrequency <= best.DisplayFrequency)) continue;
            best = mode;
            found = true;
        }
        if (!found) throw new InvalidOperationException(width + " × " + height + " is not offered by the display");
        best.Fields = NativeMethods.DmPixelsWidth | NativeMethods.DmPixelsHeight | NativeMethods.DmDisplayFrequency;
        int result = NativeMethods.ChangeDisplaySettingsEx(gdiName, ref best, IntPtr.Zero, NativeMethods.CdsUpdateRegistry, IntPtr.Zero);
        if (result != NativeMethods.DisplayChangeSuccessful) throw new InvalidOperationException("Windows did not change the resolution (" + result + ")");
    }

    // The configuration can change between asking for the sizes and reading it; then the buffers are too small.
    static NativeMethods.DisplayConfigPathInfo[] QueryPaths(uint flags)
    {
        for (int attempt = 1; ; attempt++)
        {
            uint pathCount, modeCount;
            Check(NativeMethods.GetDisplayConfigBufferSizes(flags, out pathCount, out modeCount));
            var paths = new NativeMethods.DisplayConfigPathInfo[pathCount];
            var modes = new NativeMethods.DisplayConfigModeInfo[modeCount];
            int result = NativeMethods.QueryDisplayConfig(flags, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
            if (result == NativeMethods.ErrorInsufficientBuffer && attempt < QueryAttempts) continue;
            Check(result);
            Array.Resize(ref paths, (int)pathCount);
            return paths;
        }
    }

    static string MonitorIdOf(NativeMethods.DisplayConfigPathTargetInfo target)
    {
        var request = new NativeMethods.DisplayConfigTargetDeviceName();
        request.Header.Type = NativeMethods.DisplayConfigGetTargetName;
        request.Header.Size = Marshal.SizeOf(typeof(NativeMethods.DisplayConfigTargetDeviceName));
        request.Header.AdapterId = target.AdapterId;
        request.Header.Id = target.Id;
        if (NativeMethods.DisplayConfigGetDeviceInfo(ref request) != 0 || string.IsNullOrEmpty(request.MonitorDevicePath)) return null;
        return MonitorIds.FromInterfaceName(request.MonitorDevicePath);
    }

    static string GdiNameOf(NativeMethods.DisplayConfigPathSourceInfo source)
    {
        var request = new NativeMethods.DisplayConfigSourceDeviceName();
        request.Header.Type = NativeMethods.DisplayConfigGetSourceName;
        request.Header.Size = Marshal.SizeOf(typeof(NativeMethods.DisplayConfigSourceDeviceName));
        request.Header.AdapterId = source.AdapterId;
        request.Header.Id = source.Id;
        return NativeMethods.DisplayConfigGetDeviceInfo(ref request) == 0 && !string.IsNullOrEmpty(request.ViewGdiDeviceName) ? request.ViewGdiDeviceName : null;
    }

    static void Check(int win32Error)
    {
        if (win32Error != 0) throw new Win32Exception(win32Error);
    }
}
