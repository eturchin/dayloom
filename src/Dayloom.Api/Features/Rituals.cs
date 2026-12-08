using System.Security.Cryptography;
using Dayloom.Api.Data;
using Dayloom.Core;
using Microsoft.EntityFrameworkCore;

namespace Dayloom.Api.Features;

public static class RitualEndpoints
{
    public static void MapRituals(this WebApplication app)
    {
        app.MapGet("/api/days/{date}", async (DateOnly date, DayloomDb db, HttpContext ctx) =>
        {
            if (!HabitEndpoints.ValidDay(date)) return Results.BadRequest(new { detail = "Недопустимая дата." });
            var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == ctx.UserId());
            var tarot = await db.TarotDraws.AsNoTracking().SingleOrDefaultAsync(t => t.UserId == ctx.UserId() && t.Date == date);
            var rolls = await db.DiceRolls.AsNoTracking().Where(r => r.UserId == ctx.UserId() && r.Date == date).OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Select(r => new { r.Id, r.Value, r.CreatedAt }).ToArrayAsync();
            return Results.Ok(new { Date = date, Affirmation = RitualRules.Affirmation(date), Tarot = tarot is null ? null : RitualRules.Cards[tarot.Card], Rolls = rolls, HasBirthday = user.BirthDate != null });
        });
        app.MapGet("/api/days/{date}/horoscope", async (DateOnly date, DayloomDb db, HttpContext ctx) =>
        {
            if (!HabitEndpoints.ValidDay(date)) return Results.BadRequest(new { detail = "Недопустимая дата." });
            var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == ctx.UserId());
            return user.BirthDate is { } birth ? Results.Ok(new { text = RitualRules.Horoscope(date, ProfileRules.Zodiac(birth)) }) : Results.BadRequest(new { detail = "Сначала укажите дату рождения в профиле." });
        });
        app.MapPost("/api/days/{date}/tarot", async (DateOnly date, DayloomDb db, HttpContext ctx) =>
        {
            if (!HabitEndpoints.ValidDay(date)) return Results.BadRequest(new { detail = "Недопустимая дата." });
            var card = RandomNumberGenerator.GetInt32(RitualRules.Cards.Length);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"TarotDraws\" (\"Id\", \"UserId\", \"Date\", \"Card\", \"CreatedAt\") VALUES ({Guid.CreateVersion7()}, {ctx.UserId()}, {date}, {card}, {DateTimeOffset.UtcNow}) ON CONFLICT (\"UserId\", \"Date\") DO NOTHING");
            var draw = await db.TarotDraws.AsNoTracking().SingleAsync(t => t.UserId == ctx.UserId() && t.Date == date);
            return Results.Ok(RitualRules.Cards[draw.Card]);
        });
        app.MapPost("/api/days/{date}/dice", async (DateOnly date, DayloomDb db, HttpContext ctx) =>
        {
            if (!HabitEndpoints.ValidDay(date)) return Results.BadRequest(new { detail = "Недопустимая дата." });
            var roll = new DiceRoll { UserId = ctx.UserId(), Date = date, Value = RandomNumberGenerator.GetInt32(1, 7), CreatedAt = DateTimeOffset.UtcNow };
            db.DiceRolls.Add(roll); await db.SaveChangesAsync(); return Results.Ok(new { roll.Id, roll.Value, roll.CreatedAt });
        });
    }
}
