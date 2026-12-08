using Dayloom.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Dayloom.Api.Features;

public record HabitInput(string Name, DateOnly StartDate);
public record CompletionInput(bool Completed);
public static class HabitEndpoints
{
    public static bool ValidDay(DateOnly day) => day.Year is >= 1900 and <= 2200;
    public static void MapHabits(this WebApplication app)
    {
        app.MapGet("/api/habits", async (DateOnly date, DayloomDb db, HttpContext ctx) =>
        {
            if (!ValidDay(date)) return Results.BadRequest(new { detail = "Выберите дату с 1900 по 2200 год." });
            var habits = await db.Habits.AsNoTracking().Where(h => h.UserId == ctx.UserId() && h.StartDate <= date && (h.ArchivedOn == null || h.ArchivedOn > date)).OrderBy(h => h.Id).ToArrayAsync();
            var ids = habits.Select(h => h.Id).ToArray();
            var start = date.AddDays(-13);
            var history = await db.Completions.AsNoTracking().Where(c => ids.Contains(c.HabitId) && c.Date >= start && c.Date <= date).ToArrayAsync();
            return Results.Ok(habits.Select(h => new { h.Id, h.Name, h.StartDate, Completed = history.Any(c => c.HabitId == h.Id && c.Date == date), History = history.Where(c => c.HabitId == h.Id).Select(c => c.Date).Order().ToArray() }));
        });
        app.MapPost("/api/habits", async (HabitInput input, DayloomDb db, HttpContext ctx) =>
        {
            if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 100 || !ValidDay(input.StartDate)) return Results.BadRequest(new { detail = "Название: от 1 до 100 символов. Дата: с 1900 по 2200 год." });
            if (await db.Habits.CountAsync(h => h.UserId == ctx.UserId() && h.ArchivedOn == null) >= 30) return Results.BadRequest(new { detail = "Максимум 30 активных привычек. Сначала уберите ненужные." });
            var habit = new Habit { UserId = ctx.UserId(), Name = input.Name.Trim(), StartDate = input.StartDate };
            db.Habits.Add(habit); await db.SaveChangesAsync();
            return Results.Created($"/api/habits/{habit.Id}", new { habit.Id, habit.Name });
        });
        app.MapPut("/api/habits/{id:guid}/completion/{date}", async (Guid id, DateOnly date, CompletionInput input, DayloomDb db, HttpContext ctx) =>
        {
            var habit = await db.Habits.AsNoTracking().SingleOrDefaultAsync(h => h.Id == id && h.UserId == ctx.UserId());
            if (habit is null) return Results.NotFound();
            if (!ValidDay(date) || date < habit.StartDate || (habit.ArchivedOn is { } end && date >= end)) return Results.BadRequest(new { detail = "На выбранный день привычка ещё не создана или уже в архиве." });
            if (input.Completed)
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"Completions\" (\"Id\", \"HabitId\", \"Date\") VALUES ({Guid.CreateVersion7()}, {id}, {date}) ON CONFLICT (\"HabitId\", \"Date\") DO NOTHING");
            else await db.Completions.Where(c => c.HabitId == id && c.Date == date).ExecuteDeleteAsync();
            return Results.NoContent();
        });
        app.MapDelete("/api/habits/{id:guid}", async (Guid id, DateOnly date, DayloomDb db, HttpContext ctx) =>
        {
            var habit = await db.Habits.SingleOrDefaultAsync(h => h.Id == id && h.UserId == ctx.UserId());
            if (habit is null) return Results.NotFound();
            if (!ValidDay(date) || date < habit.StartDate) return Results.BadRequest(new { detail = "Дата архива не может быть раньше создания." });
            habit.ArchivedOn = date.AddDays(1); await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }
}
