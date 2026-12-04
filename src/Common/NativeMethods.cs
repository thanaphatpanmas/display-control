using System;
using System.Runtime.InteropServices;

static class NativeMethods
{

    [StructLayout(LayoutKind.Sequential)]
    public struct ComboBoxInfo
    {
        public int Size;
        public NativeRect Item;
        public NativeRect Button;
        public int ButtonState;
        public IntPtr ComboHandle;
        public IntPtr ItemHandle;
        public IntPtr ListHandle;
    }

    [DllImport("user32.dll")]
    public static extern bool GetComboBoxInfo(IntPtr windowHandle, ref ComboBoxInfo info);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr windowHandle, out NativeRect rect);

    [DllImport("user32.dll")]
    public static extern IntPtr GetWindowDC(IntPtr windowHandle);

    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr windowHandle, IntPtr deviceContext);

    [DllImport("user32.dll")]
    public static extern int SetWindowRgn(IntPtr windowHandle, IntPtr region, bool redraw);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int ellipseWidth, int ellipseHeight);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateSolidBrush(int color);

    [DllImport("gdi32.dll")]
    public static extern bool FrameRgn(IntPtr deviceContext, IntPtr region, IntPtr brush, int width, int height);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr objectHandle);

    public const int MonitorInfoPrimary = 0x1;
    public const int DisplayDeviceActive = 0x1;
    public const int EnumDisplayDevicesInterfaceName = 0x1;
    public const int EnumCurrentSettings = -1;
    public const int MonitorDpiEffective = 0;

    public delegate bool MonitorEnumCallback(IntPtr monitorHandle, IntPtr deviceContext, IntPtr clipRect, IntPtr parameter);

    [StructLayout(LayoutKind.Sequential)]
    public struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MonitorInfoEx
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect WorkArea;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        public short SpecVersion;
        public short DriverVersion;
        public short Size;
        public short DriverExtra;
        public int Fields;
        public int PositionX;
        public int PositionY;
        public int DisplayOrientation;
        public int DisplayFixedOutput;
        public short Color;
        public short Duplex;
        public short YResolution;
        public short TrueTypeOption;
        public short Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string FormName;
        public short LogPixels;
        public int BitsPerPixel;
        public int PixelsWidth;
        public int PixelsHeight;
        public int DisplayFlags;
        public int DisplayFrequency;
        public int IcmMethod;
        public int IcmIntent;
        public int MediaType;
        public int DitherType;
        public int Reserved1;
        public int Reserved2;
        public int PanningWidth;
        public int PanningHeight;
    }

    // PhysicalMonitorEnumerationAPI.h packs this struct to 1 byte.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
    public struct PhysicalMonitor
    {
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
    }

    // Display configuration (wingdi.h): which outputs are on, and how. Structs follow the documented layouts.
    public const uint QdcAllPaths = 0x1;
    public const uint QdcOnlyActivePaths = 0x2;
    public const uint SdcTopologyClone = 0x2;
    public const uint SdcTopologyExtend = 0x4;
    public const uint SdcTopologySupplied = 0x10;
    public const uint SdcUseSuppliedDisplayConfig = 0x20;
    public const uint SdcApply = 0x80;
    public const uint SdcSaveToDatabase = 0x200;
    public const uint SdcAllowChanges = 0x400;
    public const uint SdcAllowPathOrderChanges = 0x2000;
    public const uint DisplayConfigPathActive = 0x1;
    public const uint DisplayConfigPathModeIndexInvalid = 0xFFFFFFFF;
    public const int DisplayConfigGetSourceName = 1;
    public const int DisplayConfigGetTargetName = 2;
    // Undocumented: the scale of a source, as Settings → Display reads and sets it. Steps are counted from the scale Windows
    // recommends for the display, in DisplayPreset.ScalePercents.
    public const int DisplayConfigGetSourceDpiScale = -3;
    public const int DisplayConfigSetSourceDpiScale = -4;
    public const int ErrorInsufficientBuffer = 122;
    public const int DmPixelsWidth = 0x80000;
    public const int DmPixelsHeight = 0x100000;
    public const int DmDisplayFrequency = 0x400000;
    public const uint CdsUpdateRegistry = 0x1;
    public const int DisplayChangeSuccessful = 0;

    [StructLayout(LayoutKind.Sequential)]
    public struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DisplayConfigPathSourceInfo
    {
        public Luid AdapterId;
        public uint Id;
        public uint ModeInfoIndex;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DisplayConfigPathTargetInfo
    {
        public Luid AdapterId;
        public uint Id;
        public uint ModeInfoIndex;
        public int OutputTechnology;
        public int Rotation;
        public int Scaling;
        public uint RefreshRateNumerator;
        public uint RefreshRateDenominator;
        public int ScanLineOrdering;
        public int TargetAvailable; // BOOL
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DisplayConfigPathInfo
    {
        public DisplayConfigPathSourceInfo SourceInfo;
        public DisplayConfigPathTargetInfo TargetInfo;
        public uint Flags;
    }

    // Only passed through; the mode union is not read, so the struct just keeps its 64-byte size.
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    public struct DisplayConfigModeInfo
    {
        public int InfoType;
        public uint Id;
        public Luid AdapterId;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DisplayConfigDeviceInfoHeader
    {
        public int Type;
        public int Size;
        public Luid AdapterId;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DisplayConfigTargetDeviceName
    {
        public DisplayConfigDeviceInfoHeader Header;
        public uint Flags;
        public int OutputTechnology;
        public ushort EdidManufactureId;
        public ushort EdidProductCodeId;
        public uint ConnectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string MonitorFriendlyDeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string MonitorDevicePath;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DisplayConfigSourceDeviceName
    {
        public DisplayConfigDeviceInfoHeader Header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string ViewGdiDeviceName;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DisplayConfigSourceDpiScaleGet
    {
        public DisplayConfigDeviceInfoHeader Header;
        public int MinimumStep;
        public int CurrentStep;
        public int MaximumStep;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DisplayConfigSourceDpiScaleSet
    {
        public DisplayConfigDeviceInfoHeader Header;
        public int Step;
    }

    [DllImport("user32.dll")]
    public static extern int GetDisplayConfigBufferSizes(uint flags, out uint pathCount, out uint modeCount);

    [DllImport("user32.dll")]
    public static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] DisplayConfigPathInfo[] paths, ref uint modeCount, [Out] DisplayConfigModeInfo[] modes, IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    public static extern int SetDisplayConfig(uint pathCount, [In] DisplayConfigPathInfo[] paths, uint modeCount, [In] DisplayConfigModeInfo[] modes, uint flags);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref DisplayConfigTargetDeviceName request);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref DisplayConfigSourceDeviceName request);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigGetDeviceInfo(ref DisplayConfigSourceDpiScaleGet request);

    [DllImport("user32.dll")]
    public static extern int DisplayConfigSetDeviceInfo(ref DisplayConfigSourceDpiScaleSet request);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int ChangeDisplaySettingsEx(string deviceName, ref DevMode devMode, IntPtr window, uint flags, IntPtr parameter);

    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromPoint(System.Drawing.Point point, int flags);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr windowHandle);

    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(IntPtr iconHandle);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr windowHandle);

    [DllImport("user32.dll")]
    public static extern int GetWindowThreadProcessId(IntPtr windowHandle, out int processId);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr windowHandle, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr windowHandle, int id);

    [DllImport("user32.dll")]
    public static extern IntPtr WindowFromPoint(NativePoint point);

    [DllImport("user32.dll")]
    public static extern IntPtr SendMessage(IntPtr windowHandle, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnumDisplayMonitors(IntPtr deviceContext, IntPtr clipRect, MonitorEnumCallback callback, IntPtr parameter);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool GetMonitorInfo(IntPtr monitorHandle, ref MonitorInfoEx info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool EnumDisplayDevices(string device, int index, ref DisplayDevice displayDevice, int flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool EnumDisplaySettings(string device, int mode, ref DevMode devMode);

    [DllImport("shcore.dll")]
    public static extern int GetDpiForMonitor(IntPtr monitorHandle, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr windowHandle, int attribute, ref int value, int size);

    public const int IdcHand = 32649;

    // A shared system cursor: it is never destroyed.
    [DllImport("user32.dll")]
    public static extern IntPtr LoadCursor(IntPtr instance, IntPtr cursorName);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    public static extern int SetWindowTheme(IntPtr windowHandle, string subAppName, string subIdList);

    // DDC/CI (Monitor Configuration API). Each call talks to the monitor over the cable and takes tens of milliseconds.
    [DllImport("dxva2.dll")]
    public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitorHandle, out uint count);

    [DllImport("dxva2.dll")]
    public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitorHandle, uint count, [Out] PhysicalMonitor[] monitors);

    [DllImport("dxva2.dll")]
    public static extern bool DestroyPhysicalMonitor(IntPtr physicalMonitorHandle);

    [DllImport("dxva2.dll")]
    public static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr physicalMonitorHandle, byte code, out int codeType, out uint current, out uint maximum);

    [DllImport("dxva2.dll")]
    public static extern bool SetVCPFeature(IntPtr physicalMonitorHandle, byte code, uint value);
}
