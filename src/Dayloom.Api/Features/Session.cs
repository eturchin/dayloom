using System.Security.Cryptography;
using System.Text;
using Dayloom.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Dayloom.Api.Features;

public class SessionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, DayloomDb db)
    {
        if (!context.Request.Path.StartsWithSegments("/api")) { await next(context); return; }
        if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
        {
            var origin = context.Request.Headers.Origin.ToString();
            var crossSite = context.Request.Headers["Sec-Fetch-Site"] == "cross-site";
            if (crossSite || (origin.Length > 0 && (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
                uri.Authority != context.Request.Host.Value || uri.Scheme != context.Request.Scheme)))
            {
                context.Response.StatusCode = 403;
                await context.Response.WriteAsJsonAsync(new { detail = "Изменения разрешены только со страницы Dayloom." });
                return;
            }
        }
        string? token = context.Request.Cookies["dayloom.session"];
        BrowserSession? session = null;
        if (token is { Length: 64 })
        {
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
            session = await db.Sessions.AsNoTracking().SingleOrDefaultAsync(s => s.TokenHash == hash && s.ExpiresAt > DateTimeOffset.UtcNow, context.RequestAborted);
        }
        if (session is null)
        {
            token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            session = new BrowserSession { UserId = DayloomDb.DemoUserId, TokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))), ExpiresAt = DateTimeOffset.UtcNow.AddDays(30) };
            db.Sessions.Add(session);
            await db.SaveChangesAsync(context.RequestAborted);
            context.Response.Cookies.Append("dayloom.session", token, new CookieOptions { HttpOnly = true, Secure = context.Request.IsHttps, SameSite = SameSiteMode.Lax, Expires = session.ExpiresAt, IsEssential = true, Path = "/" });
        }
        context.Items["UserId"] = session.UserId;
        await next(context);
    }
}

public static class CurrentUser
{
    public static Guid UserId(this HttpContext context) => (Guid)context.Items["UserId"]!;
    public static DateOnly Today(User user) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(user.TimeZone)).DateTime);
}
