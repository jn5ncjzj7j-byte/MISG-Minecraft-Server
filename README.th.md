# MISG Minecraft Server Manager

## ความคืบหน้าโครงการโดยรวม

**ความคืบหน้าโครงการทั้งหมด: 76% (เสร็จแล้ว 38 จาก 50 รายการ)**

เปอร์เซ็นต์เดียวนี้ครอบคลุมแอป Windows เดิม ระบบ Web Only ที่แยกโปรแกรม ตัวติดตั้งและแพ็กเกจ การตรวจสอบ Build อัตโนมัติ และการทดสอบจริงบน Windows รายการย่อยจะไม่มีเปอร์เซ็นต์ และการ Build ผ่าน CI ไม่นับแทนการทดสอบบนเครื่องจริง

<details>
<summary>ขอบเขตที่พัฒนาโค้ดแล้ว</summary>

- [x] Desktop Host, USB Agent และ Bootstrap Setup สำหรับ Windows
- [x] จัดการโปรไฟล์ Minecraft Java/Bedrock การควบคุมโปรเซสเซิร์ฟเวอร์ และพื้นที่จัดเก็บแบบ Portable
- [x] จัดการ Java Runtime ซอฟต์แวร์เซิร์ฟเวอร์ Crossplay ระบบสำรองข้อมูล และเครื่องมือจัดการเซิร์ฟเวอร์
- [x] สร้างโปรเจกต์แยก `MISG.WebHost.exe` โดยไม่เปิด `MainForm` ของแอปหลัก
- [x] หน้าต่าง WebHost ขนาดเล็ก แสดง Dashboard URL, Port และ PIN พร้อมปุ่มคัดลอก
- [x] Single Instance เปิดซ้ำแล้วเรียกหน้าต่าง WebHost ตัวแรกขึ้นมา
- [x] สร้าง PIN ใหม่ทุก Session และเลือก Port ใหม่ที่ไม่ซ้ำกับ Session ก่อนหน้า
- [x] Dashboard API สำหรับดูรายการเซิร์ฟเวอร์ เริ่ม/หยุด และส่งคำสั่ง Console
- [x] แพ็กเกจ Web Only แยกต่างหากที่มีเฉพาะไฟล์ WebHost แบบ Standalone

</details>

<details>
<summary>งานที่ยังต้องตรวจสอบและเตรียม Release</summary>

- [ ] ตรวจสอบว่า WebHost และ Setup Publish ผ่าน GitHub Actions
- [ ] ตรวจสอบไฟล์ใน Web Only Package และการตรวจ SHA-256
- [ ] ทดสอบเปิดโปรแกรมซ้ำและเรียกหน้าต่าง WebHost เดิมบน Windows
- [ ] ทดสอบปิด WebHost ทุก Instance แล้วเปิดใหม่ ต้องได้ PIN และ Port ใหม่
- [ ] ทดสอบเข้าใช้งาน LAN และ Login ด้วย PIN จากอุปกรณ์อีกเครื่อง
- [ ] ทดสอบดูรายการเซิร์ฟเวอร์ Start, Stop และส่งคำสั่ง Console ผ่าน Browser
- [ ] ทดสอบติดตั้ง Web Only ลง USB ใหม่ และยืนยันว่าไม่ติดตั้งไฟล์ Desktop Host
- [ ] ทดสอบ Regression ของตัวติดตั้ง Desktop App ที่ต้องทำงานเหมือนเดิม
- [ ] ทดสอบการทำงานจริงบน Windows และไดรฟ์ถอดได้ให้ครบ
- [ ] เผยแพร่ Development Release หลัง Build และตรวจสอบแพ็กเกจผ่าน

</details>

> **เวอร์ชันเป้าหมายระหว่างพัฒนา:** `v0.4.10-dev4` ยังไม่นับว่า Tested and working จนกว่า Build อัตโนมัติและการทดสอบจริงบน Windows จะผ่าน

ดู [CHANGELOG.md](CHANGELOG.md) สำหรับรายการเปลี่ยนแปลงและประวัติเวอร์ชัน

> **ภาษา / Language:** [English](README.md) · [ภาษาไทย](README.th.md)
โปรแกรม Windows สำหรับสร้างและจัดการเซิร์ฟเวอร์ Minecraft Java Edition, Bedrock Edition หรือ Crossplay โดยเลือกตำแหน่งจัดเก็บไฟล์เซิร์ฟเวอร์ได้เอง ทั้งโฟลเดอร์ในคอมพิวเตอร์ ไดรฟ์ภายนอก หรือ USB

<details>
<summary>สถานะปัจจุบัน</summary>

ซอร์สโค้ด Windows ปัจจุบันมี Desktop Host, โปรแกรม USB Automation Agent, แอป Setup แบบไฟล์เดียว และโปรเจกต์ `MISG.WebHost.exe` แยกสำหรับการติดตั้ง Web Only ตัว Setup ดาวน์โหลดแพ็กเกจที่เผยแพร่แล้ว ตรวจสอบค่า SHA-256 และติดตั้งลง USB หรือโฟลเดอร์ใดก็ได้บนคอมพิวเตอร์ที่มีสิทธิ์เขียนไฟล์ MISG สามารถใช้โฟลเดอร์ในไดรฟ์ภายในเครื่องเป็นพื้นที่เก็บข้อมูลได้โดยไม่ต้องมี USB พร้อมรองรับการคัดลอก ซ่อมแซม/อัปเดต และสร้างทางลัดสำหรับการติดตั้งทั้งสองรูปแบบ

ฟีเจอร์เซิร์ฟเวอร์ที่มีโค้ดอยู่ในโปรเจกต์ปัจจุบัน:

- ตั้งค่า Java Server: Vanilla, Paper, Fabric, Purpur, Forge, NeoForge และ Spigot BuildTools พร้อมระบบติดตั้ง Java Runtime แบบพกพา
- ดาวน์โหลดและนำเข้า Official Windows Bedrock Dedicated Server
- ตั้งค่า Java และ Bedrock ร่วมกัน โดยใช้ Java Paper หรือ Fabric พร้อม Geyser และ Floodgate
- ให้ผู้ใช้ยอมรับ Minecraft EULA ด้วยตนเองก่อนสร้าง Java Server
- จัดการโปรไฟล์เซิร์ฟเวอร์ คำสั่ง Console การเริ่ม/หยุด และเปลี่ยนซอฟต์แวร์เซิร์ฟเวอร์
- ค้นหาโปรเจกต์ Modrinth ติดตั้งม็อด/ปลั๊กอิน และตรวจสอบอัปเดตของไฟล์ที่ MISG ติดตามไว้ พร้อมปุ่มเปลี่ยนหน้าผลการค้นหาและรองรับไอคอน WebP
- ระบบ Bedrock Add-ons / Resource Packs ค้นหาผ่าน MCPEDL เลือกดาวน์โหลดได้หลายไฟล์ ติดตั้ง `.mcaddon`/`.mcpack` ตรวจสอบ Manifest/Dependencies และเปิดใช้งานกับ World พร้อมแตกไฟล์ ZIP อย่างปลอดภัย
- หน้า Resource Pack และ Datapack ของ Modrinth มีปุ่มเปลี่ยนหน้าผลการค้นหา
- ใช้ Modrinth API ค้นหา Resource Pack และ Datapack โดย Resource Pack จะนำ URL CDN และ SHA-1 ไปตั้งค่าใน `server.properties` ส่วน Datapack จะติดตั้งลงในโฟลเดอร์ `datapacks` ของ World ที่เลือก
- World Manager ดาวน์โหลด World ได้ทั้ง Java (CurseForge Worlds API โดยผู้ใช้ใส่ API key ซึ่งเก็บไว้เฉพาะ session) และ Bedrock (MCPEDL) พร้อมตรวจสอบไฟล์ ZIP/MCWORLD และติดตั้งลงโฟลเดอร์ World ที่ถูกต้อง
- เพิ่มไอคอนให้ผลลัพธ์จาก API และเมนูคลิกขวาเพื่อเปิดหน้า Description ของ Mod, Plugin, Resource Pack, Datapack, Bedrock Add-on และ World
- เครื่องมือ `server.properties` แบบค้นหาได้ แสดงค่า true/false เป็นตัวเลือก และแก้ไขตัวเลข/ข้อความได้ พร้อมตั้ง `white-list=false` เป็นค่าเริ่มต้นเมื่อยังไม่ได้กำหนด
- สำรองโลกเกม กู้คืน นำเข้า/ส่งออก ZIP และจัดการจำนวนไฟล์สำรอง
- เครื่องมือจัดการ server.properties, ผู้เล่น, Datapack, Resource Pack และหน่วยความจำ Java
- แสดงข้อมูลการทำงาน ตรวจสุขภาพพื้นที่จัดเก็บข้อมูล ตรวจสอบพอร์ต กู้คืนหลังเซิร์ฟเวอร์แครช และตั้งเวลา Restart
- นำเข้าโฟลเดอร์ Java/Bedrock Server ที่มีอยู่แล้ว ทำสำเนาโปรไฟล์ และบันทึก/ใช้ชุดการตั้งค่า `server.properties` แยกตามเซิร์ฟเวอร์
- สำรองโลกอัตโนมัติตามช่วงเวลาที่ตั้งไว้แยกแต่ละเซิร์ฟเวอร์ พร้อมลบไฟล์เก่าตามนโยบาย โดยจะสำรองเมื่อเซิร์ฟเวอร์หยุดทำงานเท่านั้น
- ประวัติผู้เล่นเข้า/ออก ระบบดู Console สดของหลายเซิร์ฟเวอร์ และ World Manager สำหรับนำเข้า/ส่งออก World แบบ ZIP และสลับ World ที่ใช้งาน
- ตั้งค่า Playit และระบบอัตโนมัติสำหรับตรวจจับ USB เริ่มพร้อม Windows และเปิดเซิร์ฟเวอร์ที่เลือกโดยอัตโนมัติ
- ลองดาวน์โหลดซ้ำ ตรวจสอบ Mojang SHA-1 สำหรับ Vanilla Server JAR และบันทึกข้อผิดพลาดจากการถอนการติดตั้ง

รายการข้างต้นหมายถึงมีโค้ดฟีเจอร์อยู่ในซอร์สโค้ด ไม่ได้หมายความว่าทุกฟีเจอร์ผ่านการทดสอบจริงบน Windows แล้ว ปัจจุบัน Bedrock Downloader คำนวณและบันทึกค่า SHA-256 แต่ยังไม่ได้ตรวจเทียบกับ Checksum ที่เชื่อถือได้ซึ่งผู้เผยแพร่ประกาศไว้ และมีระบบดาวน์โหลดต่อจากจุดที่หยุดไว้สำหรับ Java และ Bedrock เมื่อแหล่งดาวน์โหลดรองรับ HTTP Range โดยยังต้องทดสอบการทำงานจริงบน Windows การตั้งค่า Geyser/Floodgate รองรับ Paper และ Fabric ในขณะนี้

**สถานะ Build ปัจจุบัน:** เพิ่มโปรเจกต์ WebHost และแพ็กเกจ Web Only เข้าในชุดพัฒนานี้แล้ว ขณะนี้รอผลตรวจสอบ GitHub Actions สำหรับโค้ดชุดใหม่ ผล Build ที่ผ่านใน Commit เก่ากว่านี้ยังไม่ถือเป็นการยืนยัน WebHost รุ่นนี้

**การทดสอบการทำงานจริง:** ยังต้องทดสอบบน Windows ด้วยเครื่องจริง ได้แก่ การติดตั้ง การสร้างและเปิดเซิร์ฟเวอร์ ตัวติดตั้งซอฟต์แวร์ Bedrock Downloader การกู้คืน Backup, Playit, การ Restart อัตโนมัติ การถอด/เสียบ USB ใหม่ และการถอนการติดตั้ง ยังไม่นับว่าการทดสอบ Windows Runtime เสร็จแล้ว

**ความคืบหน้าเวอร์ชัน 1:** 100% สำหรับขอบเขตฟีเจอร์ที่กำหนดไว้ (31/31 รายการที่มีการ Implement ใน Source Code) ตัวเลขนี้ไม่ใช่ผลการทดสอบหรือการยืนยันความพร้อมเผยแพร่ การทดสอบจริงบน Windows และ USB ยังต้องทำแยกต่างหาก โหมด LAN Web Only, ตัวเลือกติดตั้งผ่าน Browser, ระบบยืนยันตัวตน LAN และ Web Host ที่เลือกพอร์ตอัตโนมัติ เป็นงานแยกจากขอบเขต v1 ที่ทำเสร็จแล้ว และยังไม่นับรวมในเปอร์เซ็นต์ 31/31 รายการ โดยจะแสดงความคืบหน้าแยกในตารางจนกว่าจะ Implement เสร็จ

**สถานะ Release:** Workflow เตรียมไว้ให้เผยแพร่ GitHub Release เมื่อ Push Version Tag แล้ว การ Build ผ่านใน PR ไม่ได้หมายความว่ามีการเผยแพร่ Release แล้ว

</details>

<details>
<summary>ขอบเขตแพลตฟอร์มและโครงสร้าง Repository</summary>

MISG จะพัฒนาและเก็บโค้ดทั้งหมดไว้ใน Repository เดียว โดยรุ่นปัจจุบันรองรับ **Windows เท่านั้น** โค้ดแอป Windows ทั้งหมดจะอยู่ในโฟลเดอร์ `Windows/` ได้แก่ `MISG.Host`, `MISG.WebHost`, `MISG.Agent` และ `MISG.Setup` ส่วน Build Workflow และเอกสารยังอยู่ที่โฟลเดอร์หลักของ Repository

Linux เป็นแพลตฟอร์มที่อาจเพิ่มในอนาคต เมื่อเริ่มพัฒนา Linux ให้เพิ่มเป็นส่วนแยกภายใน Repository เดิม นำโค้ดจัดการเซิร์ฟเวอร์ที่ไม่ขึ้นกับระบบปฏิบัติการมาใช้ร่วมกันหรือแยกเป็นส่วนกลางเท่าที่เหมาะสม ส่วนตัวติดตั้ง การจัดการ Process ระบบไฟล์ และการเชื่อมต่อกับ Desktop ให้แยกตามแพลตฟอร์ม อย่าสร้างไฟล์ Linux เปล่า ๆ หรือระบุว่ารองรับ Linux จนกว่าจะพัฒนาและทดสอบจริง

ขณะนี้ยังไม่มีแผนรองรับ macOS ส่วน iOS และ iPadOS เป็นแพลตฟอร์มแอปแยกต่างหาก ไม่ได้อยู่ในขอบเขตของแอปจัดการเซิร์ฟเวอร์ Windows รุ่นปัจจุบัน

</details>

<details>
<summary>ความต้องการของระบบ</summary>

<details>
<summary>พื้นที่จัดเก็บข้อมูล (USB หรือไดรฟ์ภายในเครื่อง)</summary>

| ความจุ USB | คำแนะนำ |
|---|---|
| พื้นที่ว่าง 2 GB | ขั้นต่ำเบื้องต้นสำหรับตัวแอปและเซิร์ฟเวอร์ใหม่ขนาดเล็กหนึ่งเซิร์ฟเวอร์ การตั้งค่าที่ใหญ่กว่านี้อาจต้องใช้พื้นที่เพิ่ม |
| พื้นที่ว่าง 8 GB ขึ้นไป | แนะนำสำหรับใช้งานทั่วไปและเก็บข้อมูลโลกเกม |
| พื้นที่ว่าง 16 GB ขึ้นไป | เหมาะที่สุดสำหรับ Java และ Bedrock หลายโปรไฟล์ โลกขนาดใหญ่ ม็อด ปลั๊กอิน และข้อมูลสำรอง |

ตัวติดตั้งจะแสดงคำแนะนำเรื่องพื้นที่ก่อนติดตั้ง ตัวเลขนี้เป็นแนวทางของพื้นที่ว่าง ไม่ได้รับประกันว่าเซิร์ฟเวอร์ทุกรูปแบบจะใช้พื้นที่เพียงเท่านี้

แนะนำ USB 3.0 หรือเร็วกว่า หากมีโลกเกมขนาดใหญ่และมีการเขียนข้อมูลบ่อย ควรใช้ Portable SSD

</details>

<details>
<summary>คอมพิวเตอร์ที่ใช้เปิดเซิร์ฟเวอร์</summary>

| อุปกรณ์ | ขั้นต่ำ | แนะนำ |
|---|---|---|
| ระบบปฏิบัติการ | Windows 10/11 แบบ 64-bit | Windows 11 แบบ 64-bit |
| CPU | 2 คอร์รุ่นใหม่ | 4 คอร์หรือดีกว่า |
| RAM | 4 GB | 8–16 GB |
| พื้นที่จัดเก็บ | USB ที่มีพื้นที่ว่าง | USB 3.0 หรือ Portable SSD |
| เครือข่าย | อินเทอร์เน็ตหรือเครือข่ายภายในที่เสถียร | Ethernet แบบสาย |

</details>

</details>

<details>
<summary>ดาวน์โหลดและติดตั้ง</summary>

1. ดาวน์โหลดเฉพาะไฟล์ `MISG.Setup.exe` จาก GitHub Actions Artifact รุ่นล่าสุด หรือ GitHub Release ที่เผยแพร่แล้ว
2. เปิด `MISG.Setup.exe` บนคอมพิวเตอร์ Windows x64
3. เลือก USB หรือโฟลเดอร์บนคอมพิวเตอร์ แล้วกด **Download and Install**
4. โปรแกรมจะดาวน์โหลดและตรวจสอบแพ็กเกจโดยอัตโนมัติ โดยใช้โฟลเดอร์ชั่วคราวบนคอมพิวเตอร์และลบออกหลังติดตั้ง
5. เปิด MISG จาก USB หรือใช้ทางลัดที่เลือกไว้

ตัวติดตั้งแบบเริ่มต้นต้องมี GitHub Release ที่เผยแพร่แล้ว เพื่อให้ค้นหาแพ็กเกจรุ่นล่าสุดได้ และต้องเชื่อมต่ออินเทอร์เน็ตในระหว่างดาวน์โหลดครั้งแรก โดยปกติไม่ต้องใช้สิทธิ์ Administrator หากโฟลเดอร์ปลายทางอนุญาตให้เขียนไฟล์ได้

</details>

<details>
<summary>โครงสร้างพื้นที่จัดเก็บเซิร์ฟเวอร์</summary>

โปรแกรมและข้อมูลจะถูกเก็บไว้ในตำแหน่งที่คุณเลือก ซึ่งอาจเป็นโฟลเดอร์ในคอมพิวเตอร์ ไดรฟ์ภายนอก หรือ USB:

```text
MISG/
  MISG.Host.exe (ติดตั้ง Desktop App)
  MISG.WebHost.exe (ติดตั้ง Web Only)
  MISG-PORTABLE.ID
  data/
    profiles/
    runtimes/
    backups/
    logs/
    config/
```

หากใช้ไดรฟ์แบบถอดได้ ให้หยุดเซิร์ฟเวอร์และรอให้โปรแกรมปิดการทำงานก่อนถอดไดรฟ์อย่างปลอดภัย

</details>

<details>
<summary>ซอฟต์แวร์เซิร์ฟเวอร์</summary>

- **Java:** ดาวน์โหลด Vanilla, Paper หรือ Fabric พร้อม Java Runtime ที่ตรงกับเวอร์ชัน
- **Bedrock:** นำเข้าโฟลเดอร์ Bedrock Dedicated Server ที่แตกไฟล์แล้ว
- **ทั้งสองแบบ:** สร้างโปรไฟล์ Java แบบ Paper หรือ Fabric และติดตั้ง Geyser กับ Floodgate เพื่อรองรับผู้เล่น Bedrock

MISG ไม่ได้รวมไฟล์เซิร์ฟเวอร์ Minecraft ไว้ในตัว ผู้ใช้ต้องดาวน์โหลดซอฟต์แวร์เซิร์ฟเวอร์จากผู้เผยแพร่อย่างเป็นทางการและปฏิบัติตามเงื่อนไขการใช้งาน

</details>

<details>
<summary>เครือข่ายและ Playit</summary>

เซิร์ฟเวอร์สามารถเปิดให้เครื่องอื่นในเครือข่ายเดียวกันเชื่อมต่อได้ การตั้งค่า Port Forwarding ของเราเตอร์ไม่ได้ทำโดยอัตโนมัติ ส่วนการแนะนำ Playit เป็นบริการจากบุคคลที่สาม ผู้ใช้ยังต้องลงชื่อเข้าใช้และตั้งค่า Tunnel ของตนเอง Windows Firewall อาจถามสิทธิ์เมื่อเริ่มเซิร์ฟเวอร์

**โหมด Web Only:** คอมพิวเตอร์ Windows ที่เสียบ USB และรันเซิร์ฟเวอร์จะเปิดโปรเซส `MISG.WebHost.exe` แยกจาก Desktop Host โดยไม่เปิดหน้าต่างแอปหลัก หน้าต่าง WebHost ขนาดเล็กจะแสดง URL ภายใน, Port และ PIN พร้อมปุ่มคัดลอก หากเปิดซ้ำจะเรียกหน้าต่างแรกขึ้นมาแทนการเปิด Listener ซ้ำ แต่ละ Session จะสร้าง PIN ใหม่และเลือก Port ที่ไม่ซ้ำกับ Session ก่อนหน้า อุปกรณ์อื่นใน LAN ที่เชื่อถือได้สามารถใช้ Browser เพื่อดูรายการเซิร์ฟเวอร์ สั่ง Start/Stop และส่งคำสั่ง Console ได้ ระบบใช้ HTTP จึงควรใช้เฉพาะ LAN ที่เชื่อถือได้ ห้ามเปิดเผยต่อ Internet โค้ดใหม่ยังรอการตรวจสอบ Build และการทดสอบจริงบน Windows/LAN

</details>

<details>
<summary>การ Build</summary>

รันคำสั่งเหล่านี้จากโฟลเดอร์หลักของ Repository ด้วย PowerShell:

```powershell
dotnet publish Windows/MISG.Host/MISG.Host.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish Windows/MISG.WebHost/MISG.WebHost.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish Windows/MISG.Agent/MISG.Agent.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish Windows/MISG.Setup/MISG.Setup.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o setup-publish
```

</details>

<details>
<summary>แผนพัฒนาต่อ</summary>

**แผนการพัฒนาและตรวจสอบ**

รายการด้านล่างแสดงสถานะการ Implement และการทดสอบ โดยเปอร์เซ็นต์ความคืบหน้าโครงการจะแสดงเพียงค่าเดียวที่ด้านบนของ README

- [x] โครงสร้างแอป Windows Host, Automation Agent และ Setup
- [x] โครงสร้างจัดเก็บข้อมูลแบบ Portable ในโฟลเดอร์ที่ผู้ใช้เลือก และระบบโปรไฟล์เซิร์ฟเวอร์
- [x] ตัวติดตั้ง Bootstrap ไฟล์เดียว พร้อมตรวจสอบ SHA-256 ของแพ็กเกจ
- [x] คัดลอก USB ไป USB ซ่อมแซม/อัปเดต และทางลัดที่ค้นหาอักษรไดรฟ์ใหม่ได้
- [x] ตั้งค่า Java Vanilla, Paper และ Fabric พร้อม Java Runtime แบบพกพา
- [x] เส้นทางติดตั้ง Purpur, Forge, NeoForge และ Spigot
- [x] ระบบดาวน์โหลด/นำเข้า Official Windows Bedrock Dedicated Server
- [x] ตั้งค่า Java และ Bedrock ร่วมกันด้วย Geyser และ Floodgate สำหรับ Paper/Fabric
- [x] ให้ยอมรับ EULA ก่อนสร้าง Java Server
- [x] เริ่ม/หยุดเซิร์ฟเวอร์ Console และจัดการโปรไฟล์ รวมถึง Software Manager
- [x] นำเข้าโฟลเดอร์ Java/Bedrock Server ที่มีอยู่แล้วลงในพื้นที่ MISG แบบพกพา
- [x] บันทึก แสดงรายการ ใช้ และลบชุดการตั้งค่า server.properties แยกตามเซิร์ฟเวอร์
- [x] สำรองโลกอัตโนมัติตามช่วงเวลาแยกแต่ละเซิร์ฟเวอร์ พร้อมระบบเก็บไฟล์สำรองล่าสุด
- [x] ประวัติผู้เล่นเข้า/ออก และระบบดู Console สดของหลายเซิร์ฟเวอร์
- [x] World Manager สำหรับนำเข้า/ส่งออก World แบบ ZIP สลับ World และดาวน์โหลด World สำหรับ Java/Bedrock
- [x] ไอคอนผลลัพธ์ API และเมนูคลิกขวาเปิดหน้า Description ใน Browser ต่าง ๆ
- [x] ค้นหา Modrinth ติดตั้ง Add-on และตรวจสอบอัปเดตของ Add-on ที่ติดตามไว้
- [x] สำรองโลกเกม กู้คืน นำเข้า/ส่งออก ZIP และจัดการจำนวน Backup
- [x] เครื่องมือแก้ไข server.properties
- [x] Player Manager และเครื่องมือจัดการ Datapack/Resource Pack สำหรับ Java
- [x] ตั้งค่าหน่วยความจำ Java และแสดงข้อมูลการทำงานของเซิร์ฟเวอร์
- [x] ตัวเลือกกู้คืนหลังเซิร์ฟเวอร์แครชและตั้งเวลา Restart
- [x] ตั้งค่า Playit และเชื่อมต่ออัตโนมัติได้ตามตัวเลือก
- [x] ตรวจจับ USB และเริ่มทำงานพร้อม Windows
- [x] ตรวจสุขภาพ USB และตรวจสอบพอร์ตของเซิร์ฟเวอร์
- [x] ลองดาวน์โหลดซ้ำและตรวจสอบ Mojang SHA-1 สำหรับ Vanilla Server JAR
- [x] บันทึกข้อผิดพลาดจากการถอนการติดตั้ง
- [x] Windows CI Build, Publish, สร้าง Artifact และ Workflow สำหรับ Release จาก Tag
- [x] เอกสารภาษาอังกฤษและภาษาไทยแยกกัน พร้อมหัวข้อพับ/ขยายได้
- [x] ดาวน์โหลดต่อจากจุดที่หยุดไว้ สำหรับแหล่งดาวน์โหลดที่รองรับ HTTP Range
- [x] Bedrock MCPEDL Add-on/Resource Pack Browser เลือกดาวน์โหลดหลายไฟล์ ติดตั้งแพ็กอย่างปลอดภัย และเปิดใช้งานใน World
- [x] WebHost แยกจาก Desktop App พร้อมหน้าต่างควบคุมขนาดเล็ก Single Instance, PIN ต่อ Session และ Port ใหม่
- [x] Web Dashboard API สำหรับดูเซิร์ฟเวอร์ Start/Stop และส่งคำสั่ง Console
- [x] ตัวติดตั้ง Web Only แยกแพ็กเกจและเลือกติดตั้งผ่าน Setup
- [ ] ทดสอบติดตั้ง Web Only, Single Instance, การเปลี่ยน PIN/Port และ Browser จากอุปกรณ์อื่นใน LAN
- [ ] ตรวจสอบ Bedrock และไฟล์เซิร์ฟเวอร์จากผู้พัฒนาภายนอกด้วย Checksum/Signature ที่เชื่อถือได้เมื่อมีให้
- [ ] ทดสอบ Windows จริงให้ครบทั้งติดตั้ง สร้างเซิร์ฟเวอร์ เปิดใช้งาน เปลี่ยนซอฟต์แวร์ Backup, Playit และระบบอัตโนมัติ
- [ ] ทดสอบการพกพา USB ระหว่างคอมพิวเตอร์หลายเครื่อง การเปลี่ยนอักษรไดรฟ์ การถอด/เสียบใหม่ และการถอนการติดตั้ง
- [ ] เพิ่มระบบจัดการ Server จากระยะไกลสำหรับอุปกรณ์ที่ได้รับอนุญาตอย่างปลอดภัย

</details>

<details>
<summary>ข้อจำกัดความรับผิดชอบ</summary>

MISG Minecraft Server Manager เป็นโปรเจกต์ชุมชนอิสระ ไม่ได้เป็นพันธมิตรหรือได้รับการรับรองจาก Mojang หรือ Microsoft ชื่อ Minecraft เป็นเครื่องหมายการค้าของ Microsoft

</details>

