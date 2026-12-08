using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dayloom.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

[assembly: CollectionBehavior(DisableTestParallelization = true)]
namespace Dayloom.Tests;

public sealed class DatabaseFactAttribute : FactAttribute
{
    public DatabaseFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DAYLOOM_TEST_CONNECTION"))) Skip = "Set DAYLOOM_TEST_CONNECTION to a disposable database ending in _tests to run PostgreSQL integration tests.";
    }
}
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connection = Environment.GetEnvironmentVariable("DAYLOOM_TEST_CONNECTION")!;
        if (!new NpgsqlConnectionStringBuilder(connection).Database!.EndsWith("_tests", StringComparison.Ordinal)) throw new InvalidOperationException("Only a disposable *_tests database is allowed.");
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Dayloom", connection);
        builder.ConfigureServices(s => s.AddHttpClient("rss").ConfigurePrimaryHttpMessageHandler(() => new OfflineRss()));
    }
    private sealed class OfflineRss : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
    }
}
public class ApiTests
{
    private static async Task<JsonElement> Get(HttpClient http, string path) => await http.GetFromJsonAsync<JsonElement>(path);
    private static async Task Good(HttpResponseMessage response) { var body = await response.Content.ReadAsStringAsync(); Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {body}"); }

    [DatabaseFact]
    public async Task ProfileHabitsAndCalendarPersistAcrossSessions()
    {
        await using var app = new ApiFactory(); using var http = app.CreateClient();
        var profile = await Get(http, "/api/profile");
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync("/api/profile", new { name = "Проверка", birthDate = "2999-01-01", timeZone = "Europe/Minsk", interests = new[] { "science" } })).StatusCode);
        await Good(await http.PutAsJsonAsync("/api/profile", new { name = "Проверка", birthDate = "2000-03-21", timeZone = "Europe/Minsk", interests = new[] { "science" } }));
        Assert.Equal("Овен", (await Get(http, "/api/profile")).GetProperty("zodiac").GetString());
        var created = await http.PostAsJsonAsync("/api/habits", new { name = "Проверка " + Guid.NewGuid(), startDate = "2026-12-08" }); await Good(created);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ => await Good(await http.PutAsJsonAsync($"/api/habits/{id}/completion/2026-12-08", new { completed = true }))));
        using var fresh = app.CreateClient();
        var day = await Get(fresh, "/api/habits?date=2026-12-08");
        Assert.True(day.EnumerateArray().Single(h => h.GetProperty("id").GetString() == id).GetProperty("completed").GetBoolean());
        Assert.False((await Get(fresh, "/api/habits?date=2026-12-09")).EnumerateArray().Single(h => h.GetProperty("id").GetString() == id).GetProperty("completed").GetBoolean());
        Assert.DoesNotContain((await Get(fresh, "/api/habits?date=2026-12-07")).EnumerateArray(), h => h.GetProperty("id").GetString() == id);
        await Good(await fresh.PutAsJsonAsync($"/api/habits/{id}/completion/2026-12-08", new { completed = false }));
        Assert.False((await Get(http, "/api/habits?date=2026-12-08")).EnumerateArray().Single(h => h.GetProperty("id").GetString() == id).GetProperty("completed").GetBoolean());
        await Good(await http.DeleteAsync($"/api/habits/{id}?date=2026-12-08"));
        Assert.DoesNotContain((await Get(fresh, "/api/habits?date=2026-12-09")).EnumerateArray(), h => h.GetProperty("id").GetString() == id);
        Assert.Equal("Проверка", (await Get(fresh, "/api/profile")).GetProperty("name").GetString());
    }

    [DatabaseFact]
    public async Task ConcurrentTarotIsOnePerDayAndDiceRecordsEachAction()
    {
        await using var app = new ApiFactory(); using var http = app.CreateClient();
        await Get(http, "/api/profile");
        const string date = "2098-04-15";
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DayloomDb>();
            var selected = DateOnly.Parse(date);
            await db.TarotDraws.Where(t => t.Date == selected).ExecuteDeleteAsync();
            await db.DiceRolls.Where(t => t.Date == selected).ExecuteDeleteAsync();
        }
        var before = await Get(http, $"/api/days/{date}");
        Assert.Equal(JsonValueKind.Null, before.GetProperty("tarot").ValueKind); Assert.Empty(before.GetProperty("rolls").EnumerateArray());
        var cards = await Task.WhenAll(Enumerable.Range(0, 16).Select(async _ => { var response = await http.PostAsync($"/api/days/{date}/tarot", null); await Good(response); return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("name").GetString(); }));
        Assert.Single(cards.Distinct());
        await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ => await Good(await http.PostAsync($"/api/days/{date}/dice", null))));
        var after = await Get(http, $"/api/days/{date}");
        Assert.Equal(cards[0], after.GetProperty("tarot").GetProperty("name").GetString()); Assert.Equal(12, after.GetProperty("rolls").GetArrayLength());
        Assert.All(after.GetProperty("rolls").EnumerateArray(), r => Assert.InRange(r.GetProperty("value").GetInt32(), 1, 6));
        Assert.Equal(JsonValueKind.Null, (await Get(http, "/api/days/2099-01-01")).GetProperty("tarot").ValueKind);
    }

    [DatabaseFact]
    public async Task VotesReplaceRatherThanAccumulateAndResetPreservesInterests()
    {
        await using var app = new ApiFactory(); using var http = app.CreateClient(); await Get(http, "/api/profile");
        using var scope = app.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<DayloomDb>();
        await db.Feedback.ExecuteDeleteAsync(); await db.Articles.ExecuteDeleteAsync();
        var a = new Article { SourceId = "habr", Title = "Тест: наука", Url = "https://example.test/" + Guid.NewGuid(), Topics = ["science"], PublishedAt = DateTimeOffset.UtcNow, FetchedAt = DateTimeOffset.UtcNow };
        var b = new Article { SourceId = "habr", Title = "Тест: технологии", Url = "https://example.test/" + Guid.NewGuid(), Topics = ["technology"], PublishedAt = DateTimeOffset.UtcNow, FetchedAt = DateTimeOffset.UtcNow };
        db.Articles.AddRange(a, b); await db.SaveChangesAsync();
        await Good(await http.PutAsJsonAsync("/api/profile", new { name = "Проверка", birthDate = "2000-03-21", timeZone = "Europe/Minsk", interests = new[] { "science" } }));
        Assert.Equal(a.Id.ToString(), (await Get(http, "/api/news")).GetProperty("items")[0].GetProperty("id").GetString());
        for (var i = 0; i < 3; i++) await Good(await http.PutAsJsonAsync($"/api/news/{b.Id}/feedback", new { vote = 1 }));
        var learned = await Get(http, "/api/news"); Assert.Equal(4, learned.GetProperty("weights").GetProperty("technology").GetInt32()); Assert.Equal(1, learned.GetProperty("reactionCount").GetInt32());
        Assert.Equal(b.Id.ToString(), learned.GetProperty("items")[0].GetProperty("id").GetString());
        await Good(await http.PutAsJsonAsync($"/api/news/{b.Id}/feedback", new { vote = -1 }));
        Assert.Equal(-4, (await Get(http, "/api/news")).GetProperty("weights").GetProperty("technology").GetInt32());
        await Good(await http.PutAsJsonAsync("/api/profile", new { name = "Проверка", birthDate = "2000-03-21", timeZone = "Europe/Minsk", interests = new[] { "technology" } }));
        await Good(await http.PostAsync("/api/adaptation/reset", null));
        var reset = await Get(http, "/api/news"); Assert.Equal(0, reset.GetProperty("reactionCount").GetInt32()); Assert.Equal("technology", Assert.Single(reset.GetProperty("interests").EnumerateArray()).GetString()); Assert.Equal(b.Id.ToString(), reset.GetProperty("items")[0].GetProperty("id").GetString());
        Assert.All(reset.GetProperty("weights").EnumerateObject(), w => Assert.Equal(0, w.Value.GetInt32()));
    }

    [DatabaseFact]
    public async Task OfflineSourcesExposeFailureAndKeepCacheAndCrossOriginWritesFail()
    {
        await using var app = new ApiFactory(); using var http = app.CreateClient(); await Get(http, "/api/profile");
        using var scope = app.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<DayloomDb>();
        await db.FeedStates.ExecuteUpdateAsync(s => s.SetProperty(f => f.LastAttemptAt, (DateTimeOffset?)null));
        var a = new Article { SourceId = "habr", Title = "Тестовый сохранённый материал", Url = "https://example.test/" + Guid.NewGuid(), Topics = ["technology"], PublishedAt = DateTimeOffset.UtcNow, FetchedAt = DateTimeOffset.UtcNow }; db.Articles.Add(a); await db.SaveChangesAsync();
        await Good(await http.PostAsync("/api/news/refresh", null));
        var news = await Get(http, "/api/news"); Assert.All(news.GetProperty("sources").EnumerateArray(), s => Assert.Equal(JsonValueKind.String, s.GetProperty("error").ValueKind));
        Assert.Contains(news.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetString() == a.Id.ToString());
        using var attack = new HttpRequestMessage(HttpMethod.Post, "/api/adaptation/reset"); attack.Headers.Add("Origin", "https://other.example"); Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(attack)).StatusCode);
    }
}
