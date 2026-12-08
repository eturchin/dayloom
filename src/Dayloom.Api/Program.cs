using Dayloom.Api.Data;
using Dayloom.Api.Features;
using Dayloom.Api.News;
using Microsoft.EntityFrameworkCore;

if (args.Contains("--health-check"))
{
    try { using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) }; Environment.ExitCode = (await http.GetAsync("http://localhost:8080/health")).IsSuccessStatusCode ? 0 : 1; }
    catch { Environment.ExitCode = 1; }
    return;
}
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<DayloomDb>(o => o.UseNpgsql(builder.Configuration.GetConnectionString("Dayloom") ?? "Host=localhost;Database=dayloom;Username=dayloom;Password=local-demo-only"));
builder.Services.AddProblemDetails();
builder.Services.AddHttpClient("rss", c => { c.Timeout = TimeSpan.FromSeconds(20); c.DefaultRequestHeaders.UserAgent.ParseAdd("Dayloom/1.0 (+https://github.com/eturchin/dayloom)"); });
builder.Services.AddSingleton<NewsRefresh>();
if (!builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<NewsWorker>();
var app = builder.Build();
app.UseExceptionHandler();
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers["Content-Security-Policy"] = "default-src 'self'; style-src 'self' 'unsafe-inline'; font-src 'self'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.Headers.CacheControl = "no-store";
    await next(ctx);
});
app.UseDefaultFiles(); app.UseStaticFiles();
app.UseMiddleware<SessionMiddleware>();
app.MapGet("/health", async (DayloomDb db) => await db.Database.CanConnectAsync() ? Results.Ok(new { status = "ready" }) : Results.StatusCode(503));
app.MapProfile(); app.MapHabits(); app.MapRituals(); app.MapNews();
app.Map("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<DayloomDb>();
    await db.Database.MigrateAsync();
    if (!await db.Users.AnyAsync(u => u.Id == DayloomDb.DemoUserId))
    {
        db.Users.Add(new User { Id = DayloomDb.DemoUserId }); await db.SaveChangesAsync();
    }
    foreach (var feed in RssAdapter.Feeds)
        if (!await db.FeedStates.AnyAsync(s => s.SourceId == feed.Id)) db.FeedStates.Add(new FeedState { SourceId = feed.Id });
    await db.SaveChangesAsync();
}
await app.RunAsync();
public partial class Program;
