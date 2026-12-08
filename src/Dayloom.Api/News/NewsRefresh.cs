using System.Xml;
using Dayloom.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Dayloom.Api.News;

public sealed class NewsRefresh(IServiceScopeFactory scopeFactory, IHttpClientFactory clients, ILogger<NewsRefresh> logger)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    public bool IsRunning { get; private set; }
    public async Task<bool> Refresh(CancellationToken ct)
    {
        if (!await gate.WaitAsync(0, ct)) return false;
        IsRunning = true;
        try { await Task.WhenAll(RssAdapter.Feeds.Select(feed => RefreshFeed(feed, ct))); return true; }
        finally { IsRunning = false; gate.Release(); }
    }
    private async Task RefreshFeed(FeedDefinition feed, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DayloomDb>();
        var state = await db.FeedStates.SingleAsync(f => f.SourceId == feed.Id, ct);
        if (state.LastAttemptAt > DateTimeOffset.UtcNow.AddMinutes(-1)) return;
        state.LastAttemptAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            using var response = await clients.CreateClient("rss").GetAsync(feed.Url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > 3_000_000) throw new XmlException("Лента слишком большая.");
            await using var remote = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var buffer = new MemoryStream();
            var chunk = new byte[16384]; int count;
            while ((count = await remote.ReadAsync(chunk, timeout.Token)) > 0)
            {
                if (buffer.Length + count > 3_000_000) throw new XmlException("Лента слишком большая.");
                await buffer.WriteAsync(chunk.AsMemory(0, count), timeout.Token);
            }
            buffer.Position = 0;
            var now = DateTimeOffset.UtcNow;
            var items = RssAdapter.Parse(buffer, feed.Id, now);
            foreach (var item in items)
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"Articles\" (\"Id\", \"SourceId\", \"Url\", \"Title\", \"Summary\", \"PublishedAt\", \"FetchedAt\", \"DateEstimated\", \"Topics\") VALUES ({Guid.CreateVersion7()}, {feed.Id}, {item.Url}, {item.Title}, {item.Summary}, {item.PublishedAt}, {now}, {item.DateEstimated}, {item.Topics}) ON CONFLICT (\"Url\") DO UPDATE SET \"Title\" = EXCLUDED.\"Title\", \"Summary\" = EXCLUDED.\"Summary\", \"Topics\" = EXCLUDED.\"Topics\", \"FetchedAt\" = EXCLUDED.\"FetchedAt\"", ct);
            state.LastSuccessAt = now; state.Error = null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or XmlException or IOException)
        {
            logger.LogWarning("RSS {Source} unavailable: {Kind}", feed.Id, ex.GetType().Name);
            state.Error = ex is XmlException ? "Источник вернул некорректную RSS-ленту." : "Не удалось получить ленту. Показываем последний сохранённый результат, если он есть.";
        }
        await db.SaveChangesAsync(ct);
    }
}

public sealed class NewsWorker(NewsRefresh refresh, IServiceScopeFactory scopes, ILogger<NewsWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<DayloomDb>();
                await db.Sessions.Where(s => s.ExpiresAt < DateTimeOffset.UtcNow).ExecuteDeleteAsync(stoppingToken);
                await refresh.Refresh(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception e) { logger.LogError(e, "Background news refresh failed; retry on next interval"); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
