using System.Reflection;
using LinguaChat.Api.Common;
using LinguaChat.Api.Dtos;
using LinguaChat.Api.Services;
using LinguaChat.Data;
using LinguaChat.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LinguaChat.Api.Controllers;

[ApiController]
[Authorize]
public abstract class AppController : ControllerBase
{
    protected int UserId => User.GetUserId();
}

// ===================== Auth / Profile =====================
[Route("api/auth")]
public class AuthController(AuthService auth, AppDbContext db) : AppController
{
    [AllowAnonymous, HttpPost("register")]
    public Task<AuthResponse> Register(RegisterRequest req, CancellationToken ct) => auth.RegisterAsync(req, ct);

    [AllowAnonymous, HttpPost("login")]
    public Task<AuthResponse> Login(LoginRequest req, CancellationToken ct) => auth.LoginAsync(req, ct);

    [HttpGet("me")]
    public async Task<UserDto> Me(CancellationToken ct) =>
        (await db.Users.FindAsync([UserId], ct) ?? throw AppException.NotFound("ไม่พบผู้ใช้")).ToDto();

    [HttpPut("me")]
    public Task<UserDto> UpdateMe(UpdateMeRequest req, CancellationToken ct) => auth.UpdateMeAsync(UserId, req, ct);
}

// ===================== Users / Friends =====================
[Route("api/users")]
public class UsersController(FriendService friends) : AppController
{
    [HttpGet("search")]
    public Task<List<UserSearchResult>> Search([FromQuery] string q, CancellationToken ct) => friends.SearchAsync(UserId, q, ct);
}

[Route("api/friends")]
public class FriendsController(FriendService friends) : AppController
{
    [HttpGet]
    public Task<List<UserDto>> List(CancellationToken ct) => friends.GetFriendsAsync(UserId, ct);

    [HttpDelete("{friendId:int}")]
    public async Task<IActionResult> Unfriend(int friendId, CancellationToken ct)
    {
        await friends.UnfriendAsync(UserId, friendId, ct);
        return NoContent();
    }

    [HttpGet("requests")]
    public Task<FriendRequestsDto> Requests(CancellationToken ct) => friends.GetPendingAsync(UserId, ct);

    [HttpPost("requests")]
    public Task<FriendRequestDto> Send(SendFriendRequest req, CancellationToken ct) => friends.SendRequestAsync(UserId, req.Username, ct);

    [HttpPost("requests/{id:int}/accept")]
    public Task<FriendRequestDto> Accept(int id, CancellationToken ct) => friends.RespondAsync(UserId, id, true, ct);

    [HttpPost("requests/{id:int}/decline")]
    public Task<FriendRequestDto> Decline(int id, CancellationToken ct) => friends.RespondAsync(UserId, id, false, ct);

    [HttpDelete("requests/{id:int}")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        await friends.CancelRequestAsync(UserId, id, ct);
        return NoContent();
    }
}

// ===================== Conversations & Messages =====================
[Route("api/conversations")]
public class ConversationsController(ConversationService conversations, MessageService messages) : AppController
{
    [HttpGet]
    public Task<List<ConversationSummaryDto>> List(CancellationToken ct) => conversations.GetMyConversationsAsync(UserId, ct);

    [HttpGet("{id:int}")]
    public Task<ConversationDetailDto> Get(int id, CancellationToken ct) => conversations.GetDetailAsync(UserId, id, ct);

    [HttpPost("direct")]
    public async Task<ConversationDetailDto> OpenDirect(OpenDirectRequest req, CancellationToken ct) =>
        await conversations.GetDetailAsync(UserId, await conversations.OpenDirectAsync(UserId, req.FriendUserId, ct), ct);

    [HttpPost("group")]
    public async Task<ConversationDetailDto> CreateGroup(CreateGroupRequest req, CancellationToken ct) =>
        await conversations.GetDetailAsync(UserId, await conversations.CreateGroupAsync(UserId, req, ct), ct);

    [HttpPost("{id:int}/members")]
    public async Task<ConversationDetailDto> AddMembers(int id, AddMembersRequest req, CancellationToken ct)
    {
        await conversations.AddMembersAsync(UserId, id, req.UserIds, ct);
        return await conversations.GetDetailAsync(UserId, id, ct);
    }

    [HttpDelete("{id:int}/members/me")]
    public async Task<IActionResult> Leave(int id, CancellationToken ct)
    {
        await conversations.LeaveAsync(UserId, id, ct);
        return NoContent();
    }

    /// <summary>ดึงข้อความ: ไม่ใส่ parameter = ล่าสุด, beforeId = เลื่อนดูย้อนหลัง</summary>
    [HttpGet("{id:int}/messages")]
    public Task<List<MessageDto>> Messages(int id, [FromQuery] long? beforeId, [FromQuery] int limit = 50, CancellationToken ct = default) =>
        messages.GetMessagesAsync(UserId, id, beforeId, null, limit, ct);

    /// <summary>Polling ทุก 2 วินาที: ข้อความใหม่หลัง afterId + ข้อความที่ถูก unsend หลัง since</summary>
    [HttpGet("{id:int}/messages/updates")]
    public Task<MessageUpdatesDto> Updates(int id, [FromQuery] long afterId, [FromQuery] DateTime? since, CancellationToken ct) =>
        messages.GetUpdatesAsync(UserId, id, afterId, since, ct);

    [HttpPost("{id:int}/messages")]
    public Task<MessageDto> Send(int id, SendMessageRequest req, CancellationToken ct) => messages.SendAsync(UserId, id, req, ct);

    [HttpPost("{id:int}/read")]
    public async Task<IActionResult> MarkRead(int id, MarkReadRequest req, CancellationToken ct)
    {
        await messages.MarkReadAsync(UserId, id, req.MessageId, ct);
        return NoContent();
    }
}

[Route("api/messages")]
public class MessagesController(MessageService messages) : AppController
{
    /// <summary>Unsend (ยกเลิกข้อความ)</summary>
    [HttpDelete("{id:long}")]
    public Task<MessageDto> Unsend(long id, CancellationToken ct) => messages.UnsendAsync(UserId, id, ct);
}

// ===================== Uploads =====================
[Route("api/uploads")]
public class UploadsController(AppDbContext db) : AppController
{
    private static readonly Dictionary<string, string> AllowedTypes = new()
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png",
        [".gif"] = "image/gif", [".webp"] = "image/webp",
    };
    private const long MaxBytes = 5 * 1024 * 1024;

    [HttpPost("image")]
    [RequestSizeLimit(MaxBytes + 64 * 1024)]
    public async Task<object> UploadImage(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw AppException.BadRequest("ไม่พบไฟล์");
        if (file.Length > MaxBytes) throw AppException.BadRequest("ไฟล์ใหญ่เกิน 5MB");
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedTypes.TryGetValue(ext, out var contentType) || !file.ContentType.StartsWith("image/"))
            throw AppException.BadRequest("รองรับเฉพาะไฟล์รูป jpg, png, gif, webp");

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        var image = new UploadedImage
        {
            Name = $"{Guid.NewGuid():N}{ext}",
            ContentType = contentType,
            Data = ms.ToArray(),
            UploaderId = UserId,
        };
        db.UploadedImages.Add(image);
        await db.SaveChangesAsync(ct);
        return new { url = $"/uploads/{image.Name}" };
    }

    /// <summary>ส่งรูปให้เบราว์เซอร์ (แท็ก img แนบ token ไม่ได้ จึงเปิดให้ดูได้ถ้ารู้ชื่อไฟล์ที่สุ่มไว้)</summary>
    [HttpGet("/uploads/{name}")]
    [AllowAnonymous]
    [ResponseCache(Duration = 31536000)]  // ชื่อไฟล์ไม่ซ้ำและไม่เปลี่ยน แคชได้นาน
    public async Task<IActionResult> GetImage(string name, CancellationToken ct)
    {
        var image = await db.UploadedImages.AsNoTracking().FirstOrDefaultAsync(x => x.Name == name, ct);
        return image is null ? NotFound() : File(image.Data, image.ContentType);
    }
}

// ===================== Translation / Phrasebook / Meta =====================
[Route("api")]
public class MetaController(TranslationService translation, AppDbContext db, IServiceProvider services) : AppController
{
    [AllowAnonymous, HttpGet("languages")]
    public List<LanguageDto> GetLanguages() => Languages.All;

    private static readonly DateTime StartedAt = DateTime.UtcNow;

    /// <summary>เวอร์ชันที่รันอยู่ ใช้เช็คว่าเว็บจริงอัปเดตเป็นโค้ดล่าสุดหรือยัง</summary>
    [AllowAnonymous, HttpGet("version")]
    public object GetVersion()
    {
        var version = typeof(MetaController).Assembly
            .GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";
        // Render ใส่ commit ที่ deploy มาให้ใน RENDER_GIT_COMMIT ส่วนรันในเครื่องจะเป็น local
        var commit = Environment.GetEnvironmentVariable("RENDER_GIT_COMMIT") is { Length: >= 7 } c ? c[..7] : "local";
        return new { version = version.Split('+')[0], commit, startedAt = StartedAt };
    }

    /// <summary>ดูตัวอย่างคำแปลก่อนส่ง ("เพื่อนจะเห็นว่าอะไร")</summary>
    [HttpPost("translate")]
    public async Task<TranslateResponse> Translate(TranslateRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Text) || req.Text.Length > MessageService.MaxTextLength)
            throw AppException.BadRequest("ข้อความว่างหรือยาวเกินไป");
        if (!Languages.IsSupported(req.To) || (req.From is not null && !Languages.IsSupported(req.From)))
            throw AppException.BadRequest("ไม่รองรับภาษานี้");
        var from = req.From ?? LanguageDetector.Detect(req.Text, (await db.Users.FindAsync([UserId], ct))?.PreferredLanguage ?? "th");
        // ภาษาอังกฤษทุกคนอ่านได้ เพื่อนจะเห็นตามต้นฉบับ จึงไม่ต้องแปล
        if (from == TranslationService.SharedLanguage) return new TranslateResponse(null, translation.ProviderName);
        return new TranslateResponse(await translation.TranslateTextAsync(req.Text, from, req.To, ct), translation.ProviderName);
    }

    /// <summary>เช็กว่าบนเซิร์ฟเวอร์นี้ตัวแปลแต่ละตัวใช้ได้ไหม (ลองแปล "สวัสดีครับ" เป็นญี่ปุ่น) ถ้าใช้ไม่ได้บอกสาเหตุ</summary>
    [AllowAnonymous, HttpGet("translate/status")]
    public async Task<object> TranslateStatus(CancellationToken ct)
    {
        ITranslator[] all = [services.GetRequiredService<AzureTranslator>(),
                             services.GetRequiredService<GoogleFreeTranslator>(),
                             services.GetRequiredService<MyMemoryTranslator>()];
        var results = new List<object>();
        foreach (var t in all)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var text = await t.TranslateAsync("สวัสดีครับ", "th", "ja", ct);
            results.Add(new { provider = t.Name, ok = text is not null, result = text, error = t.LastError, ms = sw.ElapsedMilliseconds });
        }
        return new { inUse = translation.ProviderName, providers = results };
    }
}

[Route("api/phrases")]
public class PhrasesController(AppDbContext db) : AppController
{
    [HttpGet]
    public async Task<List<PhraseDto>> List(CancellationToken ct) =>
        (await db.SavedPhrases.Where(p => p.UserId == UserId).OrderByDescending(p => p.CreatedAt).ToListAsync(ct))
        .Select(ToDto).ToList();

    [HttpPost]
    public async Task<PhraseDto> Save(SavePhraseRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.OriginalText) || string.IsNullOrWhiteSpace(req.TranslatedText))
            throw AppException.BadRequest("ข้อมูลไม่ครบ");
        if (!Languages.IsSupported(req.SourceLanguage) || !Languages.IsSupported(req.TargetLanguage))
            throw AppException.BadRequest("ไม่รองรับภาษานี้");
        var phrase = new SavedPhrase
        {
            UserId = UserId, MessageId = req.MessageId,
            OriginalText = req.OriginalText.Trim(), SourceLanguage = req.SourceLanguage,
            TranslatedText = req.TranslatedText.Trim(), TargetLanguage = req.TargetLanguage,
            Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim(),
        };
        db.SavedPhrases.Add(phrase);
        await db.SaveChangesAsync(ct);
        return ToDto(phrase);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var phrase = await db.SavedPhrases.FirstOrDefaultAsync(p => p.Id == id && p.UserId == UserId, ct)
                     ?? throw AppException.NotFound("ไม่พบรายการ");
        db.SavedPhrases.Remove(phrase);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static PhraseDto ToDto(SavedPhrase p) =>
        new(p.Id, p.MessageId, p.OriginalText, p.SourceLanguage, p.TranslatedText, p.TargetLanguage, p.Note, p.CreatedAt);
}
