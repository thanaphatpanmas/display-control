# Display Control

Adjust each monitor's brightness, contrast and colour from the Windows notification area. Set an exact level, save a display preset, or match brightness across screens that look different at the same setting.

**[⬇ Download the latest release](https://github.com/thanaphatpanmas/display-control/releases/latest)** · [Install](#install) · [Match brightness](#matching-brightness-with-sync) · [ภาษาไทย](#ภาษาไทย)

![Display Control brightness, contrast and colour settings, with presets and brightness sliders in the tray panel.](docs/preview.png)

![The monitor icon in the Windows notification area opens Display Control's quick panel with presets, light switches and brightness sliders.](docs/quick-use.png)

- Free and open source under the [MIT License](LICENSE)
- Portable `.exe` runs without setup or administrator rights
- No account or telemetry. The app contacts the network when you check for updates.

## Features

- **Every monitor at once**: external monitors over DDC/CI (HDMI, DisplayPort, USB-C) and the built-in screen of a laptop
- **Colour (RGB)**: the red, green and blue gains of monitors that offer them, to make whites look the same tint on every screen
- **One unit at a time**: arrow keys move a slider by 1 (the mouse wheel never does), `−`/`+` buttons step by 1, `Page Up`/`Page Down` by 10, or type the exact number
- **Overview**: every display on one page with the sliders you pick (brightness by default; contrast and colour can be added); the tray panel shows the same ones
- **Light on/off**: switch a display's light off (brightness 0) and back on to the brightness it had, per display or all at once with `Ctrl + Alt + L` (changeable in Settings). The tray icon's screen goes dark while a light is off
- **Presets**: one click (in the tray panel, with a shortcut of its own, or on the Presets page) to switch to Extend, Duplicate or only one display, set each display's resolution and scale and switch the light off or on. Handy for remote access: only one display at 1920 × 1080 (or at 300% scale) with its light off, then back to Extend
- **Locks**: lock a single slider, or every setting in a section, so it can't be changed by accident and sync leaves it alone
- **Sync brightness**: match your monitors by eye at a few levels (say dark, middle, bright), save each as a match point, and from then on moving any monitor's brightness moves the others so they keep looking the same
- **Estimated nits**: "≈ 118 nits" next to each brightness slider, from the peak brightness the monitor reports (HDR data in its EDID) or one you enter from its spec sheet. It is an estimate, not a measurement; **Start from estimates** on the Sync page turns it into match points you can then refine by eye
- **Quick panel**: left-click the tray icon for the presets, each monitor's light switch and the sliders chosen on the Overview, in a window in the centre of the screen (or a menu where you click, under Settings)
- **App window**: the Overview, a page per monitor with brightness, contrast, colour, estimated nits and details (resolution, scale, refresh rate, position, rotation), plus Sync displays and Settings
- **Windows 11 look**: follows your light/dark mode and accent colour
- **Start with Windows**: starts quietly in the notification area
- English and Thai

| Where | How |
| --- | --- |
| Tray icon, left click | Panel with a button per preset, every monitor's light switch and Overview sliders, in a window in the centre of the screen: `Esc` or the close button closes it. Settings → **When the icon is clicked** shows it as a menu where you click instead, which `Esc` or clicking elsewhere closes |
| Tray icon, right click | Open Display Control · Settings · Check for Updates · Exit |
| `Ctrl + Alt + L` (anywhere) | Every light off, or back on if any is off. Change it under Settings → Keyboard shortcut |
| App window | `F5` re-reads the monitors, for example after plugging one in or using its own buttons |

### Matching brightness with Sync

One unit of brightness is a different amount of light on each monitor model, so sync doesn't copy the number: it moves the others to the level that *looks* the same, following the match points you saved.

1. Open **Sync displays** in the app window. Its sliders move one monitor at a time. **Show test patterns on all displays** puts the same full-screen pattern on every display, each with its own controls (`H` hides them while you compare, `1`–`8` switch patterns, `Esc` closes).
2. Adjust the monitors until they look equally bright side by side, then click **Save current levels as a match point** (or **Save point** on a test pattern).
3. Repeat at a dark and a bright level. One point keeps a fixed difference; two or more points follow the line through them, which stays accurate across the range.
4. Sync switches on with the first point. From then on, changing any monitor's brightness anywhere moves the others with it, except monitors whose brightness is locked or whose light is off.

Contrast and colour don't sync; the gray-step, contrast-check and red/green/blue patterns help you set them by eye.

## Install

Pick one:

- **Installer**: download `DisplayControl-Setup-<version>.exe` from [Releases](https://github.com/thanaphatpanmas/display-control/releases/latest). It installs for all users into `C:\Program Files\Display Control` (you can pick another folder on the first install), so Windows asks for administrator rights, and adds a Start menu entry and an uninstaller. A copy that an older installer put in your user folder (`%LOCALAPPDATA%\Programs`) is removed, and "Start when Windows starts" stays as it was.
- **Portable**: download `DisplayControl.exe` and run it from anywhere. Turn on **Start when Windows starts** in the app's Settings if you want it there after a reboot.

### "Windows protected your PC"

Display Control is not code-signed yet, so Microsoft Defender SmartScreen may warn about a new download. Click **More info → Run anyway**. You can check that the file is genuine by comparing its SHA256 with the one on the release page:

```powershell
Get-FileHash .\DisplayControl.exe -Algorithm SHA256
```

### Requirements

- Windows 10 version 1703 or later, or Windows 11 (64-bit)
- External monitors need **DDC/CI** turned on in the monitor's own on-screen menu (it usually is). Some docks, KVM switches, adapters and TVs don't pass DDC/CI through; those monitors show "Brightness can't be changed"
- A laptop's built-in screen is controlled through Windows (WMI), the same way as the brightness keys

## Update

Click **Check for Updates** in the tray icon's right-click menu or in **Settings → About**. If a new version is out, the installed app downloads it, checks its SHA-256, installs it and starts again. Your settings are kept. (The portable `DisplayControl.exe` opens the download page instead.)

## Uninstall

- **Installer version**: **Settings → Apps → Installed apps → Display Control → Uninstall**
- **Portable version**: turn off **Start when Windows starts** in the app's Settings, exit from the tray icon and delete `DisplayControl.exe`

Your settings stay in `%APPDATA%\Display Control`. Delete the folder yourself if you no longer want it. Brightness and contrast stay at whatever you set last, because they are stored in the monitor itself.

## Privacy

Display Control collects nothing. See [PRIVACY.md](PRIVACY.md).

## Problems and ideas

[Open an issue](https://github.com/thanaphatpanmas/display-control/issues/new/choose). Please say which monitors you use and how they are connected. If the app crashed, attach `%APPDATA%\Display Control\crash.log`.

## Build from source

No SDK needed: the C# compiler that ships with Windows is enough.

```powershell
.\build.ps1          # builds DisplayControl.exe
.\build.ps1 -Test    # runs the self-tests
```

How the code is organised: [ARCHITECTURE.md](ARCHITECTURE.md). Visual design rules: [DESIGN.md](DESIGN.md). How releases are made: [RELEASING.md](RELEASING.md).

---

## ภาษาไทย

Display Control ใช้ปรับความสว่าง คอนทราสต์ และสีของทุกจอที่ต่อกับคอมพิวเตอร์ Windows ได้จากไอคอนที่ถาดไอคอน (notification area) คลิกที่ไอคอนรูปจอแล้วเลื่อนแถบได้เลย ปรับได้ทีละ 1 ระดับ จึงตั้งค่าได้ตรงตามที่ต้องการ

**[⬇ ดาวน์โหลดเวอร์ชันล่าสุด](https://github.com/thanaphatpanmas/display-control/releases/latest)**

- ปรับได้ทุกจอ ทั้งจอแยกที่ต่อผ่าน HDMI, DisplayPort, USB-C (ผ่าน DDC/CI) และจอในตัวของโน้ตบุ๊ก
- ปรับสี RGB (แดง เขียว น้ำเงิน) ของจอที่รองรับ เพื่อให้สีขาวทุกจอเป็นโทนเดียวกัน
- **ภาพรวม**: ทุกจอในหน้าเดียว เลือกได้ว่าจะแสดงแถบอะไร (ค่าเริ่มต้นคือความสว่าง) แผงที่ถาดไอคอนแสดงตามนี้ด้วย
- **ปิด/เปิดไฟหน้าจอ**: ปิดคือตั้งความสว่างเป็น 0 เปิดคือกลับไปที่ความสว่างเดิม ทำทีละจอ หรือทุกจอพร้อมกันด้วย `Ctrl + Alt + L` (เปลี่ยนได้ในหน้าตั้งค่า) ไอคอนที่ถาดจะเป็นจอมืดเมื่อมีจอที่ปิดไฟอยู่
- **พรีเซ็ต**: คลิกเดียว (จากแผงที่ถาดไอคอน คีย์ลัดของพรีเซ็ตนั้น หรือหน้าพรีเซ็ต) เพื่อเปลี่ยนเป็น Extend, Duplicate หรือเปิดจอเดียว ตั้งความละเอียดของแต่ละจอ และปิด/เปิดไฟหน้าจอ เหมาะกับตอนต่อจากระยะไกล เช่น เปิดจอเดียวที่ 1920 × 1080 แล้วปิดไฟ จากนั้นกลับไปเป็น Extend
- **ล็อก**: ล็อกทีละแถบ หรือทั้งหัวข้อ เพื่อกันปรับพลาด จอที่ล็อกความสว่างไว้จะไม่ขยับตามการซิงก์
- ปรับทีละ 1 ระดับ ด้วยปุ่มลูกศร, ล้อเมาส์ หรือปุ่ม `−`/`+` กด `Page Up`/`Page Down` เพื่อปรับทีละ 10 หรือพิมพ์ตัวเลขที่ต้องการลงไปตรงๆ
- **ความสว่างโดยประมาณ (nits)**: แสดง "≈ 118 nits" ข้างแถบความสว่าง คำนวณจากค่าสว่างสุดที่จอแจ้งมา (ข้อมูล HDR ใน EDID) หรือค่าจากสเปกที่ใส่เอง เป็นค่าประมาณ ไม่ได้วัดจริง ในหน้าซิงก์กด **เริ่มจากค่าประมาณ** เพื่อสร้างจุดจับคู่จากค่านี้ แล้วค่อยปรับละเอียดด้วยตา
- **ภาพทดสอบ**: เปิดภาพเดียวกันเต็มจอบนทุกจอเพื่อเทียบด้วยตา (ขาว, เทากลาง, เทาเข้ม, ไล่ระดับเทา, เช็กคอนทราสต์) แต่ละจอมีแผงปรับความสว่าง/คอนทราสต์ของจอนั้นและปุ่มบันทึกจุดจับคู่ กด H ซ่อนแผง, 1–5 เปลี่ยนภาพ, Esc ปิด
- **ซิงก์ความสว่าง**: จอแต่ละรุ่นสว่างขึ้นไม่เท่ากัน การซิงก์จึงไม่คัดลอกตัวเลข แต่ให้คุณปรับจอให้ดูเท่ากันด้วยตาที่ 2-3 ระดับ (มืด กลาง สว่าง) แล้วบันทึกเป็นจุดจับคู่ จากนั้นปรับความสว่างจอไหน จออื่นจะปรับไปยังระดับที่ดูเท่ากัน ทำตาม 3 ขั้นในหน้า **ซิงก์จอ** ซิงก์เฉพาะความสว่าง
- คลิกซ้ายที่ไอคอนเพื่อเปิดแผงที่มีปุ่มพรีเซ็ต สวิตช์ไฟ และแถบปรับของทุกจอ เป็นหน้าต่างกลางหน้าจอที่มีปุ่มปิดมุมขวาบน (เปลี่ยนเป็นเมนูตรงจุดที่คลิกได้ในหน้าตั้งค่า) คลิกขวาเพื่อ เปิด Display Control, ตั้งค่า, ตรวจหาเวอร์ชันใหม่ และออก
- หน้าต่างโปรแกรมมีหน้าของแต่ละจอ (ความสว่าง, คอนทราสต์, สี, ความสว่างโดยประมาณ และรายละเอียด เช่น ความละเอียด, สเกล, อัตรารีเฟรช) หน้าซิงก์จอ และหน้าตั้งค่า
- หน้าตาแบบ Windows 11 ใช้โหมดสว่าง/มืดและสีเน้น (accent color) ตามที่ตั้งไว้ใน Windows

**วิธีติดตั้ง**

- **ตัวติดตั้ง** (`DisplayControl-Setup-<version>.exe`): ติดตั้งให้ผู้ใช้ทุกคนที่ `C:\Program Files\Display Control` (เลือกโฟลเดอร์อื่นได้ตอนติดตั้งครั้งแรก) จึงต้องใช้สิทธิ์ผู้ดูแลระบบ มีทางลัดใน Start menu และถอนการติดตั้งได้จาก Settings ของ Windows ถ้ามีเวอร์ชันเก่าที่ติดตั้งไว้ในโฟลเดอร์ผู้ใช้ (`%LOCALAPPDATA%\Programs`) จะถูกถอนออกให้ และ "เปิดพร้อม Windows" ยังคงตั้งค่าเดิม
- **แบบพกพา** (`DisplayControl.exe`): ดาวน์โหลดแล้วเปิดใช้ได้เลย

ถ้า Windows ขึ้นหน้าต่าง **"Windows protected your PC"** ให้กด **More info → Run anyway** ข้อความนี้ขึ้นเพราะโปรแกรมยังไม่ได้เซ็นรับรองโค้ด (code signing) ถ้าต้องการตรวจว่าไฟล์เป็นของแท้ ให้เทียบค่า SHA256 กับที่แสดงในหน้า Release

ถ้าจอไหนขึ้นว่า "ปรับความสว่างไม่ได้" ให้เปิด **DDC/CI** ในเมนูของจอ (กดปุ่มที่ตัวจอ) แล้วกด **รีเฟรช** ในหน้าต่างโปรแกรม ด็อก, KVM, ตัวแปลงสัญญาณ และทีวีบางรุ่นจะไม่ส่งสัญญาณ DDC/CI ผ่าน

เปลี่ยนภาษาเป็นไทยได้ที่หน้า **ตั้งค่า → ภาษา** ในหน้าต่างโปรแกรม โปรแกรมไม่เก็บและไม่ส่งข้อมูลใดๆ ออกไป ยกเว้นตอนที่กด "ตรวจหาเวอร์ชันใหม่" เอง ถ้าโปรแกรมมีปัญหา [แจ้งได้ที่นี่](https://github.com/thanaphatpanmas/display-control/issues/new/choose) และถ้าโปรแกรมปิดตัวเอง ช่วยแนบไฟล์ `%APPDATA%\Display Control\crash.log` มาด้วย
