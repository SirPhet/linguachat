# บทพูดนำเสนอ LinguaChat (5 คน)

เวลารวมประมาณ 15 นาที + ถาม-ตอบ · คนละ 3 นาที

| คน | สไลด์ | เรื่อง |
|---|---|---|
| คนที่ 1 | 1–5 | เปิด · แอปทำอะไร · **Use Case Diagram & Use Case Text** |
| คนที่ 2 | 6–9 | **C4 Container** · 3 Layer · Presentation Layer |
| คนที่ 3 | 10–13 | **REST API** · Business rules ใน Service · Translation |
| คนที่ 4 | 14–18 | Data Access · **ER Diagram · Table Design** · DTO |
| คนที่ 5 | 19–22 | Flow ส่งข้อความ · Deploy ขึ้น Cloud (+ demo) · สรุป |

> **วิธีใช้:** ไม่ต้องท่อง อ่านให้เข้าใจแล้วพูดแบบเล่าให้เพื่อนฟัง ศัพท์เฉพาะพูดตามเดิม ไม่ต้องแปลเป็นไทย ใครพูด "ค่ะ" ก็เปลี่ยนเอง ตอนพูดให้ชี้สไลด์ตามไปด้วย

---

## คนที่ 1 — เปิดเรื่อง + Use Case (สไลด์ 1–5)

**สไลด์ 1 · หน้าปก**
> สวัสดีครับ กลุ่มเราทำโจทย์ A Messenger App ชื่อ **LinguaChat** ครับ
> วันนี้จะเล่า 4 เรื่องตามที่อาจารย์ให้มา คือ Use Case, C4 Container Diagram, REST API แล้วก็ ER Diagram กับ Table Design

**สไลด์ 2 · ระบบของเรา**
> LinguaChat คือแอปแชทที่ translate ให้อัตโนมัติครับ
> เช่น เพื่อนญี่ปุ่นพิมพ์ภาษาญี่ปุ่นมา เราก็เห็นเป็นภาษาไทยเลย ไม่ต้องไปแปลเอง
> นอกจากแชทแล้ว ก็มี Friend list ส่งรูป ส่งสติกเกอร์ Group chat แล้วก็ Unsend ได้ เหมือน LINE เลยครับ

**สไลด์ 3 · Use Case Diagram**
> Use Case Diagram นี้บอกว่า actor แต่ละแบบทำอะไรในระบบได้บ้างครับ มีอยู่ 3 actor
> **Guest** คือคนที่ยังไม่ login ทำได้แค่ register กับ login
> **User** คือคนที่ login แล้ว ทำ use case ได้เกือบทุกอย่าง
> **Group Admin** คือ User ที่มีสิทธิ์เพิ่ม ดูลูกศรหัวสามเหลี่ยม อันนี้คือ generalization ทำได้ทุกอย่างที่ User ทำ แล้วเพิ่มสมาชิกเข้ากลุ่มได้
> ส่วน use case สีฟ้า 3 อัน ทุกอันต้อง translate เลยมี «include» ไปที่ "แปลข้อความ" ซึ่งเรียก Translation Service ข้างนอกครับ

**สไลด์ 4 · Use Case Text: UC10 ส่งข้อความ**
> อันนี้คือ Use Case Text ของ UC10 ส่งข้อความครับ
> **Pre-condition** คือต้อง login แล้ว และเป็นสมาชิกของห้องแชทนั้น
> **Main flow** พิมพ์ภาษาอะไรก็ได้ กดส่ง ระบบเช็ค business rules, detect ภาษา, save ลง database แล้ว translate ให้ทุกคนในห้อง เพื่อนเห็นภายใน 2 วินาที
> **Alternative flow** เช่น ข้อความว่างหรือยาวเกิน 2,000 ตัวอักษร หรือ Translation Service ล่ม ข้อความก็ยังส่งได้ แค่เพื่อนจะเห็นต้นฉบับไปก่อน

**สไลด์ 5 · Use Case Text: แอดเพื่อน และ Unsend**
> ซ้ายคือแอดเพื่อน ค้น username กดเพิ่ม Friendship จะเป็น Pending อีกฝ่ายกดรับก็เป็น Accepted ครับ
> ขวาคือ Unsend ทำได้แค่ข้อความของตัวเอง และต้องไม่เกิน 24 ชั่วโมง
> Unsend แล้วทุกคนในห้องจะเห็นว่า "ข้อความถูกยกเลิกแล้ว" ถ้าผิดเงื่อนไข ระบบตอบ error 403, 400 หรือ 409

**ส่งต่อ:** "ต่อไป [ชื่อคนที่ 2] จะเล่าว่าข้างในระบบมี container อะไรบ้างครับ"

---

## คนที่ 2 — C4 + 3 Layer + Presentation (สไลด์ 6–9)

**สไลด์ 6 · C4 Container Diagram**
> อันนี้คือ C4 Container Diagram บอกว่าระบบเรามีกี่ container ครับ
> มี 3 container: **Web Application** ที่ทำด้วย React, **API Application** ที่ทำด้วย ASP.NET Core ซึ่ง business rules อยู่ตรงนี้ทั้งหมด แล้วก็ **Database** คือ PostgreSQL
> กล่องสีเทาคือ External System คือ Translation API ของ MyMemory
> บนลูกศรบอกว่าคุยกันยังไง เช่น Web App เรียก API เป็น JSON ผ่าน HTTPS แนบ JWT ไปด้วย

**สไลด์ 7 · ภาพรวม 3 Layer**
> ถ้าดูในโค้ด เราแบ่งเป็น 3 Layer ตามโจทย์ครับ
> **Presentation** คือ React · **Domain** คือ ASP.NET Core REST API · **Data Access** คือ Entity Framework ที่คุยกับ PostgreSQL
> แต่ละ Layer คุยได้แค่กับ Layer ที่ติดกัน ไม่มีข้าม Layer

**สไลด์ 8 · ทำไมต้องแยก Layer**
> ทำไมต้องแยก Layer? มี 3 เหตุผลครับ
> หนึ่ง **แยกหน้าที่ชัด** แก้ UI ก็ไม่กระทบ business rules
> สอง **เปลี่ยนชิ้นส่วนได้** อยากทำ mobile app ก็เรียก REST API ตัวเดิมได้เลย
> สาม **แบ่งงานได้** คนทำ Frontend กับ Backend ตกลง API กันแล้วทำพร้อมกันได้

**สไลด์ 9 · Presentation Layer**
> Presentation Layer ทำด้วย React ครับ แบ่งหน้าจอเป็น component
> หน้าที่มีแค่แสดงผลกับรับ input อยากได้ข้อมูลก็เรียก REST API ผ่าน `api.js` แนบ JWT token ทุก request
> แล้วก็ polling ทุก 2 วินาทีเพื่อเช็คข้อความใหม่
> Presentation ไม่มี business rules เลย เช่นปุ่ม Unsend ก็โชว์ตามค่า `canUnsend` ที่ server ส่งมา

**ส่งต่อ:** "แล้ว React เรียก API อะไรบ้าง [ชื่อคนที่ 3] เล่าต่อครับ"

---

## คนที่ 3 — REST API + Domain Layer (สไลด์ 10–13)

**สไลด์ 10 · REST API (1/2)**
> สองหน้านี้คือ REST API ทั้งหมด 31 endpoint ครับ ไม่ต้องอ่านทุกบรรทัด
> ดู Method ก่อน **GET** คือดึงข้อมูล, **POST** คือสร้าง, **PUT** คือแก้ไข, **DELETE** คือลบ
> หน้านี้เป็นเรื่อง Auth กับ Friends เช่น `POST /api/auth/login` ได้ JWT token กลับมา, `POST /api/friends/requests` ส่งคำขอเป็นเพื่อน
> ทุก endpoint ต้องมี JWT ยกเว้นที่เขียนว่า Public

**สไลด์ 11 · REST API (2/2)**
> หน้านี้เป็นเรื่อง Conversations กับ Messages เช่น ส่งข้อความ ดึงข้อความ upload รูป
> ตัวที่ใช้บ่อยสุดคือ `messages/updates` ที่ React polling ทุก 2 วินาที ได้ทั้งข้อความใหม่ ข้อความที่ Unsend และสถานะอ่านแล้ว
> Unsend ใช้ `DELETE /api/messages/{id}` ครับ

**สไลด์ 12 · Business rules อยู่ใน Service**
> request เข้ามาที่ **Controller** แล้ว Controller ส่งต่อให้ **Service** ซึ่ง business rules อยู่ที่นี่ทั้งหมดครับ
> ดูตัวอย่าง Unsend Service เช็ค 3 ข้อ: เป็นข้อความของตัวเองไหม, Unsend ไปแล้วหรือยัง, เกิน 24 ชั่วโมงไหม
> ผ่านหมดก็ทำ soft delete คือตั้ง `IsUnsent = true` ไม่ได้ลบจริง ทั้งระบบมี business rules 15 ข้อ

**สไลด์ 13 · Translation Service**
> Translation ใช้หลัก Dependency Inversion ครับ TranslationService รู้แค่ interface `ITranslator`
> ตอนนี้ใช้ MyMemory ที่ฟรี ถ้าอยากเปลี่ยนเป็น DeepL ก็เขียน class ใหม่ แก้แค่บรรทัดเดียวใน Program.cs
> คำแปลถูก cache ไว้ในตาราง MessageTranslations ไม่ต้อง translate ซ้ำ และถ้า Translation Service ล่ม ระบบก็ยังใช้ได้

**ส่งต่อ:** "แล้ว Service อ่านเขียนข้อมูลยังไง [ชื่อคนที่ 4] เล่าต่อครับ"

---

## คนที่ 4 — Data Access + Database (สไลด์ 14–18)

**สไลด์ 14 · Data Access Layer**
> Data Access Layer ใช้ Entity Framework Core ครับ
> มี 3 ส่วน: **Entities** 1 class = 1 table, **AppDbContext** กำหนด relationship กับ index, และ **Migrations** แบบ Code-First ที่สร้าง table ให้อัตโนมัติ
> ซ้ายคือ LINQ ที่เราเขียน ขวาคือ SQL ที่ EF generate ให้ แถมกัน SQL Injection ด้วย

**สไลด์ 15 · ER Diagram**
> นี่คือ ER Diagram ของ 8 table ครับ **Users** อยู่ตรงกลาง เพราะเกือบทุก table มี FK มาหา Users
> 1 กับ N คือ relationship แบบ one-to-many เช่น User 1 คนส่งได้หลาย Messages
> Users กับ Conversations เป็น many-to-many เลยต้องมี junction table ชื่อ **ConversationMembers**
> **Friendships** มี FK ไปหา Users 2 ตัว คือ Requester กับ Addressee

**สไลด์ 16 · Table Design (1/2)**
> สองหน้านี้คือ Table Design มีทุก column พร้อม data type ของ PostgreSQL
> PK คือ Primary Key, FK คือ Foreign Key, UQ คือ Unique
> เช่น Username เป็น Unique และ Friendships มี unique index กันส่งคำขอซ้ำ
> ConversationMembers ใช้ composite primary key แล้วมี LastReadMessageId ไว้นับ unread

**สไลด์ 17 · Table Design (2/2)**
> **Messages** มี IsUnsent กับ UnsentAt สำหรับ soft delete และ SourceLanguage เก็บภาษาที่ detect ได้
> **MessageTranslations** มี unique index ที่ MessageId กับ TargetLanguage แต่ละข้อความ translate แต่ละภาษาครั้งเดียว
> **UploadedImages** เก็บรูปเป็น bytea ใน database เหตุผลเดี๋ยวคนที่ 5 เล่าครับ

**สไลด์ 18 · Entity กับ DTO**
> เราไม่ส่ง Entity ออกไปตรงๆ แต่แปลงเป็น **DTO** ก่อนครับ
> เช่น User Entity มี PasswordHash แต่ UserDto ไม่มี password ก็ไม่หลุดไปถึง Frontend
> ข้อความที่ Unsend ใน database ยังมี content อยู่ แต่ DTO ส่ง content เป็น null

**ส่งต่อ:** "สุดท้าย [ชื่อคนที่ 5] จะพาดู flow ตอนส่งข้อความจริงครับ"

---

## คนที่ 5 — Flow + Cloud + ปิด (สไลด์ 19–22)

**สไลด์ 19 · ตัวอย่างการทำงาน** (ชี้ตามเลข)
> สมมติ Ploy พิมพ์ภาษาไทยแล้วกดส่งนะครับ
> React ส่ง POST พร้อม JWT → Controller ส่งต่อให้ MessageService → Service เช็ค business rules → EF INSERT ลง PostgreSQL → Service translate เป็นภาษาของทุกคน → ส่ง MessageDto กลับเป็น JSON
> ฝั่ง Yuki React polling ทุก 2 วินาที ก็เจอข้อความใหม่ เป็นภาษาญี่ปุ่นเลยครับ

**สไลด์ 20 · Deploy ขึ้น Cloud ฟรี**
> แอปนี้ deploy ขึ้น cloud แล้วครับ ใช้ free tier ทั้งหมด เปิดจากมือถือได้เลย
> Web App กับ API รันเป็น Docker container บน **Render** ส่วน Database อยู่ที่ **Neon** ทั้งคู่ region Singapore
> ที่เก็บรูปใน database เพราะ Render free tier ลบไฟล์บน disk ทุกครั้งที่ restart
> แค่ git push Render ก็ build ใหม่เอง แล้วโค้ดทุก Layer แทบไม่ต้องแก้ เปลี่ยนแค่ connection string นี่คือข้อดีของการแยก Layer
> *(demo ตรงนี้ — ดูหัวข้อ "เตรียม Demo" ด้านล่าง)* "ขอลองให้ดูของจริงนะครับ…"

**สไลด์ 21 · สรุป**
> สรุปคือ เราใช้ technology ตรงตามโจทย์ทุก Layer: React, ASP.NET Core REST API, Entity Framework และ PostgreSQL
> แต่ละ Layer แยกโฟลเดอร์แยก project กันจริงครับ

**สไลด์ 22 · ถาม-ตอบ**
> ก็มีประมาณนี้ครับ ขอบคุณครับ มีอะไรสงสัยถามได้เลยครับ

---

## เตรียม Demo (คนที่ 5 หรือคนที่คุมเครื่อง)

ใช้เว็บจริงบน Render ไม่ต้องเปิดโปรแกรมในเครื่อง

1. **ก่อนเริ่มนำเสนอ 5 นาที** เปิดลิงก์ `onrender.com` ของกลุ่มหนึ่งครั้ง เพราะถ้าไม่มีใครใช้ 15 นาที แอปจะหลับ และการเปิดครั้งแรกต้องรอประมาณ 1 นาที
2. สมัครไว้ล่วงหน้า 2 บัญชีและแอดเพื่อนกันไว้: Ploy (ไทย) บนคอมที่ฉายจอ และ Yuki (日本語) บนมือถือ
3. ตอน demo พิมพ์ภาษาไทยจากคอม ให้อาจารย์ดูมือถือที่เห็นเป็นภาษาญี่ปุ่น ลองส่งรูป แล้วกด Unsend
4. ถ้ามีเวลา ให้อาจารย์เปิดลิงก์จากมือถือตัวเอง สมัคร แล้วแอดเพื่อนกับกลุ่มเรา
5. **แผนสำรอง:** ถ้าเน็ตห้องไม่ดี ให้เปิด `start.bat` ในเครื่องไว้ด้วย แล้วใช้ http://localhost:5101 แทน
6. การแปลต้องใช้เน็ต ถ้าแปลไม่ทัน ข้อความจะขึ้นเป็นต้นฉบับ ระบบไม่พัง อธิบายได้ตามสไลด์ 13

## คำถามที่อาจารย์อาจถาม (ใครตอบ)

| คำถาม | คนตอบ | ตอบประมาณนี้ |
|---|---|---|
| include คืออะไร | คนที่ 1 | use case หลักต้องเรียก use case ย่อยทุกครั้ง เช่นส่งข้อความต้อง translate ทุกครั้ง ต่างจาก «extend» ที่เกิดแค่บางกรณี |
| C4 ต่างกับรูป 3 Layer ยังไง | คนที่ 2 | C4 แบ่งตาม container ที่รันแยกกัน (Web App, API, Database) ส่วน 3 Layer แบ่งโค้ดข้างในตามหน้าที่ |
| ทำไมไม่ real-time / ทำไมใช้ polling | คนที่ 2 | โจทย์กำหนด REST API เลยใช้ polling ทุก 2 วินาที ถ้าจะทำ real-time ก็เปลี่ยนเป็น SignalR ได้ ไม่ต้องแก้ Data Access |
| Business rules อยู่ตรงไหน | คนที่ 3 | อยู่ใน Service ของ Domain Layer ทั้งหมด 15 ข้อ Controller แค่ส่งต่อ Presentation ไม่มี business rules |
| Unsend แล้วข้อมูลหายไหม | คนที่ 3 | ไม่หาย เป็น soft delete ตั้ง IsUnsent = true แต่ DTO ส่ง content เป็น null |
| เก็บรหัสผ่านยังไง | คนที่ 4 | เก็บเป็น hash ด้วย PasswordHasher และ DTO ไม่ส่ง PasswordHash ออกไป |
| ทำไมเก็บรูปในฐานข้อมูล | คนที่ 5 | Render free tier ลบไฟล์บน disk ทุกครั้งที่ restart ถ้าเก็บเป็นไฟล์รูปจะหาย |
| คนใช้เยอะได้ไหม | คนที่ 5 | ตอนนี้ free tier ไหวหลักสิบคน ถ้าจะ scale ก็อัปเกรด plan และเปลี่ยน polling เป็น SignalR |
| เปลี่ยน database ต้องแก้อะไร | คนที่ 4 | เปลี่ยน EF provider กับ connection string ส่วน Service ไม่ต้องแก้ เพราะเขียนเป็น LINQ |
| รู้ได้ไงว่าใครส่ง | คนที่ 3 | login แล้วได้ JWT token React แนบมาทุก request Controller อ่าน user id จาก token |
| แปลฟรีมีข้อจำกัดไหม | คนที่ 3 | MyMemory ฟรีประมาณ 5,000 ตัวอักษรต่อวัน เกินแล้วแสดงต้นฉบับ เปลี่ยน provider ได้เพราะใช้ interface ITranslator |
