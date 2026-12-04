# LinguaChat — เอกสารวิเคราะห์และออกแบบระบบ

## 1. ปัญหาและแนวคิด

**ปัญหา:** นักศึกษาแลกเปลี่ยน คนทำงานกับต่างชาติ หรือเพื่อนที่รู้จักกันจากเกม/ท่องเที่ยว ต้องสลับไปมาระหว่างแอปแชทกับ Google Translate ทุกข้อความ ทำให้คุยช้า และแชทกลุ่มที่มีหลายภาษาแทบคุยกันไม่ได้

**แนวคิด:** ผู้ใช้แต่ละคนตั้ง "ภาษาที่ฉันอ่าน" ไว้ ระบบจะแปลข้อความทุกข้อความเป็นภาษาของผู้อ่านแต่ละคนให้อัตโนมัติ ข้อความเดียวกันในกลุ่มจึงถูกอ่านเป็นหลายภาษาพร้อมกันได้

**เปรียบเทียบกับคู่แข่ง**

| ความสามารถ | LINE | WhatsApp | Telegram | **LinguaChat** |
|---|---|---|---|---|
| แชท 1:1 / กลุ่ม / รูป / สติกเกอร์ | ✅ | ✅ | ✅ | ✅ |
| Unsend | ✅ | ✅ | ✅ | ✅ |
| แปลข้อความ | ❌ (ต้อง copy ไปแปล) | ❌ | กดแปลทีละข้อความ | ✅ อัตโนมัติทุกข้อความ |
| แต่ละคนในกลุ่มอ่านคนละภาษา | ❌ | ❌ | ❌ | ✅ |
| ดูคำแปลก่อนส่ง | ❌ | ❌ | ❌ | ✅ |
| สมุดคำศัพท์จากแชท | ❌ | ❌ | ❌ | ✅ |

## 2. Actors

| Actor | คำอธิบาย |
|---|---|
| **Guest** | ผู้ที่ยังไม่ได้เข้าสู่ระบบ |
| **User** | ผู้ใช้ที่เข้าสู่ระบบแล้ว |
| **Group Admin** | User ที่สร้างกลุ่ม หรือได้รับสิทธิ์แอดมินต่อ (specialization ของ User) |
| **Translation Service** | ระบบภายนอกที่แปลภาษา (Google Translate สำรองด้วย MyMemory) |

## 3. Use Cases

```mermaid
flowchart LR
  Guest([Guest])
  User([User])
  Admin([Group Admin])
  TS([Translation Service])

  Guest --- UC1(สมัครสมาชิก)
  Guest --- UC2(เข้าสู่ระบบ)

  User --- UC3(แก้ไขโปรไฟล์ / เปลี่ยนภาษา)
  User --- UC4(ค้นหาผู้ใช้)
  User --- UC5(ส่งคำขอเป็นเพื่อน)
  User --- UC6(ตอบรับ / ปฏิเสธคำขอ)
  User --- UC7(ดู Friend list / ลบเพื่อน)
  User --- UC8(เปิดแชท 1:1)
  User --- UC9(สร้างแชทกลุ่ม)
  User --- UC10(ส่งข้อความ / รูป / สติกเกอร์)
  User --- UC11(อ่านข้อความที่แปลแล้ว)
  User --- UC12(Unsend ข้อความ)
  User --- UC13(ดูตัวอย่างคำแปลก่อนส่ง)
  User --- UC14(บันทึกคำศัพท์)
  User --- UC15(ออกจากกลุ่ม)
  Admin --- UC16(เพิ่มสมาชิกเข้ากลุ่ม)

  UC10 -. include .-> UCT(แปลข้อความ)
  UC11 -. include .-> UCT
  UC13 -. include .-> UCT
  UCT --- TS
```

### ตัวอย่าง Use Case Description: UC10 ส่งข้อความ

| หัวข้อ | รายละเอียด |
|---|---|
| Actor | User, Translation Service |
| Pre-condition | ผู้ใช้เข้าสู่ระบบแล้ว และเป็นสมาชิกของห้องแชท |
| Main flow | 1. ผู้ใช้พิมพ์ข้อความ → 2. ระบบแสดงตัวอย่างคำแปลเป็นภาษาของเพื่อน (UC13) → 3. ผู้ใช้กดส่ง → 4. ระบบตรวจสอบ Business Rules → 5. บันทึกข้อความพร้อมภาษาต้นฉบับ → 6. ระบบแปลเป็นภาษาของสมาชิกทุกคนในห้องและเก็บลง cache → 7. ผู้รับเห็นข้อความในภาษาของตัวเองภายใน 2 วินาที |
| Alternative flow | 4a. ข้อความว่าง/ยาวเกิน 2000 ตัว → แจ้งเตือน · 4b. แชท 1:1 ที่ไม่ได้เป็นเพื่อนกันแล้ว → ปฏิเสธ · 6a. บริการแปลล่ม/เกินโควต้า → บันทึกข้อความได้ตามปกติ ผู้รับเห็นต้นฉบับ และระบบลองแปลใหม่ตอนเปิดอ่าน |
| Post-condition | ข้อความถูกบันทึก และผู้ส่งถูกนับว่าอ่านข้อความนี้แล้ว |

## 4. Business Rules

| # | กฎ | อยู่ในโค้ด |
|---|---|---|
| BR1 | Username ยาว 3-32 ตัว ใช้ได้เฉพาะ a-z 0-9 _ . และห้ามซ้ำ / รหัสผ่านอย่างน้อย 6 ตัว | `AuthService` |
| BR2 | ห้ามแอดตัวเอง และห้ามส่งคำขอซ้ำ | `FriendService.SendRequestAsync` |
| BR3 | ถ้า A ส่งคำขอหา B แล้ว B ส่งคำขอกลับหา A → ระบบตอบรับให้อัตโนมัติ | `FriendService.SendRequestAsync` |
| BR4 | ถ้าคำขอเคยถูกปฏิเสธ ส่งคำขอใหม่ได้ | `FriendService.SendRequestAsync` |
| BR5 | ตอบรับ/ปฏิเสธคำขอได้เฉพาะผู้รับ และตอบได้ครั้งเดียว | `FriendService.RespondAsync` |
| BR6 | เปิดแชท 1:1 ได้เฉพาะคนที่เป็นเพื่อนกัน และเพื่อน 1 คู่มีห้อง 1:1 ได้ห้องเดียว | `ConversationService.OpenDirectAsync` |
| BR7 | ถ้าลบเพื่อนแล้ว ประวัติแชท 1:1 ยังอยู่ แต่ส่งข้อความใหม่ไม่ได้ | `MessageService.SendAsync` |
| BR8 | สร้างกลุ่มหรือเพิ่มสมาชิกได้เฉพาะคนที่เป็นเพื่อนกับผู้เพิ่ม | `ConversationService` |
| BR9 | เพิ่มสมาชิกได้เฉพาะ Group Admin ถ้าแอดมินคนสุดท้ายออก สมาชิกที่อยู่นานที่สุดได้เป็นแอดมินแทน | `ConversationService` |
| BR10 | Unsend ได้เฉพาะข้อความของตัวเอง ภายใน 24 ชม. (ตั้งค่าได้) และทำได้ครั้งเดียว | `MessageService.UnsendAsync` |
| BR11 | Unsend เป็น soft delete: เนื้อหาถูกซ่อนจากทุกคน คำแปลทั้งหมดถูกลบ แต่ยังแสดงว่า "ข้อความถูกยกเลิกแล้ว" | `MessageService.UnsendAsync` |
| BR12 | ภาษาต้นฉบับตรวจจากตัวอักษรที่พิมพ์ · ข้อความภาษาอังกฤษไม่ถูกแปล ทุกคนเห็นตามต้นฉบับ | `LanguageDetector`, `TranslationService.NeedsTranslation` |
| BR13 | ข้อความแต่ละข้อความแปลเป็นแต่ละภาษาแค่ครั้งเดียว แล้วเก็บไว้ใน cache (`MessageTranslation`) · เมื่อผู้ใช้เปลี่ยนภาษา ข้อความเก่า (รวมของตัวเองและข้อความล่าสุดในรายการแชท) ถูกแปลเป็นภาษาใหม่ตอนเปิดดู | `TranslationService` |
| BR14 | รูปภาพต้องเป็น jpg/png/gif/webp ขนาดไม่เกิน 5MB และต้องอัปโหลดผ่านระบบเท่านั้น | `UploadsController`, `MessageService` |
| BR15 | อ่านข้อความได้เฉพาะสมาชิกของห้องเท่านั้น | `MessageService.RequireMemberAsync` |

## 5. ERD

```mermaid
erDiagram
  User ||--o{ Friendship : "ส่งคำขอ (Requester)"
  User ||--o{ Friendship : "รับคำขอ (Addressee)"
  User ||--o{ ConversationMember : "เป็นสมาชิก"
  Conversation ||--|{ ConversationMember : "มี"
  Conversation ||--o{ Message : "มี"
  User ||--o{ Message : "ส่ง"
  Message ||--o{ MessageTranslation : "แปลเป็น"
  User ||--o{ SavedPhrase : "บันทึก"
  User ||--o{ UploadedImage : "อัปโหลด"

  User {
    int Id PK
    string Username UK
    string DisplayName
    string PasswordHash
    string PreferredLanguage
    string AvatarUrl
    datetime CreatedAt
  }
  Friendship {
    int Id PK
    int RequesterId FK
    int AddresseeId FK
    string Status "Pending | Accepted | Declined"
    datetime CreatedAt
    datetime RespondedAt
  }
  Conversation {
    int Id PK
    string Type "Direct | Group"
    string Name
    int CreatedById
    datetime CreatedAt
  }
  ConversationMember {
    int ConversationId PK, FK
    int UserId PK, FK
    string Role "Member | Admin"
    datetime JoinedAt
    long LastReadMessageId
  }
  Message {
    long Id PK
    int ConversationId FK
    int SenderId FK
    string Type "Text | Image | Sticker | System"
    string Content
    string SourceLanguage
    datetime SentAt
    bool IsUnsent
    datetime UnsentAt
  }
  MessageTranslation {
    long Id PK
    long MessageId FK
    string TargetLanguage
    string TranslatedText
    string Provider
    datetime CreatedAt
  }
  SavedPhrase {
    int Id PK
    int UserId FK
    long MessageId
    string OriginalText
    string SourceLanguage
    string TranslatedText
    string TargetLanguage
    string Note
    datetime CreatedAt
  }
  UploadedImage {
    string Name PK "เช่น 3f2a...c1.png"
    string ContentType
    bytes Data
    int UploaderId FK
    datetime CreatedAt
  }
```

**Index / Constraint ที่สำคัญ:** `User.Username` unique · `Friendship(RequesterId, AddresseeId)` unique · `MessageTranslation(MessageId, TargetLanguage)` unique (ป้องกันการแปลซ้ำ) · `Message(ConversationId, Id)` index เพื่อให้ดึงข้อความในห้องได้เร็ว

**รูปที่อัปโหลดเก็บในตาราง `UploadedImage`** แทนการเก็บเป็นไฟล์บนดิสก์ เพราะ server บน cloud แบบฟรีจะลบไฟล์บนดิสก์ทุกครั้งที่ restart ข้อความรูปเก็บแค่ URL `/uploads/{Name}`

## 6. State Diagrams

```mermaid
stateDiagram-v2
  direction LR
  state "คำขอเป็นเพื่อน (Friendship)" as F {
    [*] --> Pending : ส่งคำขอ
    Pending --> Accepted : ผู้รับตอบรับ / อีกฝ่ายส่งคำขอกลับ (BR3)
    Pending --> Declined : ผู้รับปฏิเสธ
    Pending --> [*] : ผู้ส่งยกเลิก
    Declined --> Pending : ส่งคำขอใหม่ (BR4)
    Accepted --> [*] : ลบเพื่อน
  }
```

```mermaid
stateDiagram-v2
  direction LR
  [*] --> Sent : ส่ง
  Sent --> Translated : แปลเป็นภาษาของสมาชิกแล้ว
  Sent --> Read : สมาชิกเปิดอ่าน
  Translated --> Read : สมาชิกเปิดอ่าน
  Sent --> Unsent : ผู้ส่งยกเลิก (ภายใน 24 ชม.)
  Translated --> Unsent : ผู้ส่งยกเลิก (ภายใน 24 ชม.)
  Read --> Unsent : ผู้ส่งยกเลิก (ภายใน 24 ชม.)
  Unsent --> [*]
```

## 7. Sequence Diagram: ส่งข้อความและแปลภาษา

```mermaid
sequenceDiagram
  actor P as Ploy (th)
  participant FE as Presentation (React)
  participant API as Domain (ASP.NET REST)
  participant DAL as Data Access (EF Core)
  participant DB as PostgreSQL
  participant TR as Translation Service
  actor Y as Yuki (ja)

  P->>FE: พิมพ์ "สวัสดี"
  FE->>API: POST /api/translate {to: ja}
  API->>TR: แปล th → ja
  TR-->>FE: "こんにちは" (แสดงตัวอย่างก่อนส่ง)
  P->>FE: กดส่ง
  FE->>API: POST /api/conversations/1/messages
  API->>DAL: ตรวจสมาชิก / เป็นเพื่อนกัน (BR6, BR7, BR15)
  DAL->>DB: SELECT
  API->>DAL: บันทึก Message (SourceLanguage = th)
  DAL->>DB: INSERT Message
  API->>TR: แปลเป็นภาษาของสมาชิกทุกคน (ja)
  API->>DAL: บันทึก MessageTranslation
  DAL->>DB: INSERT MessageTranslation
  API-->>FE: 200 MessageDto
  loop ทุก 2 วินาที (polling)
    Y->>API: GET /messages/updates?afterId=...
    API->>DB: ข้อความใหม่ + คำแปลภาษา ja
    API-->>Y: "こんにちは" (กดดูต้นฉบับ "สวัสดี" ได้)
  end
```

## 8. REST API

ทุก endpoint (ยกเว้นที่ระบุว่า Public) ต้องส่ง header `Authorization: Bearer <token>`

| Method | Path | คำอธิบาย |
|---|---|---|
| POST | `/api/auth/register` | สมัครสมาชิก (Public) |
| POST | `/api/auth/login` | เข้าสู่ระบบ ได้ JWT token (Public) |
| GET / PUT | `/api/auth/me` | ดู / แก้ไขโปรไฟล์ (ชื่อ, ภาษา, รูป) |
| GET | `/api/languages` | ภาษาที่รองรับ (Public) |
| GET | `/api/version` | เวอร์ชันและ commit ที่รันอยู่ (Public) |
| GET | `/api/users/search?q=` | ค้นหาผู้ใช้ พร้อมสถานะความเป็นเพื่อน |
| GET | `/api/friends` | Friend list |
| DELETE | `/api/friends/{userId}` | ลบเพื่อน |
| GET | `/api/friends/requests` | คำขอที่เข้ามา / ที่ส่งออกไป |
| POST | `/api/friends/requests` | ส่งคำขอ `{username}` |
| POST | `/api/friends/requests/{id}/accept` · `/decline` | ตอบรับ / ปฏิเสธ |
| DELETE | `/api/friends/requests/{id}` | ยกเลิกคำขอที่ส่งไป |
| GET | `/api/conversations` | รายการแชท + ข้อความล่าสุด + จำนวนที่ยังไม่อ่าน |
| GET | `/api/conversations/{id}` | รายละเอียดห้อง + สมาชิก + ภาษาของแต่ละคน |
| POST | `/api/conversations/direct` | เปิดแชท 1:1 `{friendUserId}` |
| POST | `/api/conversations/group` | สร้างกลุ่ม `{name, memberIds}` |
| POST | `/api/conversations/{id}/members` | เพิ่มสมาชิก (Admin) `{userIds}` |
| DELETE | `/api/conversations/{id}/members/me` | ออกจากกลุ่ม |
| GET | `/api/conversations/{id}/messages?beforeId=&limit=` | ดึงข้อความ (แปลเป็นภาษาของผู้อ่านแล้ว) |
| GET | `/api/conversations/{id}/messages/updates?afterId=&since=` | Polling: ข้อความใหม่ + ข้อความที่ถูก unsend + สถานะอ่านแล้ว |
| POST | `/api/conversations/{id}/messages` | ส่งข้อความ `{type: Text/Image/Sticker, content}` |
| POST | `/api/conversations/{id}/read` | บันทึกว่าอ่านถึงข้อความไหนแล้ว `{messageId}` |
| DELETE | `/api/messages/{id}` | Unsend |
| POST | `/api/uploads/image` | อัปโหลดรูป (multipart) → `{url}` |
| GET | `/uploads/{name}` | ดูรูปที่อัปโหลด (Public, อ่านจากตาราง UploadedImage) |
| POST | `/api/translate` | ดูตัวอย่างคำแปล `{text, to}` |
| GET / POST | `/api/phrases` | สมุดคำศัพท์ |
| DELETE | `/api/phrases/{id}` | ลบคำศัพท์ |

## 9. Non-functional / หมายเหตุการออกแบบ

- **Real-time:** ใช้ REST polling ทุก 2 วินาทีตามที่โจทย์กำหนดให้ใช้ REST API ถ้าจะต่อยอด เปลี่ยนเป็น SignalR (WebSocket) ได้โดยไม่ต้องแก้ Data Layer
- **Security:** รหัสผ่านถูก hash ด้วย ASP.NET Identity `PasswordHasher` (PBKDF2) · ยืนยันตัวตนด้วย JWT · ทุก endpoint ตรวจว่าผู้ใช้เป็นสมาชิกของห้อง · รูปถูกตั้งชื่อเป็น GUID ที่สุ่ม
- **Extensibility:** บริการแปลภาษาซ่อนอยู่หลัง interface `ITranslator` เปลี่ยนผู้ให้บริการได้โดยแก้แค่ `Program.cs`
- **Performance:** cache คำแปลไว้ในฐานข้อมูล ไม่ต้องเรียก API แปลซ้ำ · ถ้าบริการแปลล่ม ระบบยังส่งข้อความได้ตามปกติ (graceful degradation)
