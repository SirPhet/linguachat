using System.Text.RegularExpressions;
using LinguaChat.Api.Common;
using LinguaChat.Api.Dtos;
using LinguaChat.Data;
using LinguaChat.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinguaChat.Api.Services;

public partial class MessageService(AppDbContext db, TranslationService translation, FriendService friends, IConfiguration config)
{
    public const int MaxTextLength = 2000;

    /// <summary>Business rule: unsend ได้ภายในเวลาที่กำหนด (ค่าเริ่มต้น 24 ชม. ตั้งได้ใน appsettings)</summary>
    private TimeSpan UnsendWindow => TimeSpan.FromMinutes(config.GetValue("Chat:UnsendWindowMinutes", 1440));

    [GeneratedRegex("^[a-z0-9_-]{1,40}$")]
    private static partial Regex StickerRegex();

    public async Task<(User Me, ConversationMember Member)> RequireMemberAsync(int userId, int conversationId, CancellationToken ct)
    {
        var member = await db.ConversationMembers.Include(m => m.User).Include(m => m.Conversation)
            .FirstOrDefaultAsync(m => m.ConversationId == conversationId && m.UserId == userId, ct)
            ?? throw AppException.NotFound("ไม่พบห้องแชท หรือคุณไม่ได้เป็นสมาชิก");
        return (member.User, member);
    }

    public async Task<List<MessageDto>> GetMessagesAsync(int userId, int conversationId, long? beforeId, long? afterId, int limit, CancellationToken ct)
    {
        var (me, _) = await RequireMemberAsync(userId, conversationId, ct);
        var lang = me.PreferredLanguage;
        limit = Math.Clamp(limit, 1, 100);

        var q = db.Messages
            .Include(m => m.Sender)
            .Include(m => m.Translations.Where(t => t.TargetLanguage == lang))
            .Where(m => m.ConversationId == conversationId);
        if (afterId is not null) q = q.Where(m => m.Id > afterId);
        if (beforeId is not null) q = q.Where(m => m.Id < beforeId);

        List<Message> messages = afterId is not null
            ? await q.OrderBy(m => m.Id).Take(limit).ToListAsync(ct)
            : (await q.OrderByDescending(m => m.Id).Take(limit).ToListAsync(ct)).AsEnumerable().Reverse().ToList();

        await translation.FillMissingAsync(messages, lang, ct);
        return messages.Select(m => ToDto(m, userId, lang)).ToList();
    }

    /// <summary>ใช้สำหรับ polling: ข้อความใหม่ + ข้อความที่ถูก unsend + สถานะการอ่านของสมาชิก</summary>
    public async Task<MessageUpdatesDto> GetUpdatesAsync(int userId, int conversationId, long afterId, DateTime? since, CancellationToken ct)
    {
        var serverTime = DateTime.UtcNow;
        var messages = await GetMessagesAsync(userId, conversationId, null, afterId, 100, ct);

        var unsentIds = since is null ? [] : await db.Messages
            .Where(m => m.ConversationId == conversationId && m.IsUnsent && m.UnsentAt > since.Value.ToUniversalTime() && m.Id <= afterId)
            .Select(m => m.Id).ToListAsync(ct);

        var readStates = await db.ConversationMembers
            .Where(m => m.ConversationId == conversationId)
            .Select(m => new ReadStateDto(m.UserId, m.LastReadMessageId)).ToListAsync(ct);

        return new MessageUpdatesDto(messages, unsentIds, readStates, serverTime);
    }

    public async Task<MessageDto> SendAsync(int userId, int conversationId, SendMessageRequest req, CancellationToken ct)
    {
        var (me, member) = await RequireMemberAsync(userId, conversationId, ct);
        var conversation = member.Conversation;

        // Business rule: แชท 1:1 ส่งได้เฉพาะตอนที่ยังเป็นเพื่อนกัน
        if (conversation.Type == ConversationType.Direct)
        {
            var otherId = await db.ConversationMembers
                .Where(m => m.ConversationId == conversationId && m.UserId != userId)
                .Select(m => m.UserId).FirstOrDefaultAsync(ct);
            if (!await friends.AreFriendsAsync(userId, otherId, ct))
                throw AppException.Forbidden("ต้องเป็นเพื่อนกันก่อนจึงจะส่งข้อความได้");
        }

        var content = (req.Content ?? "").Trim();
        switch (req.Type)
        {
            case MessageType.Text:
                if (content.Length == 0) throw AppException.BadRequest("ข้อความว่างเปล่า");
                if (content.Length > MaxTextLength) throw AppException.BadRequest($"ข้อความยาวเกิน {MaxTextLength} ตัวอักษร");
                break;
            case MessageType.Image:
                if (!content.StartsWith("/uploads/")) throw AppException.BadRequest("รูปต้องอัปโหลดผ่านระบบก่อน");
                break;
            case MessageType.Sticker:
                if (!StickerRegex().IsMatch(content)) throw AppException.BadRequest("รหัสสติกเกอร์ไม่ถูกต้อง");
                break;
            default:
                throw AppException.BadRequest("ไม่รองรับประเภทข้อความนี้");
        }

        var message = new Message
        {
            ConversationId = conversationId,
            SenderId = userId,
            Sender = me,
            Type = req.Type,
            Content = content,
            SourceLanguage = req.Type == MessageType.Text ? LanguageDetector.Detect(content, me.PreferredLanguage) : me.PreferredLanguage,
        };
        db.Messages.Add(message);
        await db.SaveChangesAsync(ct);

        member.LastReadMessageId = message.Id; // ผู้ส่งถือว่าอ่านข้อความตัวเองแล้ว
        await db.SaveChangesAsync(ct);

        // แปลล่วงหน้าเป็นภาษาของสมาชิกทุกคน เพื่อให้ฝั่งผู้รับเปิดมาเห็นคำแปลทันที
        var memberLanguages = await db.ConversationMembers
            .Where(m => m.ConversationId == conversationId)
            .Select(m => m.User.PreferredLanguage).Distinct().ToListAsync(ct);
        await translation.TranslateIntoAsync(message, memberLanguages, ct);

        return ToDto(message, userId, me.PreferredLanguage);
    }

    public async Task AddSystemMessageAsync(int conversationId, User actor, string content, CancellationToken ct)
    {
        db.Messages.Add(new Message
        {
            ConversationId = conversationId, SenderId = actor.Id, Type = MessageType.System,
            Content = content, SourceLanguage = actor.PreferredLanguage,
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Unsend = soft delete: ซ่อนเนื้อหา + ลบคำแปลทิ้ง แต่ยังเก็บแถวไว้ให้เห็นว่า "ยกเลิกข้อความแล้ว"</summary>
    public async Task<MessageDto> UnsendAsync(int userId, long messageId, CancellationToken ct)
    {
        var message = await db.Messages.Include(m => m.Sender).Include(m => m.Translations)
            .FirstOrDefaultAsync(m => m.Id == messageId, ct) ?? throw AppException.NotFound("ไม่พบข้อความ");
        await RequireMemberAsync(userId, message.ConversationId, ct);

        if (message.SenderId != userId) throw AppException.Forbidden("ยกเลิกได้เฉพาะข้อความของตัวเอง");
        if (message.Type == MessageType.System) throw AppException.BadRequest("ยกเลิกข้อความระบบไม่ได้");
        if (message.IsUnsent) throw AppException.Conflict("ข้อความนี้ถูกยกเลิกไปแล้ว");
        if (DateTime.UtcNow - message.SentAt > UnsendWindow)
            throw AppException.BadRequest($"ยกเลิกข้อความได้ภายใน {UnsendWindow.TotalHours:0.#} ชั่วโมงหลังส่งเท่านั้น");

        message.IsUnsent = true;
        message.UnsentAt = DateTime.UtcNow;
        db.MessageTranslations.RemoveRange(message.Translations);
        await db.SaveChangesAsync(ct);
        return ToDto(message, userId, message.Sender.PreferredLanguage);
    }

    public async Task MarkReadAsync(int userId, int conversationId, long messageId, CancellationToken ct)
    {
        var (_, member) = await RequireMemberAsync(userId, conversationId, ct);
        var exists = await db.Messages.AnyAsync(m => m.Id == messageId && m.ConversationId == conversationId, ct);
        if (!exists) throw AppException.NotFound("ไม่พบข้อความ");
        if (member.LastReadMessageId is null || messageId > member.LastReadMessageId)
        {
            member.LastReadMessageId = messageId;
            await db.SaveChangesAsync(ct);
        }
    }

    public MessageDto ToDto(Message m, int viewerId, string viewerLanguage)
    {
        var translated = !m.IsUnsent && m.Type == MessageType.Text && m.SourceLanguage != viewerLanguage
            ? m.Translations.FirstOrDefault(t => t.TargetLanguage == viewerLanguage)
            : null;
        var canUnsend = m.SenderId == viewerId && !m.IsUnsent && m.Type != MessageType.System
                        && DateTime.UtcNow - m.SentAt <= UnsendWindow;
        return new MessageDto(
            m.Id, m.ConversationId, m.Sender.ToDto(), m.Type.ToString(),
            m.IsUnsent ? null : m.Content, m.SourceLanguage,
            translated?.TranslatedText, translated?.TargetLanguage,
            DateTime.SpecifyKind(m.SentAt, DateTimeKind.Utc), m.IsUnsent, canUnsend);
    }
}
