using System;
using System.Text;
using Microsoft.Win32;

// What a monitor says about itself in its EDID: maker, model and, on HDR-capable monitors, its luminance range.
// The luminance comes from the CTA-861 "HDR static metadata" block. It describes HDR content and is set by the maker,
// so it is a hint, not a measurement; SDR brightness is often lower.
class EdidInfo
{
    public string ManufacturerId { get; private set; }  // three letters, e.g. GSM for LG
    public int ProductCode { get; private set; }
    public string ModelName { get; private set; }       // null when the EDID has no name descriptor
    public int Year { get; private set; }
    public double? MaxLuminance { get; private set; }   // cd/m² (nits)
    public double? MinLuminance { get; private set; }

    const int BlockSize = 128;
    const byte CtaExtensionTag = 0x02;
    const int ExtendedTagCode = 7;
    const byte HdrStaticMetadataTag = 6;

    // Windows keeps the EDID of every monitor it has seen under the same id MonitorIds produces.
    public static EdidInfo ReadFor(string monitorId)
    {
        try
        {
            using (RegistryKey parameters = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + monitorId + @"\Device Parameters"))
                return parameters == null ? null : Parse(parameters.GetValue("EDID") as byte[]);
        }
        catch (System.Security.SecurityException)
        {
            return null;
        }
    }

    // Null when the bytes are not an EDID.
    public static EdidInfo Parse(byte[] edid)
    {
        if (edid == null || edid.Length < BlockSize || edid[0] != 0 || edid[1] != 0xFF || edid[7] != 0) return null;
        int maker = (edid[8] << 8) | edid[9];
        var info = new EdidInfo
        {
            ManufacturerId = new string(new[] { Letter(maker >> 10), Letter(maker >> 5), Letter(maker) }),
            ProductCode = edid[10] | (edid[11] << 8),
            Year = 1990 + edid[17]
        };

        for (int descriptor = 54; descriptor <= 108; descriptor += 18)
        {
            if (edid[descriptor] == 0 && edid[descriptor + 1] == 0 && edid[descriptor + 3] == 0xFC)
                info.ModelName = DescriptorText(edid, descriptor + 5);
        }

        for (int block = BlockSize; block + BlockSize <= edid.Length; block += BlockSize)
        {
            if (edid[block] == CtaExtensionTag) ReadCtaBlock(edid, block, info);
        }
        return info;
    }

    static void ReadCtaBlock(byte[] edid, int block, EdidInfo info)
    {
        int dataEnd = edid[block + 2] == 0 ? block + 4 : block + edid[block + 2]; // offset 0: no data blocks
        for (int i = block + 4; i < dataEnd && i < block + BlockSize; )
        {
            int tag = edid[i] >> 5;
            int length = edid[i] & 0x1F;
            if (tag == ExtendedTagCode && length >= 4 && i + length < edid.Length && edid[i + 1] == HdrStaticMetadataTag)
            {
                // CTA-861-G: max = 50 · 2^(CV/32); min = max · (CV/255)² / 100. A zero code value means "not given".
                byte maxCode = edid[i + 4];
                if (maxCode > 0)
                {
                    double max = 50 * Math.Pow(2, maxCode / 32.0);
                    info.MaxLuminance = max;
                    if (length >= 6 && edid[i + 6] > 0) info.MinLuminance = max * Math.Pow(edid[i + 6] / 255.0, 2) / 100;
                }
            }
            i += length + 1;
        }
    }

    static char Letter(int code)
    {
        return (char)('A' - 1 + (code & 0x1F));
    }

    static string DescriptorText(byte[] edid, int start)
    {
        var text = new StringBuilder();
        for (int i = start; i < start + 13 && edid[i] != 0x0A && edid[i] != 0; i++) text.Append((char)edid[i]);
        string name = text.ToString().Trim();
        return name.Length == 0 ? null : name;
    }
}
