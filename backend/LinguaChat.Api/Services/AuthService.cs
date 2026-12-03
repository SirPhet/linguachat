using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using LinguaChat.Api.Common;
using LinguaChat.Api.Dtos;
using LinguaChat.Data;
using LinguaChat.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace LinguaChat.Api.Services;

public partial class AuthService(AppDbContext db, IConfiguration config)
{
    private static readonly PasswordHasher<User> Hasher = new();

    [GeneratedRegex("^[a-z0-9_.]{3,32}$")]
    private static partial Regex UsernameRegex();

    public async Task<AuthResponse> RegisterAsync(RegisterRequest req, CancellationToken ct)
    {
        var username = (req.Username ?? "").Trim().ToLowerInvariant();
        if (!UsernameRegex().IsMatch(username))
            throw AppException.BadRequest("Username ต้องยาว 3-32 ตัว ใช้ได้เฉพาะ a-z, 0-9, _ และ .");
        if ((req.Password ?? "").Length < 6)
            throw AppException.BadRequest("รหัสผ่านต้องยาวอย่างน้อย 6 ตัวอักษร");
        if (!Languages.IsSupported(req.PreferredLanguage))
            throw AppException.BadRequest("ไม่รองรับภาษานี้");
        if (await db.Users.AnyAsync(u => u.Username == username, ct))
            throw AppException.Conflict("Username นี้ถูกใช้แล้ว");

        var displayName = string.IsNullOrWhiteSpace(req.DisplayName) ? username : req.DisplayName.Trim();
        var user = new User
        {
            Username = username,
            DisplayName = displayName.Length > 64 ? displayName[..64] : displayName,
            PreferredLanguage = req.PreferredLanguage,
        };
        user.PasswordHash = Hasher.HashPassword(user, req.Password!);
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return new AuthResponse(CreateToken(user), user.ToDto());
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest req, CancellationToken ct)
    {
        var username = (req.Username ?? "").Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username, ct);
        if (user is null || Hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password ?? "") == PasswordVerificationResult.Failed)
            throw new AppException(StatusCodes.Status401Unauthorized, "Username หรือรหัสผ่านไม่ถูกต้อง");
        return new AuthResponse(CreateToken(user), user.ToDto());
    }

    public async Task<UserDto> UpdateMeAsync(int userId, UpdateMeRequest req, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([userId], ct) ?? throw AppException.NotFound("ไม่พบผู้ใช้");
        if (req.DisplayName is not null)
        {
            var name = req.DisplayName.Trim();
            if (name.Length is 0 or > 64) throw AppException.BadRequest("ชื่อที่แสดงต้องยาว 1-64 ตัวอักษร");
            user.DisplayName = name;
        }
        if (req.PreferredLanguage is not null)
        {
            if (!Languages.IsSupported(req.PreferredLanguage)) throw AppException.BadRequest("ไม่รองรับภาษานี้");
            user.PreferredLanguage = req.PreferredLanguage;
        }
        if (req.AvatarUrl is not null)
        {
            if (req.AvatarUrl != "" && !req.AvatarUrl.StartsWith("/uploads/"))
                throw AppException.BadRequest("รูปโปรไฟล์ต้องอัปโหลดผ่านระบบ");
            user.AvatarUrl = req.AvatarUrl == "" ? null : req.AvatarUrl;
        }
        await db.SaveChangesAsync(ct);
        return user.ToDto();
    }

    private string CreateToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Issuer"],
            claims: [new Claim(ClaimsExtensions.UserIdClaim, user.Id.ToString()), new Claim("name", user.Username)],
            expires: DateTime.UtcNow.AddDays(7),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
