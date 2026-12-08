using Dayloom.Api.Data;
using Dayloom.Api.News;
using Dayloom.Core;
using Microsoft.EntityFrameworkCore;

namespace Dayloom.Api.Features;

public record FeedbackInput(int Vote);
public static class NewsEndpoints
{
    public static void MapNews(this WebApplication app)
    {
        app.MapGet("/api/news", async (DayloomDb db, HttpContext ctx, NewsRefresh refresh) =>
        {
            var now = DateTimeOffset.UtcNow;
            var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == ctx.UserId());
            var signals = await db.Feedback.AsNoTracking().Where(f => f.UserId == ctx.UserId()).Join(db.Articles, f => f.ArticleId, a => a.Id, (f, a) => new { f.ArticleId, f.Vote, a.Topics }).ToArrayAsync();
            var weights = Recommendations.Learn(signals.Select(s => new NewsSignal(s.Topics, s.Vote)));
            var candidates = await db.Articles.AsNoTracking().OrderByDescending(a => a.PublishedAt).Take(500).ToArrayAsync();
            var ranked = candidates.Select(a =>
            {
                var vote = signals.FirstOrDefault(s => s.ArticleId == a.Id)?.Vote ?? 0;
                var score = Recommendations.Score(a.Topics, user.Interests, weights, a.PublishedAt, now, vote);
                return new { a.Id, a.Title, a.Summary, a.Url, a.SourceId, a.PublishedAt, a.FetchedAt, a.DateEstimated, a.Topics, Vote = vote, Score = score };
            }).OrderByDescending(x => x.Score.Total).ThenByDescending(x => x.PublishedAt).ThenBy(x => x.Id).Take(40).ToArray();
            var states = await db.FeedStates.AsNoTracking().ToArrayAsync();
            return new { Items = ranked, Sources = RssAdapter.Feeds.Select(f => new { f.Id, f.Name, f.Url, states.Single(s => s.SourceId == f.Id).LastSuccessAt, states.Single(s => s.SourceId == f.Id).LastAttemptAt, states.Single(s => s.SourceId == f.Id).Error }), Weights = weights, ReactionCount = signals.Length, user.Interests, user.AdaptationResetAt, UpdatedAt = now, Refreshing = refresh.IsRunning, CandidateCount = candidates.Length };
        });
        app.MapPost("/api/news/refresh", async (NewsRefresh refresh, CancellationToken ct) => Results.Ok(new { Refreshed = await refresh.Refresh(ct) }));
        app.MapPut("/api/news/{id:guid}/feedback", async (Guid id, FeedbackInput input, DayloomDb db, HttpContext ctx) =>
        {
            if (input.Vote is not (-1 or 0 or 1)) return Results.BadRequest(new { detail = "Допустимая реакция: −1, 0 или 1." });
            if (!await db.Articles.AnyAsync(a => a.Id == id)) return Results.NotFound();
            if (input.Vote == 0) await db.Feedback.Where(f => f.UserId == ctx.UserId() && f.ArticleId == id).ExecuteDeleteAsync();
            else await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"Feedback\" (\"Id\", \"UserId\", \"ArticleId\", \"Vote\", \"UpdatedAt\") VALUES ({Guid.CreateVersion7()}, {ctx.UserId()}, {id}, {input.Vote}, {DateTimeOffset.UtcNow}) ON CONFLICT (\"UserId\", \"ArticleId\") DO UPDATE SET \"Vote\" = EXCLUDED.\"Vote\", \"UpdatedAt\" = EXCLUDED.\"UpdatedAt\"");
            return Results.NoContent();
        });
        app.MapPost("/api/adaptation/reset", async (DayloomDb db, HttpContext ctx) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            await db.Feedback.Where(f => f.UserId == ctx.UserId()).ExecuteDeleteAsync();
            await db.Users.Where(u => u.Id == ctx.UserId()).ExecuteUpdateAsync(set => set.SetProperty(u => u.AdaptationResetAt, DateTimeOffset.UtcNow));
            await transaction.CommitAsync(); return Results.NoContent();
        });
    }
}
