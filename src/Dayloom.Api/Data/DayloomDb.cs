using Microsoft.EntityFrameworkCore;

namespace Dayloom.Api.Data;

public class DayloomDb(DbContextOptions<DayloomDb> options) : DbContext(options)
{
    public static readonly Guid DemoUserId = Guid.Parse("00000000-0000-7000-8000-000000000001");
    public DbSet<User> Users => Set<User>();
    public DbSet<BrowserSession> Sessions => Set<BrowserSession>();
    public DbSet<Habit> Habits => Set<Habit>();
    public DbSet<Completion> Completions => Set<Completion>();
    public DbSet<TarotDraw> TarotDraws => Set<TarotDraw>();
    public DbSet<DiceRoll> DiceRolls => Set<DiceRoll>();
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<FeedState> FeedStates => Set<FeedState>();
    public DbSet<Feedback> Feedback => Set<Feedback>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().Property(x => x.Name).HasMaxLength(60);
        b.Entity<User>().Property(x => x.TimeZone).HasMaxLength(80);
        b.Entity<BrowserSession>().HasIndex(x => x.TokenHash).IsUnique();
        b.Entity<BrowserSession>().HasIndex(x => x.ExpiresAt);
        b.Entity<BrowserSession>().Property(x => x.TokenHash).HasMaxLength(64);
        b.Entity<BrowserSession>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.Entity<Habit>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.Entity<Habit>().Property(x => x.Name).HasMaxLength(100);
        b.Entity<Completion>().HasOne<Habit>().WithMany().HasForeignKey(x => x.HabitId);
        b.Entity<Completion>().HasIndex(x => new { x.HabitId, x.Date }).IsUnique();
        b.Entity<TarotDraw>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.Entity<TarotDraw>().HasIndex(x => new { x.UserId, x.Date }).IsUnique();
        b.Entity<TarotDraw>().ToTable(t => t.HasCheckConstraint("CK_Tarot_Card", "\"Card\" BETWEEN 0 AND 21"));
        b.Entity<DiceRoll>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.Entity<DiceRoll>().HasIndex(x => new { x.UserId, x.Date });
        b.Entity<DiceRoll>().ToTable(t => t.HasCheckConstraint("CK_Dice_Value", "\"Value\" BETWEEN 1 AND 6"));
        b.Entity<Article>().HasIndex(x => x.Url).IsUnique();
        b.Entity<Article>().Property(x => x.Url).HasMaxLength(2048);
        b.Entity<Article>().Property(x => x.Title).HasMaxLength(500);
        b.Entity<Article>().Property(x => x.Summary).HasMaxLength(500);
        b.Entity<Article>().Property(x => x.SourceId).HasMaxLength(30);
        b.Entity<Article>().HasIndex(x => x.PublishedAt);
        b.Entity<FeedState>().HasIndex(x => x.SourceId).IsUnique();
        b.Entity<FeedState>().Property(x => x.SourceId).HasMaxLength(30);
        b.Entity<FeedState>().Property(x => x.Error).HasMaxLength(300);
        b.Entity<Feedback>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.Entity<Feedback>().HasOne<Article>().WithMany().HasForeignKey(x => x.ArticleId);
        b.Entity<Feedback>().HasIndex(x => new { x.UserId, x.ArticleId }).IsUnique();
        b.Entity<Feedback>().ToTable(t => t.HasCheckConstraint("CK_Feedback_Vote", "\"Vote\" IN (-1, 1)"));
    }
}
