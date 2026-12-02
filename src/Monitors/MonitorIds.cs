using System.Text.RegularExpressions;

// Win32 and WMI name the same monitor differently; both are reduced to one id so the two sources can be matched.
static class MonitorIds
{
    // \\?\DISPLAY#GSM77F0#7&31cd2f54&0&UID520#{e6f07b5f-...}  ->  DISPLAY\GSM77F0\7&31CD2F54&0&UID520
    public static string FromInterfaceName(string interfaceName)
    {
        if (string.IsNullOrEmpty(interfaceName)) return null;
        string id = Regex.Replace(interfaceName, @"^\\\\\?\\", string.Empty);
        id = Regex.Replace(id, @"#\{[^}]*\}$", string.Empty);
        return id.Replace('#', '\\').ToUpperInvariant();
    }

    // DISPLAY\GSM77F0\7&31cd2f54&0&UID520_0  ->  DISPLAY\GSM77F0\7&31CD2F54&0&UID520
    public static string FromWmiInstance(string instanceName)
    {
        if (string.IsNullOrEmpty(instanceName)) return null;
        return Regex.Replace(instanceName, @"_\d+$", string.Empty).ToUpperInvariant();
    }
}
