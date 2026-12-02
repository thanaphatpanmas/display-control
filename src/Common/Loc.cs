using System.Collections.Generic;
using System.Linq;

// One row per string holding both languages, so a translation can never be missing for just one of them.
static class Loc
{
    static readonly string[][] Entries =
    {
        // key, English, Thai
        new[] { "common.on", "On", "เปิด" },
        new[] { "common.off", "Off", "ปิด" },

        new[] { "menu.open", "Open Display Control", "เปิด Display Control" },
        new[] { "menu.sync", "Sync Displays…", "ซิงก์จอ…" },
        new[] { "menu.syncFeature", "Sync {0}", "ซิงก์{0}" },
        new[] { "menu.patterns", "Test Patterns", "ภาพทดสอบ" },
        new[] { "menu.settings", "Settings…", "ตั้งค่า…" },
        new[] { "menu.checkUpdates", "Check for Updates…", "ตรวจหาเวอร์ชันใหม่…" },
        new[] { "menu.exit", "Exit", "ออก" },

        new[] { "monitors.loading", "Looking for displays…", "กำลังค้นหาจอ…" },
        new[] { "monitors.none", "No displays found.", "ไม่พบจอ" },
        new[] { "monitor.main", "Main", "จอหลัก" },
        new[] { "monitor.mainDisplay", "Main display", "จอหลัก" },
        new[] { "monitor.unsupported", "Brightness can't be changed (DDC/CI is off or not supported).", "ปรับความสว่างไม่ได้ (DDC/CI ปิดอยู่หรือจอไม่รองรับ)" },
        new[] { "monitor.unsupportedLong", "This display doesn't answer DDC/CI. Turn on DDC/CI in the monitor's on-screen menu, then press Refresh.", "จอนี้ไม่ตอบสนอง DDC/CI ให้เปิด DDC/CI ในเมนูบนจอ แล้วกด รีเฟรช" },
        new[] { "monitor.notSupported", "Not supported", "ไม่รองรับ" },
        new[] { "monitor.writeFailed", "Couldn't change {0}: {1}", "เปลี่ยน{0}ไม่สำเร็จ: {1}" },

        new[] { "feature.Brightness", "Brightness", "ความสว่าง" },
        new[] { "feature.Contrast", "Contrast", "คอนทราสต์" },
        new[] { "feature.RedGain", "Red", "แดง" },
        new[] { "feature.GreenGain", "Green", "เขียว" },
        new[] { "feature.BlueGain", "Blue", "น้ำเงิน" },
        new[] { "main.color", "Color (RGB)", "สี (RGB)" },
        new[] { "control.decrease", "Decrease {0} by 1", "ลด{0}ลง 1" },
        new[] { "control.increase", "Increase {0} by 1", "เพิ่ม{0}ขึ้น 1" },
        new[] { "control.exactValue", "{0}, exact value", "{0} (ค่าที่ต้องการ)" },

        new[] { "backend.None", "No control", "ควบคุมไม่ได้" },
        new[] { "backend.DdcCi", "DDC/CI", "DDC/CI" },
        new[] { "backend.Wmi", "Built-in display (WMI)", "จอในตัวเครื่อง (WMI)" },

        new[] { "sync.title", "Sync displays", "ซิงก์จอ" },
        new[] { "sync.intro", "Adjust each display until they look the same side by side, then save a match point. Do this at a dark, a middle and a bright level so they stay matched across the whole range. With sync on, moving any display moves the others along with it.", "ปรับแต่ละจอจนดูเท่ากันเมื่อวางเทียบกัน แล้วกดบันทึกจุดจับคู่ ทำซ้ำที่ระดับมืด กลาง และสว่าง เพื่อให้ตรงกันตลอดช่วง เมื่อเปิดซิงก์ ปรับจอใดก็ตาม จออื่นจะปรับตาม" },
        new[] { "sync.needsTwo", "{0} sync needs two or more displays that support it.", "การซิงก์{0}ต้องมีอย่างน้อยสองจอที่รองรับ" },
        new[] { "sync.keepMatched", "Keep these displays matched", "ให้จอเหล่านี้ตรงกันเสมอ" },
        new[] { "sync.savePoint", "Save current levels as a match point", "บันทึกระดับปัจจุบันเป็นจุดจับคู่" },
        new[] { "sync.removePoint", "Remove point", "ลบจุด" },
        new[] { "sync.points", "Match points", "จุดจับคู่" },
        new[] { "sync.noPoints", "No match points yet", "ยังไม่มีจุดจับคู่" },
        new[] { "sync.activeNote", "Sync is on for {0}: the other displays follow this one.", "เปิดซิงก์{0}อยู่: จออื่นจะปรับตามจอนี้" },
        new[] { "sync.brightnessSwitch", "Sync brightness across displays", "ซิงก์ความสว่างทุกจอ" },
        new[] { "sync.fromEstimates", "Start from estimates", "เริ่มจากค่าประมาณ" },
        new[] { "sync.fromEstimatesNeedsPeak", "Every display needs a peak brightness to estimate from. Set it under \"Estimated brightness\" on each display's page.", "ทุกจอต้องมีค่าความสว่างสูงสุดก่อนจึงจะประมาณได้ ใส่ได้ที่หัวข้อ \"ความสว่างโดยประมาณ\" ในหน้าของแต่ละจอ" },
        new[] { "sync.patternsTitle", "Test patterns", "ภาพทดสอบ" },
        new[] { "sync.patternsHint", "The same full-screen pattern on every display, to compare them side by side", "ภาพเดียวกันเต็มจอบนทุกจอ เพื่อวางเทียบกันด้วยตา" },
        new[] { "sync.replacePoints", "Replace the saved brightness match points with estimated ones?", "แทนที่จุดจับคู่ความสว่างที่บันทึกไว้ด้วยค่าประมาณหรือไม่?" },

        new[] { "pattern.open", "Show test patterns on all displays", "เปิดภาพทดสอบบนทุกจอ" },
        new[] { "pattern.keys", "H: hide these controls  ·  1–8: pattern  ·  Esc: close", "H: ซ่อนแผงนี้  ·  1–8: เปลี่ยนภาพ  ·  Esc: ปิด" },
        new[] { "pattern.label", "Pattern", "ภาพ" },
        new[] { "pattern.White", "White", "ขาว" },
        new[] { "pattern.Gray", "Gray", "เทากลาง" },
        new[] { "pattern.Dark", "Dark", "เทาเข้ม" },
        new[] { "pattern.GrayRamp", "Gray steps", "ไล่ระดับเทา" },
        new[] { "pattern.ContrastCheck", "Contrast check", "เช็กคอนทราสต์" },
        new[] { "pattern.Red", "Red", "แดง" },
        new[] { "pattern.Green", "Green", "เขียว" },
        new[] { "pattern.Blue", "Blue", "น้ำเงิน" },
        new[] { "pattern.help.White", "Brightness: set one display to a level, then move the other until both whites look equally bright, and save. Repeat at a low, a middle and a high level. Colour: if one white looks warmer (yellowish) or cooler (bluish), adjust red, green and blue until both whites have the same tint, then save each. Press H to hide this panel while you compare.", "ความสว่าง: ตั้งจอหนึ่งไว้ที่ระดับหนึ่ง แล้วปรับอีกจอจนสีขาวสว่างเท่ากัน แล้วกดบันทึก ทำซ้ำที่ระดับต่ำ กลาง และสูง สี: ถ้าสีขาวจอหนึ่งอมเหลืองหรืออมฟ้ากว่า ให้ปรับแดง เขียว น้ำเงิน จนสีขาวสองจอโทนเดียวกัน แล้วบันทึกแต่ละสี กด H เพื่อซ่อนแผงนี้ตอนเทียบ" },
        new[] { "pattern.help.Gray", "Middle gray: check that a matched pair also looks the same in the middle tones, including the tint; gray shows a colour cast more clearly than white.", "เทากลาง: เช็กว่าจอที่จับคู่แล้วดูเท่ากันในโทนกลาง รวมถึงโทนสี สีเทาเห็นการอมสีได้ชัดกว่าสีขาว" },
        new[] { "pattern.help.Dark", "Dark gray: check the dark end; differences show most here.", "เทาเข้ม: เช็กช่วงมืด ซึ่งเห็นความต่างได้ชัดที่สุด" },
        new[] { "pattern.help.GrayRamp", "Contrast: with brightness matched, adjust contrast until every step looks the same on both displays, especially the light ones, then save.", "คอนทราสต์: เมื่อความสว่างตรงกันแล้ว ปรับคอนทราสต์จนทุกขั้นดูเหมือนกันทั้งสองจอ โดยเฉพาะขั้นสว่าง แล้วกดบันทึก" },
        new[] { "pattern.help.ContrastCheck", "Contrast: adjust until the same squares are just visible on both displays, in the dark row and the light row, then save.", "คอนทราสต์: ปรับจนทั้งสองจอเห็นช่องสี่เหลี่ยมได้เท่ากัน ทั้งแถวมืดและแถวสว่าง แล้วกดบันทึก" },
        new[] { "pattern.help.Red", "Red: adjust red until the red looks equally strong on both displays, then save.", "แดง: ปรับสีแดงจนสีแดงทั้งสองจอดูเข้มเท่ากัน แล้วกดบันทึก" },
        new[] { "pattern.help.Green", "Green: adjust green until the green looks equally strong on both displays, then save.", "เขียว: ปรับสีเขียวจนสีเขียวทั้งสองจอดูเข้มเท่ากัน แล้วกดบันทึก" },
        new[] { "pattern.help.Blue", "Blue: adjust blue until the blue looks equally strong on both displays, then save.", "น้ำเงิน: ปรับสีน้ำเงินจนสีน้ำเงินทั้งสองจอดูเข้มเท่ากัน แล้วกดบันทึก" },
        new[] { "pattern.save", "Save {0} match point", "บันทึกจุดจับคู่{0}" },
        new[] { "pattern.savePoint", "Save point", "บันทึกจุด" },
        new[] { "pattern.saved", "{0} match point saved ({1} in total).", "บันทึกจุดจับคู่{0}แล้ว (รวม {1} จุด)" },
        new[] { "pattern.close", "Close", "ปิด" },

        new[] { "nits.estimate", "≈ {0} nits", "≈ {0} nits" },
        new[] { "luminance.title", "Estimated brightness", "ความสว่างโดยประมาณ" },
        new[] { "luminance.reportedPeak", "Peak (reported)", "สว่างสุด (ที่จอแจ้ง)" },
        new[] { "luminance.reportedBlack", "Black (reported)", "มืดสุด (ที่จอแจ้ง)" },
        new[] { "luminance.notReported", "Not reported", "จอไม่ได้แจ้ง" },
        new[] { "luminance.peakUsed", "Peak for estimates", "สว่างสุดที่ใช้ประมาณ" },
        new[] { "luminance.useReported", "Use reported value", "ใช้ค่าที่จอแจ้ง" },
        new[] { "luminance.hint", "The \"≈ nits\" next to brightness is an estimate, not a measurement: it assumes light rises evenly from black to this peak. The reported values come from the monitor's HDR data and are often higher than its real everyday brightness, so enter the figure from the spec sheet or a review if you know it.", "ค่า \"≈ nits\" ข้างความสว่างเป็นค่าประมาณ ไม่ได้วัดจริง โดยถือว่าแสงเพิ่มขึ้นเท่าๆ กันจากมืดสุดถึงค่าสว่างสุดนี้ ค่าที่จอแจ้งมาจากข้อมูล HDR ของจอ ซึ่งมักสูงกว่าความสว่างจริงตอนใช้งานปกติ ถ้ารู้ค่าจากสเปกหรือรีวิว ให้ใส่ค่านั้นแทน" },

        new[] { "main.sync", "Sync displays", "ซิงก์จอ" },
        new[] { "main.monitors", "Displays", "จอ" },
        new[] { "main.refresh", "Refresh", "รีเฟรช" },
        new[] { "main.picture", "Picture", "ภาพ" },
        new[] { "main.details", "Details", "รายละเอียด" },
        new[] { "detail.model", "Model", "รุ่น" },
        new[] { "detail.resolution", "Resolution", "ความละเอียด" },
        new[] { "detail.scale", "Scale", "สเกล" },
        new[] { "detail.refreshRate", "Refresh rate", "อัตรารีเฟรช" },
        new[] { "detail.position", "Position", "ตำแหน่ง" },
        new[] { "detail.rotation", "Rotation", "การหมุน" },
        new[] { "detail.control", "Control", "การควบคุม" },
        new[] { "detail.deviceId", "Device ID", "รหัสอุปกรณ์" },
        new[] { "detail.unknown", "Unknown", "ไม่ทราบ" },

        new[] { "settings.title", "Settings", "ตั้งค่า" },
        new[] { "settings.language", "Language", "ภาษา" },
        new[] { "settings.startup", "Start when Windows starts", "เปิดพร้อม Windows" },
        new[] { "settings.startupHint", "Starts in the notification area, without opening the window.", "เปิดไว้ที่ถาดไอคอน โดยไม่เปิดหน้าต่าง" },
        new[] { "settings.general", "General", "ทั่วไป" },
        new[] { "settings.about", "About", "เกี่ยวกับ" },
        new[] { "settings.aboutDescription", "Brightness, contrast and colour for every display. Free and open source (MIT).", "ปรับความสว่าง คอนทราสต์ และสีของทุกจอ ใช้ฟรีและเปิดซอร์ส (MIT)" },
        new[] { "settings.website", "Website and source code", "เว็บไซต์และซอร์สโค้ด" },
        new[] { "settings.openWebsite", "Open", "เปิด" },
        new[] { "settings.startupError", "Couldn't change it: {0}", "เปลี่ยนไม่สำเร็จ: {0}" },

        new[] { "notify.error", "Something went wrong", "เกิดข้อผิดพลาด" },
        new[] { "update.failed", "Couldn't check for updates", "ตรวจหาเวอร์ชันใหม่ไม่สำเร็จ" },
        new[] { "update.upToDate", "You have the latest version ({0}).", "คุณใช้เวอร์ชันล่าสุดอยู่แล้ว ({0})" },
        new[] { "update.available", "Version {0} is available (you have {1}).\n\nOpen the download page?", "มีเวอร์ชัน {0} แล้ว (เครื่องนี้ใช้ {1})\n\nเปิดหน้าดาวน์โหลดหรือไม่?" },
        new[] { "crash.recovered", "Something unexpected went wrong: {0}\n\nDisplay Control will keep running. Details were saved to:\n{1}\n\nPlease report it at {2}", "เกิดข้อผิดพลาดที่ไม่คาดคิด: {0}\n\nDisplay Control ยังทำงานต่อได้ รายละเอียดถูกบันทึกไว้ที่:\n{1}\n\nช่วยแจ้งปัญหาได้ที่ {2}" },
        new[] { "crash.fatal", "Display Control has to close: {0}\n\nDetails were saved to:\n{1}\n\nPlease report it at {2}", "Display Control ต้องปิดตัวลง: {0}\n\nรายละเอียดถูกบันทึกไว้ที่:\n{1}\n\nช่วยแจ้งปัญหาได้ที่ {2}" }
    };

    static readonly Dictionary<string, string[]> EntriesByKey = Entries.ToDictionary(entry => entry[0]);

    public static string Language { get; set; }

    public static IEnumerable<string> Keys { get { return EntriesByKey.Keys; } }

    // An unknown key is returned as-is so a typo is visible on screen instead of crashing.
    public static string T(string key)
    {
        string[] entry;
        if (!EntriesByKey.TryGetValue(key, out entry)) return key;
        return Language == "th" ? entry[2] : entry[1];
    }
}
