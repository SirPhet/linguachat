namespace LinguaChat.Data.Entities;

// ---------- Enums ----------

public enum FriendshipStatus { Pending, Accepted, Declined }

public enum ConversationType { Direct, Group }

public enum MemberRole { Member, Admin }

public enum MessageType { Text, Image, Sticker, System }

// ---------- Entities ----------

/// <summary>ผู้ใช้ระบบ แต่ละคนเลือกภาษาที่ต้องการอ่าน (PreferredLanguage)</summary>
public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    /// <summary>รหัสภาษา ISO 639-1 เช่น th, en, ja</summary>
    public string PreferredLanguage { get; set; } = "th";
    public string? AvatarUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<ConversationMember> Memberships { get; set; } = new();
}

/// <summary>คำขอเป็นเพื่อน / ความเป็นเพื่อน (Requester ส่งคำขอถึง Addressee)</summary>
public class Friendship
{
    public int Id { get; set; }
    public int RequesterId { get; set; }
    public User Requester { get; set; } = null!;
    public int AddresseeId { get; set; }
    public User Addressee { get; set; } = null!;
    public FriendshipStatus Status { get; set; } = FriendshipStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RespondedAt { get; set; }
}

/// <summary>ห้องแชท: Direct (1:1) หรือ Group</summary>
public class Conversation
{
    public int Id { get; set; }
    public ConversationType Type { get; set; }
    public string? Name { get; set; }
    public int CreatedById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<ConversationMember> Members { get; set; } = new();
    public List<Message> Messages { get; set; } = new();
}

public class ConversationMember
{
    public int ConversationId { get; set; }
    public Conversation Conversation { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public MemberRole Role { get; set; } = MemberRole.Member;
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    /// <summary>ข้อความล่าสุดที่สมาชิกคนนี้อ่านแล้ว (ใช้คำนวณ unread / read receipt)</summary>
    public long? LastReadMessageId { get; set; }
}

public class Message
{
    public long Id { get; set; }
    public int ConversationId { get; set; }
    public Conversation Conversation { get; set; } = null!;
    public int SenderId { get; set; }
    public User Sender { get; set; } = null!;
    public MessageType Type { get; set; } = MessageType.Text;
    /// <summary>Text = ข้อความ, Image = URL รูป, Sticker = รหัสสติกเกอร์</summary>
    public string Content { get; set; } = "";
    /// <summary>ภาษาต้นฉบับของข้อความ (= ภาษาของผู้ส่งตอนส่ง)</summary>
    public string SourceLanguage { get; set; } = "th";
    public DateTime SentAt { get; set; } = DateTime.UtcNow;

    // Unsend = soft delete
    public bool IsUnsent { get; set; }
    public DateTime? UnsentAt { get; set; }

    public List<MessageTranslation> Translations { get; set; } = new();
}

/// <summary>Cache คำแปลของข้อความแต่ละภาษา (แปลครั้งเดียว ใช้ซ้ำได้)</summary>
public class MessageTranslation
{
    public long Id { get; set; }
    public long MessageId { get; set; }
    public Message Message { get; set; } = null!;
    public string TargetLanguage { get; set; } = "";
    public string TranslatedText { get; set; } = "";
    public string Provider { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>สมุดคำศัพท์: ผู้ใช้บันทึกประโยคจากแชทไว้ฝึกภาษา</summary>
public class SavedPhrase
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public long? MessageId { get; set; }
    public string OriginalText { get; set; } = "";
    public string SourceLanguage { get; set; } = "";
    public string TranslatedText { get; set; } = "";
    public string TargetLanguage { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>รูปที่ผู้ใช้อัปโหลด เก็บในฐานข้อมูล (server บน cloud ฟรีมักลบไฟล์บนดิสก์ทุกครั้งที่ restart)</summary>
public class UploadedImage
{
    public string Name { get; set; } = "";          // เช่น 3f2a...c1.png ใช้เป็นส่วนหนึ่งของ URL /uploads/{Name}
    public string ContentType { get; set; } = "";
    public byte[] Data { get; set; } = [];
    public int UploaderId { get; set; }
    public User Uploader { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
