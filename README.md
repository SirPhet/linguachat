# 🌏 LinguaChat — คุยคนละภาษา แต่เข้าใจกันทุกคำ

Messenger App (โจทย์ A) ที่**แปลทุกข้อความเป็นภาษาของผู้อ่านอัตโนมัติ**
คุณพิมพ์ภาษาไทย → เพื่อนญี่ปุ่นเห็นเป็นภาษาญี่ปุ่น → เพื่อนเกาหลีในกลุ่มเดียวกันเห็นเป็นภาษาเกาหลี

ต่อยอดไอเดียจากโปรเจคบน Devpost เช่น Chatlas (แชทกลุ่มแปลภาษา) และ HayLingo (อันดับ 1 Facebook Messaging Hackathon — คู่หูฝึกภาษา)

## ฟีเจอร์

| ประเภท | ฟีเจอร์ |
|---|---|
| ขั้นต่ำตามโจทย์ | สมัคร/ล็อกอิน · ส่ง-รับข้อความ 1:1 · Friend list (ค้นหา, ส่งคำขอ, ตอบรับ/ปฏิเสธ, ลบเพื่อน) |
| เพิ่มเติมตามโจทย์ | ส่งรูปภาพ · สติกเกอร์ · แชทกลุ่ม (เพิ่มสมาชิก/ออกจากกลุ่ม) · Unsend |
| **จุดเด่น** | 🌏 แปลข้อความอัตโนมัติเป็นภาษาของผู้อ่านแต่ละคน · 👀 ดูก่อนส่งว่าเพื่อนจะเห็นคำแปลว่าอะไร · 🔁 กดดูข้อความต้นฉบับได้ · ⭐ สมุดคำศัพท์ (บันทึกประโยคจากแชทไว้ฝึกภาษา) · เปลี่ยนภาษาแล้วข้อความเก่าแปลใหม่ทันที |
| อื่น ๆ | อ่านแล้ว (Read receipt) · จำนวนข้อความที่ยังไม่อ่าน · รูปโปรไฟล์ · Dark mode · ใช้บนมือถือได้ |

## Technology (ตามที่โจทย์กำหนด)

| Layer | ใช้ | โฟลเดอร์ |
|---|---|---|
| Presentation Layer | React 18 + Vite | `frontend/` |
| Domain Layer | ASP.NET Core 10 Web API (REST) | `backend/LinguaChat.Api/` (Controllers + Services) |
| Data Access Layer | Entity Framework Core 10 (Code-First + Migrations) | `backend/LinguaChat.Data/` |
| Database | PostgreSQL 17 (รันผ่าน Docker) | `docker-compose.yml` |
| แปลภาษา | Google Translate (ฟรี) สำรองด้วย MyMemory API (ไม่ต้องใช้ key ทั้งคู่) | `Services/Translation.cs` |

## วิธีรัน

**แบบง่าย:** ติดตั้ง [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) กับ [Docker Desktop](https://www.docker.com/products/docker-desktop/) แล้วเปิดไฟล์ตาม OS ระบบเปิดฐานข้อมูล, เซิร์ฟเวอร์ และเบราว์เซอร์ให้เอง

| OS | เปิดโปรแกรม | คู่มือ |
|---|---|---|
| Windows | ดับเบิลคลิก `launchers/windows/start.bat` | [START-HERE](launchers/windows/START-HERE.txt) |
| macOS | ดับเบิลคลิก `launchers/mac/start.command` | [START-HERE](launchers/mac/START-HERE.txt) |
| Linux | `./launchers/linux/start.sh` | [START-HERE](launchers/linux/START-HERE.txt) |

**ขึ้นเว็บให้เพื่อนใช้จริง (ฟรี):** ดู [docs/deploy-cloud.md](docs/deploy-cloud.md) ใช้ Render + Neon ได้ลิงก์ที่เปิดจากมือถือได้ และเพิ่มไอคอนไว้บนหน้าจอได้เหมือนแอป

**ทำชุดส่งเพื่อน:** `python tools/make_dist.py` จะได้ `dist/LinguaChat-Windows.zip`, `-Mac.zip`, `-Linux.zip` (แต่ละชุดมีไฟล์เปิดโปรแกรมอยู่ในโฟลเดอร์หลักเลย)

**แบบทีละขั้น** (ต้องมี Node.js 20+ เพิ่ม ถ้าจะ build หน้าเว็บเอง):

**1) เปิดฐานข้อมูล PostgreSQL**
```powershell
docker compose up -d
```

**2) Build หน้าเว็บ (ทำครั้งแรก หรือเมื่อแก้ frontend)**
```powershell
cd frontend; npm install; npm run build
```

**3) รัน API** (ตารางในฐานข้อมูลจะถูกสร้างอัตโนมัติจาก EF Migrations)
```powershell
cd backend/LinguaChat.Api; dotnet run
```

เปิด **http://localhost:5101** แล้วสมัคร 2 บัญชีคนละภาษา (เช่น เปิดอีกบัญชีในหน้าต่าง Incognito) แอดเพื่อนกัน แล้วเริ่มคุยได้เลย

> **ตอนพัฒนาหน้าเว็บ:** รัน `npm run dev` ใน `frontend/` แล้วเปิด http://localhost:5173 (แก้โค้ดแล้วหน้าเว็บรีเฟรชเอง โดยเรียก API ที่ 5101 ผ่าน proxy)

## การตั้งค่า (`backend/LinguaChat.Api/appsettings.json`)

| Key | ความหมาย |
|---|---|
| `ConnectionStrings:Default` | การเชื่อมต่อ PostgreSQL |
| `Translation:Provider` | `Auto` (ค่าเริ่มต้น: Azure ถ้าใส่ key → Google → MyMemory), `Azure`, `Google`, `MyMemory` หรือ `None` (ปิดการแปล ใช้ตอนไม่มีเน็ต) |
| `Chat:UnsendWindowMinutes` | Unsend ได้ภายในกี่นาที (ค่าเริ่มต้น 1440 = 24 ชม.) |
| `Jwt:Key` | กุญแจเซ็น token — **ต้องเปลี่ยนถ้าจะใช้งานจริง** |

ข้อจำกัดของ MyMemory แบบฟรี: ประมาณ 5,000 ตัวอักษร/วัน/IP ซึ่งบน Render ที่ใช้ IP ร่วมกับเว็บอื่นจะหมดเร็ว จึงใช้ Google เป็นตัวหลัก ส่วน Google แบบฟรีไม่ใช่ API ทางการ อาจโดนจำกัดได้ ถ้าทุกตัวแปลไม่ได้ ข้อความจะแสดงต้นฉบับแทน (ระบบไม่พัง) เปิด `/api/translate/status` เพื่อดูว่าบนเซิร์ฟเวอร์ตัวไหนใช้ได้และพังเพราะอะไร ถ้าต้องการให้เสถียร ใส่ `Translation:AzureKey` (Azure Translator แผนฟรี F0) ถ้าต้องการแปลเยอะกว่านี้ ให้เขียน class ใหม่ที่ implement `ITranslator` (เช่น DeepL, Azure, Google) แล้วลงทะเบียนใน `Program.cs` โดยไม่ต้องแก้ส่วนอื่น
ข้อความที่จะแปลถูกส่งไปที่บริการแปลภาษาภายนอก ถ้าไม่ต้องการ ให้ตั้ง `Translation:Provider` เป็น `None`

## เอกสารออกแบบระบบ

ดู [docs/design.md](docs/design.md) — Use Case, ERD, Business Rules, Sequence Diagram, REST API ทั้งหมด

## โครงสร้างโปรเจค

```
sasd/
├─ docker-compose.yml           PostgreSQL
├─ docs/design.md               เอกสาร SA&D
├─ frontend/                    Presentation Layer (React)
│  └─ src/  App.jsx · ChatView.jsx · api.js · ui.jsx · styles.css
└─ backend/
   ├─ LinguaChat.Api/           Domain Layer (REST API)
   │  ├─ Controllers/           รับ HTTP request → เรียก Service
   │  ├─ Services/              Business logic + Business rules
   │  ├─ Dtos/                  รูปแบบข้อมูลที่รับ/ส่งผ่าน API
   │  └─ Program.cs             ตั้งค่าระบบ
   └─ LinguaChat.Data/          Data Access Layer (EF Core)
      ├─ Entities/              ตาราง (Code-First)
      ├─ AppDbContext.cs        Mapping + Index + Relationship
      └─ Migrations/            ประวัติการเปลี่ยนแปลง schema
```
