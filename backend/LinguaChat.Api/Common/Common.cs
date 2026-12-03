using System.Security.Claims;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LinguaChat.Api.Common;

/// <summary>ข้อผิดพลาดตามกฎของระบบ (Business Rule) — จะถูกแปลงเป็น HTTP status ให้อัตโนมัติ</summary>
public class AppException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public static AppException BadRequest(string msg) => new(StatusCodes.Status400BadRequest, msg);
    public static AppException Forbidden(string msg) => new(StatusCodes.Status403Forbidden, msg);
    public static AppException NotFound(string msg) => new(StatusCodes.Status404NotFound, msg);
    public static AppException Conflict(string msg) => new(StatusCodes.Status409Conflict, msg);
}

public class AppExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        if (ex is not AppException app) return false;
        ctx.Response.StatusCode = app.StatusCode;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = ctx,
            ProblemDetails = new ProblemDetails { Status = app.StatusCode, Title = app.Message },
        });
    }
}

public static class ClaimsExtensions
{
    public const string UserIdClaim = "uid";

    public static int GetUserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(UserIdClaim) ?? throw new UnauthorizedAccessException());
}
