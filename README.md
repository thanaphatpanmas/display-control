# Display Control

Brightness, contrast and colour for every monitor connected to your Windows PC, from the notification area. Click the monitor icon, drag a slider, done. Each step is one unit, so you can set exactly the level you want.

**[⬇ Download the latest release](https://github.com/thanaphatpanmas/display-control/releases/latest)** · [ภาษาไทย](#ภาษาไทย)

- Free and open source (MIT)
- One small `.exe`, no runtime to install, no administrator rights needed
- No account, no telemetry, no network access (except the update check, which only runs when you click it)

## Features

- **Every monitor at once**: external monitors over DDC/CI (HDMI, DisplayPort, USB-C) and the built-in screen of a laptop
- **Colour (RGB)**: the red, green and blue gains of monitors that offer them, to make whites look the same tint on every screen
- **One unit at a time**: arrow keys move a slider by 1 (the mouse wheel never does), `−`/`+` buttons step by 1, `Page Up`/`Page Down` by 10, or type the exact number
- **Sync displays**: match your monitors by eye at a few levels (say dark, middle, bright), save each as a match point, and from then on moving any monitor moves the others so they keep looking the same. Brightness, contrast, red, green and blue each sync separately
- **Estimated nits**: "≈ 118 nits" next to each brightness slider, from the peak brightness the monitor reports (HDR data in its EDID) or one you enter from its spec sheet. It is an estimate, not a measurement; **Start from estimates** on the Sync page turns it into match points you can then refine by eye
- **Quick panel**: left-click the tray icon for a brightness slider per monitor
- **App window**: a page per monitor with brightness, contrast, colour, estimated nits and details (resolution, scale, refresh rate, position, rotation), plus Sync displays and Settings
- **Windows 11 look**: follows your light/dark mode and accent colour
- **Start with Windows**: starts quietly in the notification area
- English and Thai

| Where | How |
| --- | --- |
| Tray icon, left click | Brightness panel for all monitors. `Esc` or clicking elsewhere closes it |
| Tray icon, right click | Open Display Control · Sync Brightness / Contrast on or off · Sync Displays · Test Patterns · Settings · Check for Updates · Exit |
| App window | `F5` re-reads the monitors, for example after plugging one in or using its own buttons |

### Matching monitors with Sync

1. Open **Sync displays** in the app window (or **Sync Displays…** in the tray menu), then **Show test patterns on all displays** (or **Test Patterns** in the tray menu). Every display shows the same full-screen pattern with its own controls: white, middle gray and dark gray for brightness; gray steps and a contrast check (near-black and near-white squares) for contrast; solid red, green and blue for colour. `H` hides the controls while you compare, `1`–`8` switch patterns, `Esc` closes.
2. Adjust each monitor on its own until they look the same side by side, then click **Save Brightness match point** (or **Save Contrast match point**). The Sync page has the same sliders and button.
3. Repeat at a dark and a bright level. One point keeps a fixed difference; two or more points follow the line through them, which stays accurate across the range even though one unit is a different amount of light on each model.
4. Sync switches on with the first point. From then on, moving any monitor anywhere (tray panel, app window, arrow keys, typed value) moves the others with it. Turn it off and on from the tray menu or the tray panel.

## Install

Pick one:

- **Installer**: download `DisplayControl-Setup-<version>.exe` from [Releases](https://github.com/thanaphatpanmas/display-control/releases/latest). By default it installs for your user only, without administrator rights, and adds a Start menu entry and an uninstaller. Choose **Install for all users** at the start, or run it with `/ALLUSERS`, to install into `C:\Program Files\Display Control` instead. Windows will ask for administrator rights.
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
- ปรับสี RGB (แดง เขียว น้ำเงิน) ของจอที่รองรับ เพื่อให้สีขาวทุกจอเป็นโทนเดียวกัน และซิงก์แต่ละสีแยกกันได้
- ปรับทีละ 1 ระดับ ด้วยปุ่มลูกศร, ล้อเมาส์ หรือปุ่ม `−`/`+` กด `Page Up`/`Page Down` เพื่อปรับทีละ 10 หรือพิมพ์ตัวเลขที่ต้องการลงไปตรงๆ
- **ความสว่างโดยประมาณ (nits)**: แสดง "≈ 118 nits" ข้างแถบความสว่าง คำนวณจากค่าสว่างสุดที่จอแจ้งมา (ข้อมูล HDR ใน EDID) หรือค่าจากสเปกที่ใส่เอง เป็นค่าประมาณ ไม่ได้วัดจริง ในหน้าซิงก์กด **เริ่มจากค่าประมาณ** เพื่อสร้างจุดจับคู่จากค่านี้ แล้วค่อยปรับละเอียดด้วยตา
- **ภาพทดสอบ**: เปิดภาพเดียวกันเต็มจอบนทุกจอเพื่อเทียบด้วยตา (ขาว, เทากลาง, เทาเข้ม, ไล่ระดับเทา, เช็กคอนทราสต์) แต่ละจอมีแผงปรับความสว่าง/คอนทราสต์ของจอนั้นและปุ่มบันทึกจุดจับคู่ กด H ซ่อนแผง, 1–5 เปลี่ยนภาพ, Esc ปิด
- **ซิงก์จอ**: ปรับจอให้ดูเท่ากันด้วยตาที่ 2-3 ระดับ (มืด กลาง สว่าง) แล้วบันทึกเป็นจุดจับคู่ จากนั้นปรับจอไหน จออื่นจะปรับตามจนยังดูเท่ากัน แยกซิงก์ความสว่างกับคอนทราสต์ได้ เปิดได้ที่ **ซิงก์จอ** ในหน้าต่างโปรแกรม
- คลิกซ้ายที่ไอคอนเพื่อเปิดแถบปรับความสว่างของทุกจอ คลิกขวาเพื่อเปิดหน้าต่างโปรแกรม, ตั้งค่า หรือตรวจหาเวอร์ชันใหม่
- หน้าต่างโปรแกรมมีหน้าของแต่ละจอ (ความสว่าง, คอนทราสต์, สี, ความสว่างโดยประมาณ และรายละเอียด เช่น ความละเอียด, สเกล, อัตรารีเฟรช) หน้าซิงก์จอ และหน้าตั้งค่า
- หน้าตาแบบ Windows 11 ใช้โหมดสว่าง/มืดและสีเน้น (accent color) ตามที่ตั้งไว้ใน Windows

**วิธีติดตั้ง**

- **ตัวติดตั้ง** (`DisplayControl-Setup-<version>.exe`): ติดตั้งเฉพาะผู้ใช้ปัจจุบัน ไม่ต้องใช้สิทธิ์ผู้ดูแลระบบ มีทางลัดใน Start menu และถอนการติดตั้งได้จาก Settings ของ Windows
- **แบบพกพา** (`DisplayControl.exe`): ดาวน์โหลดแล้วเปิดใช้ได้เลย

ถ้า Windows ขึ้นหน้าต่าง **"Windows protected your PC"** ให้กด **More info → Run anyway** ข้อความนี้ขึ้นเพราะโปรแกรมยังไม่ได้เซ็นรับรองโค้ด (code signing) ถ้าต้องการตรวจว่าไฟล์เป็นของแท้ ให้เทียบค่า SHA256 กับที่แสดงในหน้า Release

ถ้าจอไหนขึ้นว่า "ปรับความสว่างไม่ได้" ให้เปิด **DDC/CI** ในเมนูของจอ (กดปุ่มที่ตัวจอ) แล้วกด **รีเฟรช** ในหน้าต่างโปรแกรม ด็อก, KVM, ตัวแปลงสัญญาณ และทีวีบางรุ่นจะไม่ส่งสัญญาณ DDC/CI ผ่าน

เปลี่ยนภาษาเป็นไทยได้ที่หน้า **ตั้งค่า → ภาษา** ในหน้าต่างโปรแกรม โปรแกรมไม่เก็บและไม่ส่งข้อมูลใดๆ ออกไป ยกเว้นตอนที่กด "ตรวจหาเวอร์ชันใหม่" เอง ถ้าโปรแกรมมีปัญหา [แจ้งได้ที่นี่](https://github.com/thanaphatpanmas/display-control/issues/new/choose) และถ้าโปรแกรมปิดตัวเอง ช่วยแนบไฟล์ `%APPDATA%\Display Control\crash.log` มาด้วย
