# Overview

> **Last updated:** 2026-12-07

สรุปสั้นๆ สำหรับคนอ่านว่า [AGENTS.md](../AGENTS.md) และ [ARCHITECTURE.md](../ARCHITECTURE.md) ของ Display Control เขียนเรื่องอะไรไว้บ้าง

ไฟล์นี้ไม่ใช่ source of truth และไม่ได้คัดลอกกฎมา ดูรายละเอียดที่เอกสารต้นทาง และถ้าขัดกันให้ยึดเอกสารต้นทาง

## [AGENTS.md](../AGENTS.md) — วิธีทำงานของ agent

- แอป WinForms ใช้ C# 5 คอมไพล์ด้วย `csc.exe` ของ Windows และใช้โค้ดพื้นฐานบางส่วนร่วมกับ Script Tray และ Snapshot
- [ไฟล์ที่ใช้ร่วมกัน](shared-code.md) ระบุว่าไฟล์ไหนต้องตรงกันและตรวจจาก repo ไหนได้บ้าง
- วิธีแก้เอกสาร: เลือกเอกสารเจ้าของ, ถามก่อนเพิ่มหรือเปลี่ยนกฎ, วันที่ `Last updated`, อัปเดตไฟล์นี้และผังไฟล์ไปพร้อมกัน
- สิ่งที่ต้องอ่านก่อนแก้โค้ด: ไฟล์ที่ใช้ร่วมกับ Snapshot, UI ตาม `DESIGN.md`, tray menu, installer/update/ไฟล์ที่แอปเขียน และ `PRIVACY.md`
- คำสั่ง build, test, ตรวจไฟล์ร่วม และสร้าง installer รวมถึงสิ่งที่ต้องตรวจก่อนจบงาน
- เมื่อแก้เรื่องความเร็วหรือ RAM ให้วัดงานเดิมก่อนและหลัง และแยกผลตอนว่างจากตอนใช้งาน

## [ARCHITECTURE.md](../ARCHITECTURE.md) — โครงสร้างของแอป

- [Features](../ARCHITECTURE.md#features): ฟีเจอร์ทั้งหมดและไฟล์ที่ทำแต่ละอย่าง: ปรับภาพ สี ความสว่างโดยประมาณ, Sync displays, ล็อกค่า, ปิดไฟจอ (ความสว่าง 0), พรีเซ็ต (จอที่เปิด ความละเอียดและมาตราส่วน (scale) แยกทีละจอ ไฟจอ ใช้ในครั้งเดียว และบอกว่าตอนนี้ใช้พรีเซ็ตไหนอยู่) และ Check for Updates แบบติดตั้งในแอป
- [Notification area](../ARCHITECTURE.md#notification-area): คลิกซ้ายเปิดแผงปรับจอ (ไม่มีคำสั่งของแอป) เป็นหน้าต่างกลางหน้าจอ `TrayDialog` (ค่าเริ่มต้น ปิดเมื่อกด Esc ปุ่มปิด หรือพรีเซ็ต เท่านั้น) หรือเมนู `ContextMenuStrip` ตรงจุดที่คลิก (เลือกในหน้าตั้งค่า เรียกตัวเปิดเมนูของ `NotifyIcon` ผ่าน reflection) คลิกขวาเปิดเมนูแอป: Open Display Control, Settings, Check for Updates, Exit เหมือน Script Tray เมนูนี้สร้างรายการใหม่เองเมื่อเปิดบนจอที่ scale เปลี่ยนไป (`ThemedMenu.FitToScale`)
- [Data flow](../ARCHITECTURE.md#data-flow): การอ่าน/เขียนค่าจอผ่าน worker thread ของ `MonitorService` และการส่งผลกลับมาที่ UI รวมถึงลำดับการใช้พรีเซ็ต (จัดจอ → ความละเอียด → มาตราส่วน → รอ → รีเฟรช → ไฟจอ) มาตราส่วนตั้งผ่าน API ที่ Windows ไม่ได้เปิดเผยอย่างเป็นทางการ (แบบเดียวกับหน้า Settings → Display)
- [Directory placement patterns](../ARCHITECTURE.md#directory-placement-patterns): ผังไฟล์ทั้งหมด ทิศทาง dependency และที่วางไฟล์ใหม่ ([README preview](preview.png), [quick interaction](quick-use.png))
- [Runtime footprint](../ARCHITECTURE.md#runtime-footprint) และ [Uninstall](../ARCHITECTURE.md#uninstall): ไฟล์ registry และ mutex ที่แอปใช้ ติดตั้งที่ `C:\Program Files` เป็นค่าเริ่มต้น และสิ่งที่ถูกลบตอนถอนการติดตั้ง ตั้งให้แอปขอสิทธิ์ผู้ดูแลระบบได้ผ่าน Settings การเซฟค่าตั้งต้นเขียนไฟล์ชั่วคราวก่อนแทนที่ไฟล์เดิม
- [Decisions and limits](../ARCHITECTURE.md#decisions-and-limits): เหตุผลของการตัดสินใจหลักและข้อจำกัดที่รู้อยู่
- [Performance](../ARCHITECTURE.md#performance) เปิดแผงซ้ำระหว่างรีเฟรชจะใช้ผลอ่านรอบเดิม และคงหน้าเดิมเมื่อค่าจอเท่าเดิม ควรวัดเวลาเปิดแผงแยกจากเวลารอ DDC/CI หรือ WMI
- [Testing](../ARCHITECTURE.md#testing) และ [Build](../ARCHITECTURE.md#build): self-test ครอบคลุมอะไร อะไรต้องลองด้วยมือ และคำสั่ง build
