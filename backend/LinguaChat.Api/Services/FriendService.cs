using LinguaChat.Api.Common;
using LinguaChat.Api.Dtos;
using LinguaChat.Data;
using LinguaChat.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinguaChat.Api.Services;

public class FriendService(AppDbContext db)
{
    public Task<bool> AreFriendsAsync(int a, int b, CancellationToken ct = default) =>
        db.Friendships.AnyAsync(f => f.Status == FriendshipStatus.Accepted &&
            ((f.RequesterId == a && f.AddresseeId == b) || (f.RequesterId == b && f.AddresseeId == a)), ct);

    public async Task<List<UserDto>> GetFriendsAsync(int userId, CancellationToken ct)
    {
        var friends = await db.Friendships
            .Where(f => f.Status == FriendshipStatus.Accepted && (f.RequesterId == userId || f.AddresseeId == userId))
            .Select(f => f.RequesterId == userId ? f.Addressee : f.Requester)
            .OrderBy(u => u.DisplayName)
            .ToListAsync(ct);
        return friends.Select(u => u.ToDto()).ToList();
    }

    public async Task<FriendRequestsDto> GetPendingAsync(int userId, CancellationToken ct)
    {
        var pending = await db.Friendships
            .Include(f => f.Requester).Include(f => f.Addressee)
            .Where(f => f.Status == FriendshipStatus.Pending && (f.RequesterId == userId || f.AddresseeId == userId))
            .OrderByDescending(f => f.CreatedAt)
            .ToListAsync(ct);
        return new FriendRequestsDto(
            pending.Where(f => f.AddresseeId == userId).Select(ToDto).ToList(),
            pending.Where(f => f.RequesterId == userId).Select(ToDto).ToList());
    }

    /// <summary>
    /// ส่งคำขอเป็นเพื่อน — กฎ:
    /// 1) ห้ามแอดตัวเอง  2) ถ้าเป็นเพื่อนอยู่แล้ว/ส่งไปแล้ว → error
    /// 3) ถ้าอีกฝ่ายส่งคำขอมาหาเราอยู่แล้ว → ตอบรับอัตโนมัติ  4) ถ้าเคยถูกปฏิเสธ → ส่งใหม่ได้
    /// </summary>
    public async Task<FriendRequestDto> SendRequestAsync(int userId, string username, CancellationToken ct)
    {
        var target = await db.Users.FirstOrDefaultAsync(u => u.Username == username.Trim().ToLower(), ct)
                     ?? throw AppException.NotFound("ไม่พบผู้ใช้นี้");
        if (target.Id == userId) throw AppException.BadRequest("ไม่สามารถเพิ่มตัวเองเป็นเพื่อนได้");

        var existing = await db.Friendships.Include(f => f.Requester).Include(f => f.Addressee)
            .FirstOrDefaultAsync(f => (f.RequesterId == userId && f.AddresseeId == target.Id) ||
                                      (f.RequesterId == target.Id && f.AddresseeId == userId), ct);

        if (existing is not null)
        {
            switch (existing.Status)
            {
                case FriendshipStatus.Accepted:
                    throw AppException.Conflict("เป็นเพื่อนกันอยู่แล้ว");
                case FriendshipStatus.Pending when existing.RequesterId == userId:
                    throw AppException.Conflict("ส่งคำขอไปแล้ว รอการตอบรับ");
                case FriendshipStatus.Pending:
                    existing.Status = FriendshipStatus.Accepted;
                    existing.RespondedAt = DateTime.UtcNow;
                    await db.SaveChangesAsync(ct);
                    return ToDto(existing);
                case FriendshipStatus.Declined:
                    db.Friendships.Remove(existing);
                    break;
            }
        }

        var me = await db.Users.FindAsync([userId], ct);
        var request = new Friendship { RequesterId = userId, Requester = me!, AddresseeId = target.Id, Addressee = target };
        db.Friendships.Add(request);
        await db.SaveChangesAsync(ct);
        return ToDto(request);
    }

    public async Task<FriendRequestDto> RespondAsync(int userId, int requestId, bool accept, CancellationToken ct)
    {
        var req = await db.Friendships.Include(f => f.Requester).Include(f => f.Addressee)
            .FirstOrDefaultAsync(f => f.Id == requestId, ct) ?? throw AppException.NotFound("ไม่พบคำขอ");
        if (req.AddresseeId != userId) throw AppException.Forbidden("คุณไม่ใช่ผู้รับคำขอนี้");
        if (req.Status != FriendshipStatus.Pending) throw AppException.Conflict("คำขอนี้ถูกตอบไปแล้ว");

        req.Status = accept ? FriendshipStatus.Accepted : FriendshipStatus.Declined;
        req.RespondedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return ToDto(req);
    }

    public async Task CancelRequestAsync(int userId, int requestId, CancellationToken ct)
    {
        var req = await db.Friendships.FirstOrDefaultAsync(f => f.Id == requestId, ct) ?? throw AppException.NotFound("ไม่พบคำขอ");
        if (req.RequesterId != userId || req.Status != FriendshipStatus.Pending)
            throw AppException.Forbidden("ยกเลิกคำขอนี้ไม่ได้");
        db.Friendships.Remove(req);
        await db.SaveChangesAsync(ct);
    }

    public async Task UnfriendAsync(int userId, int friendId, CancellationToken ct)
    {
        var f = await db.Friendships.FirstOrDefaultAsync(f => f.Status == FriendshipStatus.Accepted &&
            ((f.RequesterId == userId && f.AddresseeId == friendId) || (f.RequesterId == friendId && f.AddresseeId == userId)), ct)
            ?? throw AppException.NotFound("ไม่ได้เป็นเพื่อนกัน");
        db.Friendships.Remove(f);
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<UserSearchResult>> SearchAsync(int userId, string q, CancellationToken ct)
    {
        q = (q ?? "").Trim();
        if (q.Length == 0) return [];
        var pattern = $"%{q.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
        var users = await db.Users
            .Where(u => u.Id != userId && (EF.Functions.ILike(u.Username, pattern) || EF.Functions.ILike(u.DisplayName, pattern)))
            .OrderBy(u => u.Username).Take(20).ToListAsync(ct);

        var ids = users.Select(u => u.Id).ToList();
        var relations = await db.Friendships
            .Where(f => f.Status != FriendshipStatus.Declined &&
                        ((f.RequesterId == userId && ids.Contains(f.AddresseeId)) || (f.AddresseeId == userId && ids.Contains(f.RequesterId))))
            .ToListAsync(ct);

        return users.Select(u =>
        {
            var f = relations.FirstOrDefault(r => r.RequesterId == u.Id || r.AddresseeId == u.Id);
            var relation = f switch
            {
                null => "none",
                { Status: FriendshipStatus.Accepted } => "friend",
                _ when f.RequesterId == userId => "outgoing",
                _ => "incoming",
            };
            return new UserSearchResult(u.ToDto(), relation);
        }).ToList();
    }

    private static FriendRequestDto ToDto(Friendship f) =>
        new(f.Id, f.Requester.ToDto(), f.Addressee.ToDto(), f.Status.ToString(), f.CreatedAt);
}
