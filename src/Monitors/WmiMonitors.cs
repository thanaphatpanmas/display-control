using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;

// Friendly monitor names (all monitors) and brightness of built-in laptop panels, which have no DDC/CI.
static class WmiMonitors
{
    const string Scope = @"root\WMI";
    public const int BrightnessMaximum = 100;

    public class Entry
    {
        public string InstanceName;
        public string FriendlyName;
        public int? Brightness; // null when WMI cannot control this monitor
    }

    public static List<Entry> Read()
    {
        var entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        foreach (ManagementObject monitor in Query("SELECT InstanceName, UserFriendlyName FROM WmiMonitorID"))
        {
            string instance = (string)monitor["InstanceName"];
            entries[instance] = new Entry { InstanceName = instance, FriendlyName = DecodeName(monitor["UserFriendlyName"] as ushort[]) };
        }
        foreach (ManagementObject panel in Query("SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness"))
        {
            string instance = (string)panel["InstanceName"];
            Entry entry;
            if (!entries.TryGetValue(instance, out entry)) entries[instance] = entry = new Entry { InstanceName = instance };
            entry.Brightness = Convert.ToInt32(panel["CurrentBrightness"]);
        }
        return entries.Values.ToList();
    }

    public static void SetBrightness(string instanceName, int value)
    {
        foreach (ManagementObject methods in Query("SELECT * FROM WmiMonitorBrightnessMethods"))
        {
            if (!string.Equals((string)methods["InstanceName"], instanceName, StringComparison.OrdinalIgnoreCase)) continue;
            methods.InvokeMethod("WmiSetBrightness", new object[] { (uint)0, (byte)value });
            return;
        }
        throw new InvalidOperationException("No WMI brightness control for " + instanceName);
    }

    // Desktops without a built-in panel answer "Not supported"; that just means there is nothing to list.
    static IEnumerable<ManagementObject> Query(string query)
    {
        var results = new List<ManagementObject>();
        try
        {
            using (var searcher = new ManagementObjectSearcher(Scope, query))
                foreach (ManagementObject item in searcher.Get()) results.Add(item);
        }
        catch (ManagementException) { }
        return results;
    }

    static string DecodeName(ushort[] characters)
    {
        if (characters == null) return null;
        string name = new string(characters.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim();
        return name.Length == 0 ? null : name;
    }
}
