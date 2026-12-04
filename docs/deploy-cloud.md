# เอา LinguaChat ขึ้นเว็บฟรี ให้เพื่อนใช้จากมือถือได้จริง

ผลลัพธ์: ได้ลิงก์ `https://linguachat-xxxx.onrender.com` ส่งให้เพื่อน เปิดจากมือถือหรือคอมที่ไหนก็ได้ ทุกคนใช้ฐานข้อมูลเดียวกัน จึงแอดเพื่อนและแชทกันได้จริง เพิ่มไอคอนไว้บนหน้าจอโทรศัพท์ได้เหมือนแอป

ใช้บริการฟรี 3 ตัว สมัครด้วยบัญชี GitHub บัญชีเดียวได้ทั้งหมด:

| บริการ | ใช้ทำอะไร | ฟรีแค่ไหน |
|---|---|---|
| **GitHub** | เก็บโค้ด ให้ Render ดึงไป build | ฟรี (ตั้ง repo เป็น Private ได้) |
| **Neon** (neon.com) | ฐานข้อมูล PostgreSQL: บัญชี ข้อความ รูป | 1 GB ต่อโปรเจค ไม่หมดอายุ |
| **Render** (render.com) | รันตัวแอป (Domain + Presentation Layer) | 750 ชม./เดือน พอเปิดได้ทั้งเดือน |

ใช้เวลาประมาณ 20–30 นาที ทำครั้งเดียว

---

## ขั้นที่ 1: เอาโค้ดขึ้น GitHub

1. สมัคร/ล็อกอิน https://github.com
2. กด **New repository** ตั้งชื่อ `linguachat` เลือก **Private** ไม่ต้องติ๊ก Add README แล้วกด Create
3. เปิด PowerShell ที่โฟลเดอร์โปรเจค แล้วรันทีละบรรทัด (เปลี่ยน `<ชื่อ GitHub>` เป็นของคุณ)

```powershell
cd C:\sasd
git init
git add .
git commit -m "LinguaChat"
git branch -M main
git remote add origin https://github.com/<ชื่อ GitHub>/linguachat.git
git push -u origin main
```

ครั้งแรกจะมีหน้าต่างให้ล็อกอิน GitHub

## ขั้นที่ 2: สร้างฐานข้อมูลบน Neon

1. เข้า https://neon.com กด **Sign up** เลือก Continue with GitHub
2. สร้าง project ตั้งชื่อ `linguachat` · Postgres version **17** · Region **AWS Asia Pacific (Singapore)**
3. กดปุ่ม **Connect** คัดลอก connection string ที่ขึ้นต้นด้วย `postgresql://...` เก็บไว้ (มีรหัสผ่านอยู่ข้างใน อย่าส่งให้ใคร)

ไม่ต้องสร้างตารางเอง แอปสร้างให้ตอนเปิดครั้งแรก (EF Migrations)

## ขั้นที่ 3: เปิดแอปบน Render

1. เข้า https://render.com กด **Get Started** เลือก GitHub
2. กด **New +** → **Blueprint** → เชื่อม GitHub แล้วเลือก repo `linguachat`
3. Render อ่านไฟล์ `render.yaml` ในโปรเจค แล้วถามค่า 2 ช่อง
   - `DATABASE_URL` → วาง connection string จาก Neon
   - `Translation__MyMemoryEmail` → ใส่อีเมลของคุณ (โควต้าแปลภาษาเพิ่มจาก ~5,000 เป็น ~50,000 ตัวอักษร/วัน) หรือเว้นว่างก็ได้
   - `Jwt__Key` Render สุ่มให้เอง ไม่ต้องทำอะไร
4. กด **Apply** รอ build ประมาณ 5–10 นาที จนขึ้น **Live**
5. กดลิงก์ `https://linguachat-xxxx.onrender.com` ด้านบน แล้วส่งลิงก์นี้ให้เพื่อน

## ขั้นที่ 4: ติดตั้งบนมือถือ (เหมือนแอป)

- **iPhone:** เปิดลิงก์ใน Safari → ปุ่มแชร์ → **Add to Home Screen**
- **Android:** เปิดลิงก์ใน Chrome → เมนู ⋮ → **Add to Home screen** หรือ **Install app**

จะได้ไอคอน 🌏 บนหน้าจอ กดแล้วเปิดเต็มจอแบบไม่มีแถบเบราว์เซอร์

---

## แก้โค้ดแล้วอัปเดต

```powershell
cd C:\sasd
git add .
git commit -m "แก้อะไร"
git push
```

Render เห็นว่ามีโค้ดใหม่ แล้ว build และเปิดเวอร์ชันใหม่ให้เอง ข้อมูลใน Neon ไม่หาย

## ข้อจำกัดของแบบฟรี (ควรรู้)

- **ไม่มีคนใช้ 15 นาที แอปจะหลับ** คนแรกที่เปิดหลังจากนั้นต้องรอประมาณ 1 นาที แล้วจะเร็วปกติ
- **ไม่มีแจ้งเตือนแบบ LINE** ต้องเปิดแอปถึงจะเห็นข้อความใหม่ (ระบบดึงข้อความทุก 2 วินาทีตอนเปิดอยู่)
- **ฐานข้อมูล 1 GB** ข้อความเป็นแสนข้อความก็ไม่เต็ม แต่รูปกินที่ (รูปละไม่เกิน 5 MB)
- **โควต้าแปลภาษาใช้ร่วมกันทั้งแอป** ถ้าเกินวันนั้น จะเห็นข้อความต้นฉบับแทนคำแปล
- ข้อมูลทั้งหมดเก็บที่ Neon และ Render (บริษัทต่างประเทศ) ส่วนข้อความที่ต้องแปลถูกส่งไปที่ Google Translate และ MyMemory อย่าใช้คุยเรื่องลับ

## ถ้ามีปัญหา

| อาการ | แก้ |
|---|---|
| Render build ไม่ผ่าน | ดูที่แท็บ **Logs** ใน Render บรรทัดสีแดงจะบอกสาเหตุ |
| ขึ้นว่าเชื่อมฐานข้อมูลไม่ได้ | ตรวจว่า `DATABASE_URL` ใน Render → Environment คัดลอกมาครบ ขึ้นต้นด้วย `postgresql://` |
| ขึ้นว่าต้องตั้ง `Jwt__Key` | ไปที่ Render → Environment เพิ่ม `Jwt__Key` เป็นข้อความสุ่มยาวๆ (อย่างน้อย 32 ตัวอักษร) |
| เปิดแล้วรอนาน | แอปหลับอยู่ รอประมาณ 1 นาที |

> รันบนเครื่องตัวเองยังใช้ `start.bat` / `start.command` / `start.sh` ได้เหมือนเดิม ไม่ต้องใช้ Neon หรือ Render
