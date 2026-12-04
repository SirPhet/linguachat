using System.Text;
using System.Text.Json.Serialization;
using LinguaChat.Api.Common;
using LinguaChat.Api.Services;
using LinguaChat.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- ตอนรันบน cloud (เช่น Render) ----------
// Render บอกพอร์ตผ่าน PORT และ Neon ให้ connection string แบบ URL ผ่าน DATABASE_URL
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
var connectionString = Environment.GetEnvironmentVariable("DATABASE_URL") is { Length: > 0 } dbUrl
    ? CloudConfig.FromDatabaseUrl(dbUrl)
    : config.GetConnectionString("Default");

// ---------- Data Access Layer (Entity Framework + PostgreSQL) ----------
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString));

// ---------- Domain Layer (business logic) ----------
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<FriendService>();
builder.Services.AddScoped<MessageService>();
builder.Services.AddScoped<ConversationService>();
builder.Services.AddScoped<TranslationService>();

// ตัวแปลภาษา: เลือกได้ใน appsettings.json → "Translation:Provider"
//   "Auto" (ค่าเริ่มต้น) = Azure (ถ้าใส่ AzureKey) → Google → MyMemory ตัวไหนแปลไม่ได้ใช้ตัวถัดไป
//   หรือเลือกตัวเดียว: "Azure" | "Google" | "MyMemory" | "None"
builder.Services.AddHttpClient<GoogleFreeTranslator>(c =>
{
    c.BaseAddress = new Uri("https://translate.googleapis.com/");
    c.Timeout = TimeSpan.FromSeconds(8);
});
builder.Services.AddHttpClient<AzureTranslator>(c =>
{
    c.BaseAddress = new Uri("https://api.cognitive.microsofttranslator.com/");
    c.Timeout = TimeSpan.FromSeconds(8);
});
builder.Services.AddHttpClient<MyMemoryTranslator>(c =>
{
    c.BaseAddress = new Uri("https://api.mymemory.translated.net/");
    c.Timeout = TimeSpan.FromSeconds(8);
});
builder.Services.AddTransient<ITranslator>(sp => config["Translation:Provider"] switch
{
    "None" => new NoTranslator(),
    "Azure" => sp.GetRequiredService<AzureTranslator>(),
    "Google" => sp.GetRequiredService<GoogleFreeTranslator>(),
    "MyMemory" => sp.GetRequiredService<MyMemoryTranslator>(),
    _ => new FallbackTranslator([
        .. sp.GetRequiredService<AzureTranslator>() is { IsConfigured: true } azure ? [azure] : Array.Empty<ITranslator>(),
        sp.GetRequiredService<GoogleFreeTranslator>(),
        sp.GetRequiredService<MyMemoryTranslator>()]),
});

// ---------- REST API ----------
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AppExceptionHandler>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = config["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = config["Jwt:Issuer"],
            ValidateLifetime = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!)),
        };
    });
builder.Services.AddAuthorization();

if (!builder.Environment.IsDevelopment() && config["Jwt:Key"]!.StartsWith("CHANGE-ME"))
    throw new InvalidOperationException("ต้องตั้ง Jwt__Key เป็นค่าสุ่มของตัวเองก่อนเปิดให้คนอื่นใช้");

builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(config.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5173"])
     .AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// สร้าง/อัปเดตตารางในฐานข้อมูลอัตโนมัติจาก EF Migrations
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try { db.Database.Migrate(); }
    catch (Exception ex)
    {
        app.Logger.LogCritical("เชื่อมต่อ PostgreSQL ไม่ได้ — รัน `docker compose up -d` ที่โฟลเดอร์โปรเจคก่อน ({Error})", ex.Message);
        throw;
    }
}

app.UseExceptionHandler();
if (app.Environment.IsDevelopment()) app.MapOpenApi();

// Presentation Layer ที่ build แล้ว (frontend → npm run build → wwwroot)
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapFallbackToFile("index.html");

app.Run();
