using LinguaChat.Api.Common;
using LinguaChat.Api.Dtos;
using LinguaChat.Data;
using LinguaChat.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinguaChat.Api.Services;

public class ConversationService(AppDbContext db, FriendService friends, MessageService messages, TranslationService translation)
{
    public async Task<List<ConversationSummaryDto>> GetMyConversationsAsync(int userId, CancellationToken ct)
    {
        var me = await db.Users.FindAsync([userId], ct) ?? throw AppException.NotFound("ไม่พบผู้ใช้");
        var memberships = await db.ConversationMembers
            .Where(m => m.UserId == userId)
            .Include(m => m.Conversation).ThenInclude(c => c.Members).ThenInclude(cm => cm.User)
            .ToListAsync(ct);

        var rows = new List<(ConversationMember Mem, Message? Last, int Unread)>();
        foreach (var mem in memberships)
        {
            var c = mem.Conversation;
            var last = await db.Messages
                .Include(m => m.Sender)
                .Include(m => m.Translations.Where(t => t.TargetLanguage == me.PreferredLanguage))
                .Where(m => m.ConversationId == c.Id)
                .OrderByDescending(m => m.Id)
                .FirstOrDefaultAsync(ct);
            var unread = await db.Messages.CountAsync(m =>
                m.ConversationId == c.Id && m.SenderId != userId && !m.IsUnsent && m.Type != MessageType.System &&
                (mem.LastReadMessageId == null || m.Id > mem.LastReadMessageId), ct);

            rows.Add((mem, last, unread));
        }

        // ข้อความล่าสุดที่โชว์ในรายการแชทก็ต้องเป็นภาษาของเรา (เช่น หลังเปลี่ยนภาษา)
        await translation.FillMissingAsync(rows.Where(r => r.Last is not null).Select(r => r.Last!), me.PreferredLanguage, ct);

        var result = new List<(ConversationSummaryDto Dto, DateTime SortKey)>();
        foreach (var (mem, last, unread) in rows)
        {
            var c = mem.Conversation;
            var other = c.Type == ConversationType.Direct ? c.Members.FirstOrDefault(x => x.UserId != userId)?.User : null;
            var dto = new ConversationSummaryDto(
                c.Id, c.Type.ToString(),
                other?.DisplayName ?? c.Name ?? "Group",
                other?.AvatarUrl,
                c.Members.Count,
                other?.Id,
                last is null ? null : messages.ToDto(last, userId, me.PreferredLanguage),
                unread);
            result.Add((dto, last?.SentAt ?? c.CreatedAt));
        }
        return result.OrderByDescending(r => r.SortKey).Select(r => r.Dto).ToList();
    }

    public async Task<ConversationDetailDto> GetDetailAsync(int userId, int conversationId, CancellationToken ct)
    {
        await messages.RequireMemberAsync(userId, conversationId, ct);
        var c = await db.Conversations.Include(x => x.Members).ThenInclude(m => m.User)
            .FirstAsync(x => x.Id == conversationId, ct);
        var other = c.Type == ConversationType.Direct ? c.Members.FirstOrDefault(m => m.UserId != userId)?.User : null;
        return new ConversationDetailDto(
            c.Id, c.Type.ToString(), other?.DisplayName ?? c.Name ?? "Group",
            c.Members.OrderBy(m => m.JoinedAt)
                .Select(m => new MemberDto(m.User.ToDto(), m.Role.ToString(), m.LastReadMessageId)).ToList());
    }

    /// <summary>เปิดแชท 1:1 — ถ้ามีห้องอยู่แล้วใช้ห้องเดิม (1 คู่เพื่อน = 1 ห้อง)</summary>
    public async Task<int> OpenDirectAsync(int userId, int friendId, CancellationToken ct)
    {
        if (!await friends.AreFriendsAsync(userId, friendId, ct))
            throw AppException.Forbidden("ต้องเป็นเพื่อนกันก่อนจึงจะเริ่มแชทได้");

        var existingId = await db.Conversations
            .Where(c => c.Type == ConversationType.Direct &&
                        c.Members.Any(m => m.UserId == userId) && c.Members.Any(m => m.UserId == friendId))
            .Select(c => (int?)c.Id).FirstOrDefaultAsync(ct);
        if (existingId is not null) return existingId.Value;

        var conversation = new Conversation
        {
            Type = ConversationType.Direct,
            CreatedById = userId,
            Members = [new ConversationMember { UserId = userId }, new ConversationMember { UserId = friendId }],
        };
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(ct);
        return conversation.Id;
    }

    public async Task<int> CreateGroupAsync(int userId, CreateGroupRequest req, CancellationToken ct)
    {
        var name = (req.Name ?? "").Trim();
        if (name.Length is 0 or > 64) throw AppException.BadRequest("ชื่อกลุ่มต้องยาว 1-64 ตัวอักษร");
        var memberIds = (req.MemberIds ?? []).Where(id => id != userId).Distinct().ToList();
        if (memberIds.Count == 0) throw AppException.BadRequest("ต้องเลือกเพื่อนอย่างน้อย 1 คน");
        await EnsureAllFriendsAsync(userId, memberIds, ct);

        var conversation = new Conversation
        {
            Type = ConversationType.Group,
            Name = name,
            CreatedById = userId,
            Members = [new ConversationMember { UserId = userId, Role = MemberRole.Admin },
                       .. memberIds.Select(id => new ConversationMember { UserId = id })],
        };
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(ct);

        var me = await db.Users.FindAsync([userId], ct);
        await messages.AddSystemMessageAsync(conversation.Id, me!, "group_created", ct);
        return conversation.Id;
    }

    public async Task AddMembersAsync(int userId, int conversationId, List<int> userIds, CancellationToken ct)
    {
        var (me, member) = await messages.RequireMemberAsync(userId, conversationId, ct);
        if (member.Conversation.Type != ConversationType.Group) throw AppException.BadRequest("เพิ่มสมาชิกได้เฉพาะแชทกลุ่ม");
        if (member.Role != MemberRole.Admin) throw AppException.Forbidden("เฉพาะผู้ดูแลกลุ่มที่เพิ่มสมาชิกได้");

        var existing = await db.ConversationMembers.Where(m => m.ConversationId == conversationId)
            .Select(m => m.UserId).ToListAsync(ct);
        var toAdd = (userIds ?? []).Distinct().Except(existing).ToList();
        if (toAdd.Count == 0) throw AppException.BadRequest("ไม่มีสมาชิกใหม่ให้เพิ่ม");
        await EnsureAllFriendsAsync(userId, toAdd, ct);

        db.ConversationMembers.AddRange(toAdd.Select(id => new ConversationMember { ConversationId = conversationId, UserId = id }));
        await db.SaveChangesAsync(ct);

        var names = await db.Users.Where(u => toAdd.Contains(u.Id)).Select(u => u.DisplayName).ToListAsync(ct);
        await messages.AddSystemMessageAsync(conversationId, me, "members_added:" + string.Join(", ", names), ct);
    }

    public async Task LeaveAsync(int userId, int conversationId, CancellationToken ct)
    {
        var (me, member) = await messages.RequireMemberAsync(userId, conversationId, ct);
        if (member.Conversation.Type != ConversationType.Group) throw AppException.BadRequest("ออกได้เฉพาะแชทกลุ่ม");

        db.ConversationMembers.Remove(member);
        // ถ้าแอดมินออก ให้สมาชิกที่อยู่นานที่สุดเป็นแอดมินแทน
        if (member.Role == MemberRole.Admin)
        {
            var next = await db.ConversationMembers
                .Where(m => m.ConversationId == conversationId && m.UserId != userId)
                .OrderBy(m => m.JoinedAt).FirstOrDefaultAsync(ct);
            if (next is not null && !await db.ConversationMembers.AnyAsync(m =>
                    m.ConversationId == conversationId && m.UserId != userId && m.Role == MemberRole.Admin, ct))
                next.Role = MemberRole.Admin;
        }
        await db.SaveChangesAsync(ct);
        await messages.AddSystemMessageAsync(conversationId, me, "member_left", ct);
    }

    private async Task EnsureAllFriendsAsync(int userId, List<int> ids, CancellationToken ct)
    {
        foreach (var id in ids)
            if (!await friends.AreFriendsAsync(userId, id, ct))
                throw AppException.BadRequest("เพิ่มเข้ากลุ่มได้เฉพาะคนที่เป็นเพื่อนกับคุณ");
    }
}
