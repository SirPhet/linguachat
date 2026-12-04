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

/// <summary>
/// เดาภาษาจากตัวอักษรที่พิมพ์ ผู้ใช้จึงพิมพ์ภาษาอะไรก็ได้ ไม่ต้องตรงกับภาษาที่ตั้งไว้
/// ภาษาที่ใช้ตัวอักษรละตินเหมือนกัน (อังกฤษ ฝรั่งเศส เยอรมัน ...) แยกจากตัวอักษรไม่ได้ จึงใช้ภาษาที่ผู้ส่งตั้งไว้ช่วยตัดสิน
/// </summary>
public static class LanguageDetector
{
    private static readonly HashSet<string> LatinLanguages = ["en", "vi", "id", "fr", "de", "es"];
    private const string VietnameseLetters = "ăâđêôơưạảấầẩẫậắằẳẵặẹẻẽếềểễệỉịọỏốồổỗộớờởỡợụủứừửữựỳỵỷỹ";

    public static string Detect(string text, string senderLanguage)
    {
        int thai = 0, kana = 0, hangul = 0, han = 0, latin = 0, viet = 0;
        foreach (var ch in text)
        {
            if (ch is >= '฀' and <= '๿') thai++;
            else if (ch is >= '぀' and <= 'ヿ') kana++;
            else if (ch is >= '가' and <= '힯' or >= 'ᄀ' and <= 'ᇿ') hangul++;
            else if (ch is >= '一' and <= '鿿') han++;
            else if (char.IsLetter(ch) && ch < 'ɐ' || VietnameseLetters.Contains(char.ToLowerInvariant(ch)))
            {
                latin++;
                if (VietnameseLetters.Contains(char.ToLowerInvariant(ch))) viet++;
            }
        }

        var asian = thai + kana + hangul + han;
        if (asian == 0 && latin == 0) return senderLanguage;           // อีโมจิ ตัวเลข ฯลฯ
        if (asian >= latin * 0.3)
        {
            if (kana > 0) return "ja";                                 // มีฮิรางานะ/คาตาคานะ = ญี่ปุ่นแน่นอน
            var max = new[] { (thai, "th"), (hangul, "ko"), (han, "zh") }.MaxBy(x => x.Item1);
            if (max.Item2 == "zh" && senderLanguage == "ja") return "ja"; // คันจิล้วน ถ้าผู้ส่งตั้งญี่ปุ่นไว้ ถือเป็นญี่ปุ่น
            return max.Item2;
        }
        if (viet > 0) return "vi";
        return LatinLanguages.Contains(senderLanguage) ? senderLanguage : "en";
    }
}

/// <summary>ตัวแปลภาษา — เปลี่ยน provider ได้โดยไม่ต้องแก้ส่วนอื่นของระบบ</summary>
public interface ITranslator
{
    string Name { get; }
    Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default);
    /// <summary>สาเหตุที่แปลไม่ได้ครั้งล่าสุด (ไว้ดูในหน้าเช็กตัวแปล /api/translate/status)</summary>
    string? LastError => null;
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
    public string? LastError { get; private set; }

    private static string Code(string lang) => lang switch { "zh" => "zh-CN", _ => lang };

    public async Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text) || from == to) return null;
        LastError = null;
        try
        {
            var url = $"get?q={Uri.EscapeDataString(text)}&langpair={Code(from)}|{Code(to)}";
            if (_email.Length > 0) url += $"&de={Uri.EscapeDataString(_email)}";
            using var res = await http.GetAsync(url, ct);
            var body = await res.Content.ReadAsStringAsync(ct);
            if (!res.IsSuccessStatusCode) return Fail($"HTTP {(int)res.StatusCode}: {Short(body)}", from, to);
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var status = root.GetProperty("responseStatus");
            var ok = status.ValueKind == JsonValueKind.Number ? status.GetInt32() == 200 : status.GetString() == "200";
            // เช่น โควต้าหมด: responseStatus 429 + "MYMEMORY WARNING: YOU USED ALL AVAILABLE FREE TRANSLATIONS..."
            if (!ok) return Fail($"status {status}: {Short(root.GetProperty("responseDetails").ToString())}", from, to);
            var translated = root.GetProperty("responseData").GetProperty("translatedText").GetString();
            return string.IsNullOrWhiteSpace(translated) ? null : System.Net.WebUtility.HtmlDecode(translated);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            return Fail(ex.Message, from, to);
        }
    }

    private string? Fail(string error, string from, string to)
    {
        LastError = error;
        log.LogWarning("MyMemory translate failed ({From}->{To}): {Error}", from, to, error);
        return null;
    }

    internal static string Short(string s) => s.Length > 200 ? s[..200] + "…" : s;
}

/// <summary>
/// Google Translate แบบฟรี (endpoint ของ client "gtx") — ไม่ต้องใช้ API key คุณภาพดีกว่า MyMemory
/// ไม่ใช่ API ทางการ ถ้าใช้ไม่ได้ระบบจะไปใช้ตัวสำรองต่อ (ดู FallbackTranslator)
/// </summary>
public class GoogleFreeTranslator(HttpClient http, ILogger<GoogleFreeTranslator> log) : ITranslator
{
    public string Name => "Google";
    public string? LastError { get; private set; }

    private static string Code(string lang) => lang switch { "zh" => "zh-CN", _ => lang };

    public async Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text) || from == to) return null;
        LastError = null;
        try
        {
            // ส่งข้อความแบบ POST เพื่อให้ข้อความยาว (สูงสุด 2,000 ตัวอักษร) ไม่ติดความยาว URL
            using var body = new FormUrlEncodedContent([new("q", text)]);
            using var res = await http.PostAsync($"translate_a/single?client=gtx&sl={Code(from)}&tl={Code(to)}&dt=t", body, ct);
            if (!res.IsSuccessStatusCode)
            {
                LastError = $"HTTP {(int)res.StatusCode}: {MyMemoryTranslator.Short(await res.Content.ReadAsStringAsync(ct))}";
                log.LogWarning("Google translate failed ({From}->{To}): {Error}", from, to, LastError);
                return null;
            }
            // ผลลัพธ์: [[["คำแปลท่อน 1","ต้นฉบับ",...],["คำแปลท่อน 2",...]], ...] → เอาคำแปลทุกท่อนมาต่อกัน
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
            var sb = new System.Text.StringBuilder();
            foreach (var seg in doc.RootElement[0].EnumerateArray())
                if (seg.ValueKind == JsonValueKind.Array && seg[0].ValueKind == JsonValueKind.String)
                    sb.Append(seg[0].GetString());
            var translated = sb.ToString();
            return string.IsNullOrWhiteSpace(translated) ? null : translated;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException
                                       or InvalidOperationException or IndexOutOfRangeException)
        {
            LastError = ex.Message;
            log.LogWarning("Google translate failed ({From}->{To}): {Error}", from, to, ex.Message);
            return null;
        }
    }
}

/// <summary>
/// Azure AI Translator — API ทางการของ Microsoft ฟรี 2 ล้านตัวอักษร/เดือน (แผน F0)
/// ใช้เมื่อใส่ Translation:AzureKey (และ Translation:AzureRegion ถ้า resource ไม่ใช่ global)
/// </summary>
public class AzureTranslator(HttpClient http, IConfiguration config, ILogger<AzureTranslator> log) : ITranslator
{
    private readonly string _key = config["Translation:AzureKey"] ?? "";
    private readonly string _region = config["Translation:AzureRegion"] ?? "";

    public string Name => "Azure";
    public bool IsConfigured => _key.Length > 0;
    public string? LastError { get; private set; }

    private static string Code(string lang) => lang switch { "zh" => "zh-Hans", _ => lang };

    public async Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text) || from == to) return null;
        LastError = null;
        if (!IsConfigured) { LastError = "ยังไม่ได้ใส่ Translation:AzureKey"; return null; }
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"translate?api-version=3.0&from={Code(from)}&to={Code(to)}")
            {
                Content = JsonContent.Create(new[] { new { Text = text } }),
            };
            req.Headers.Add("Ocp-Apim-Subscription-Key", _key);
            if (_region.Length > 0) req.Headers.Add("Ocp-Apim-Subscription-Region", _region);
            using var res = await http.SendAsync(req, ct);
            var body = await res.Content.ReadAsStringAsync(ct);
            if (!res.IsSuccessStatusCode)
            {
                LastError = $"HTTP {(int)res.StatusCode}: {MyMemoryTranslator.Short(body)}";
                log.LogWarning("Azure translate failed ({From}->{To}): {Error}", from, to, LastError);
                return null;
            }
            // ผลลัพธ์: [{"translations":[{"text":"...","to":"ja"}]}]
            using var doc = JsonDocument.Parse(body);
            var translated = doc.RootElement[0].GetProperty("translations")[0].GetProperty("text").GetString();
            return string.IsNullOrWhiteSpace(translated) ? null : translated;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException
                                       or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException)
        {
            LastError = ex.Message;
            log.LogWarning("Azure translate failed ({From}->{To}): {Error}", from, to, ex.Message);
            return null;
        }
    }
}

/// <summary>ลองตัวแปลตามลำดับ ตัวแรกแปลไม่ได้ (เช่น โควต้าหมด) ก็ใช้ตัวถัดไป</summary>
public class FallbackTranslator(params ITranslator[] translators) : ITranslator
{
    public IReadOnlyList<ITranslator> Translators => translators;
    public string Name => string.Join("+", translators.Select(t => t.Name));

    public async Task<string?> TranslateAsync(string text, string from, string to, CancellationToken ct = default)
    {
        foreach (var t in translators)
            if (await t.TranslateAsync(text, from, to, ct) is { } result) return result;
        return null;
    }
}

/// <summary>
/// Business logic ของการแปล: แปลครั้งเดียวแล้วเก็บ cache ไว้ในตาราง MessageTranslation
/// </summary>
public class TranslationService(AppDbContext db, ITranslator translator)
{
    /// <summary>ภาษาที่ทุกคนอ่านได้ ข้อความที่พิมพ์เป็นภาษานี้แสดงตามต้นฉบับ ไม่แปล</summary>
    public const string SharedLanguage = "en";

    public string ProviderName => translator.Name;

    /// <summary>ข้อความนี้ต้องแปลให้คนที่อ่านภาษา lang ไหม</summary>
    public static bool NeedsTranslation(Message m, string lang) =>
        m.Type == MessageType.Text && !m.IsUnsent && m.SourceLanguage != lang && m.SourceLanguage != SharedLanguage;

    public Task<string?> TranslateTextAsync(string text, string from, string to, CancellationToken ct = default) =>
        translator.TranslateAsync(text, from, to, ct);

    /// <summary>แปลข้อความเป็นทุกภาษาที่ระบุ (ใช้ตอนส่ง: แปลเป็นภาษาของสมาชิกทุกคนในห้อง)</summary>
    public async Task TranslateIntoAsync(Message msg, IEnumerable<string> targetLanguages, CancellationToken ct = default)
    {
        foreach (var lang in targetLanguages.Distinct())
        {
            if (!NeedsTranslation(msg, lang) || msg.Translations.Any(t => t.TargetLanguage == lang)) continue;
            var text = await translator.TranslateAsync(msg.Content, msg.SourceLanguage, lang, ct);
            if (text is null) continue;
            msg.Translations.Add(new MessageTranslation { TargetLanguage = lang, TranslatedText = text, Provider = translator.Name });
        }
        await SaveIgnoringRacesAsync(ct);
    }

    /// <summary>เติมคำแปลที่ยังไม่มีใน cache เช่น ผู้ใช้เพิ่งเปลี่ยนภาษา ข้อความเก่าทั้งของเพื่อนและของตัวเองจะถูกแปลเป็นภาษาใหม่</summary>
    public async Task FillMissingAsync(IEnumerable<Message> messages, string lang, CancellationToken ct = default)
    {
        var missing = messages
            .Where(m => NeedsTranslation(m, lang) && m.Translations.All(t => t.TargetLanguage != lang))
            .Take(50) // เท่ากับจำนวนข้อความที่โหลดต่อหน้า
            .ToList();
        if (missing.Count == 0) return;

        // แปลพร้อมกันทีละหลายข้อความ เปลี่ยนภาษาแล้วข้อความเก่าขึ้นเป็นภาษาใหม่เร็วขึ้น
        var results = new string?[missing.Count];
        await Parallel.ForEachAsync(Enumerable.Range(0, missing.Count),
            new ParallelOptions { MaxDegreeOfParallelism = 6, CancellationToken = ct },
            async (i, token) => results[i] = await translator.TranslateAsync(missing[i].Content, missing[i].SourceLanguage, lang, token));

        // บริการแปลฟรีบางครั้งปฏิเสธคำขอที่มาพร้อมกันเยอะ ลองใหม่อีกรอบทีละข้อความ
        for (var i = 0; i < missing.Count; i++)
            results[i] ??= await translator.TranslateAsync(missing[i].Content, missing[i].SourceLanguage, lang, ct);

        for (var i = 0; i < missing.Count; i++)
        {
            if (results[i] is not { } text) continue;
            missing[i].Translations.Add(new MessageTranslation { TargetLanguage = lang, TranslatedText = text, Provider = translator.Name });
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
