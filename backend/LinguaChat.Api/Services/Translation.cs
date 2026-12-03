using System.Text.Json;
using LinguaChat.Api.Dtos;
using LinguaChat.Data;
using LinguaChat.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinguaChat.Api.Services;

public static class Languages
{
    public static readonly List<LanguageDto> All =
    [
        new("th", "ไทย", "🇹🇭"),
        new("en", "English", "🇬🇧"),
        new("ja", "日本語", "🇯🇵"),
        new("ko", "한국어", "🇰🇷"),
        new("zh", "中文", "🇨🇳"),
        new("vi", "Tiếng Việt", "🇻🇳"),
        new("id", "Bahasa Indonesia", "🇮🇩"),
        new("fr", "Français", "🇫🇷"),
        new("de", "Deutsch", "🇩🇪"),
        new("es", "Español", "🇪🇸"),
    ];

    public static bool IsSupported(string? code) => code is not null && All.Any(l => l.Code == code);
}

/// <summary>ตัวแปลภาษา — เปลี่ยน provider ได้โดยไม่ต้องแก้ส่วนอื่นของระบบ</summary>
public interface ITranslator
{
    string Name { get; }
    Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default);
}

/// <summary>ไม่แปล (ใช้ตอนไม่มีอินเทอร์เน็ต หรือทดสอบ)</summary>
public class NoTranslator : ITranslator
{
    public string Name => "None";
    public Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default) =>
        Task.FromResult<string?>(null);
}

/// <summary>
/// MyMemory (https://mymemory.translated.net) — ฟรี ไม่ต้องใช้ API key (จำกัดประมาณ 5,000 ตัวอักษร/วัน/IP)
/// </summary>
public class MyMemoryTranslator(HttpClient http, IConfiguration config, ILogger<MyMemoryTranslator> log) : ITranslator
{
    // ใส่อีเมลใน Translation:MyMemoryEmail แล้ว MyMemory ให้โควต้าเพิ่มเป็นประมาณ 50,000 ตัวอักษร/วัน
    private readonly string _email = config["Translation:MyMemoryEmail"] ?? "";

    public string Name => "MyMemory";

    private static string Code(string lang) => lang switch { "zh" => "zh-CN", _ => lang };

    public async Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text) || from == to) return null;
        try
        {
            var url = $"get?q={Uri.EscapeDataString(text)}&langpair={Code(from)}|{Code(to)}";
            if (_email.Length > 0) url += $"&de={Uri.EscapeDataString(_email)}";
            using var res = await http.GetAsync(url, ct);
            if (!res.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            var status = root.GetProperty("responseStatus");
            var ok = status.ValueKind == JsonValueKind.Number ? status.GetInt32() == 200 : status.GetString() == "200";
            if (!ok) return null;
            var translated = root.GetProperty("responseData").GetProperty("translatedText").GetString();
            return string.IsNullOrWhiteSpace(translated) ? null : System.Net.WebUtility.HtmlDecode(translated);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            log.LogWarning("Translation failed ({From}->{To}): {Error}", from, to, ex.Message);
            return null;
        }
    }
}

/// <summary>
/// Business logic ของการแปล: แปลครั้งเดียวแล้วเก็บ cache ไว้ในตาราง MessageTranslation
/// </summary>
public class TranslationService(AppDbContext db, ITranslator translator)
{
    public string ProviderName => translator.Name;

    public Task<string?> TranslateTextAsync(string text, string from, string to, CancellationToken ct = default) =>
        translator.TranslateAsync(text, from, to, ct);

    /// <summary>แปลข้อความเป็นทุกภาษาที่ระบุ (ใช้ตอนส่ง: แปลเป็นภาษาของสมาชิกทุกคนในห้อง)</summary>
    public async Task TranslateIntoAsync(Message msg, IEnumerable<string> targetLanguages, CancellationToken ct = default)
    {
        if (msg.Type != MessageType.Text || msg.IsUnsent) return;
        foreach (var lang in targetLanguages.Distinct())
        {
            if (lang == msg.SourceLanguage || msg.Translations.Any(t => t.TargetLanguage == lang)) continue;
            var text = await translator.TranslateAsync(msg.Content, msg.SourceLanguage, lang, ct);
            if (text is null) continue;
            msg.Translations.Add(new MessageTranslation { TargetLanguage = lang, TranslatedText = text, Provider = translator.Name });
        }
        await SaveIgnoringRacesAsync(ct);
    }

    /// <summary>เติมคำแปลที่ยังไม่มีใน cache (เช่น ผู้ใช้เพิ่งเปลี่ยนภาษา)</summary>
    public async Task FillMissingAsync(IEnumerable<Message> messages, string lang, CancellationToken ct = default)
    {
        var missing = messages
            .Where(m => m.Type == MessageType.Text && !m.IsUnsent && m.SourceLanguage != lang
                        && m.Translations.All(t => t.TargetLanguage != lang))
            .Take(30) // จำกัดต่อครั้ง ไม่ให้ request ช้าเกินไป ที่เหลือจะแปลในรอบถัดไป
            .ToList();
        if (missing.Count == 0) return;

        foreach (var m in missing)
        {
            var text = await translator.TranslateAsync(m.Content, m.SourceLanguage, lang, ct);
            if (text is null) continue;
            m.Translations.Add(new MessageTranslation { TargetLanguage = lang, TranslatedText = text, Provider = translator.Name });
        }
        await SaveIgnoringRacesAsync(ct);
    }

    // ถ้าผู้ใช้ 2 คนแปลข้อความเดียวกันพร้อมกัน unique index จะชน — ไม่เป็นไร ใช้ของอีกคนได้
    private async Task SaveIgnoringRacesAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            foreach (var e in db.ChangeTracker.Entries<MessageTranslation>().Where(e => e.State == EntityState.Added).ToList())
                e.State = EntityState.Detached;
        }
    }
}
