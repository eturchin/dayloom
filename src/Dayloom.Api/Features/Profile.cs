using Dayloom.Api.Data;
using Dayloom.Core;
using Microsoft.EntityFrameworkCore;

namespace Dayloom.Api.Features;

public record ProfileInput(string Name, DateOnly? BirthDate, string[]? Interests, string TimeZone);
public static class ProfileEndpoints
{
    public static object View(User user)
    {
        var today = CurrentUser.Today(user);
        return new
        {
            user.Name,
            user.BirthDate,
            user.Interests,
            user.TimeZone,
            Today = today,
            Age = user.BirthDate is { } date ? (int?)ProfileRules.Age(date, today) : null,
            Zodiac = user.BirthDate is { } birthday ? ProfileRules.Zodiac(birthday) : null
        };
    }
    public static void MapProfile(this WebApplication app)
    {
        app.MapGet("/api/profile", async (DayloomDb db, HttpContext ctx) => View(await db.Users.SingleAsync(u => u.Id == ctx.UserId())));
        app.MapGet("/api/topics", () => Recommendations.Topics.Select(t => new { t.Id, t.Label }));
        app.MapPut("/api/profile", async (ProfileInput input, DayloomDb db, HttpContext ctx) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 60) errors["name"] = ["Введите имя от 1 до 60 символов."];
            if (input.Interests is null || input.Interests.Length > Recommendations.Topics.Length || input.Interests.Any(i => !Recommendations.Topics.Any(t => t.Id == i))) errors["interests"] = ["Выберите интересы из списка."];
            TimeZoneInfo? zone = null;
            try { zone = TimeZoneInfo.FindSystemTimeZoneById(input.TimeZone ?? ""); } catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { errors["timeZone"] = ["Неизвестный часовой пояс."]; }
            var today = zone is null ? DateOnly.FromDateTime(DateTime.UtcNow) : DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
            if (input.BirthDate is { } date && !ProfileRules.ValidBirthday(date, today)) errors["birthDate"] = ["Дата рождения не может быть в будущем; допустим возраст до 120 лет."];
            if (errors.Count > 0) return Results.ValidationProblem(errors);
            var user = await db.Users.SingleAsync(u => u.Id == ctx.UserId());
            user.Name = input.Name.Trim(); user.BirthDate = input.BirthDate; user.TimeZone = input.TimeZone!;
            user.Interests = input.Interests!.Distinct().Order().ToArray();
            await db.SaveChangesAsync();
            return Results.Ok(View(user));
        });
    }
}
