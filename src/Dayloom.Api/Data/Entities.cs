namespace Dayloom.Api.Data;

public abstract class Entity { public Guid Id { get; set; } = Guid.CreateVersion7(); }
public class User : Entity
{
    public string Name { get; set; } = "Гость";
    public DateOnly? BirthDate { get; set; }
    public string TimeZone { get; set; } = "Europe/Minsk";
    public string[] Interests { get; set; } = ["technology", "science"];
    public DateTimeOffset? AdaptationResetAt { get; set; }
}
public class BrowserSession : Entity
{
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
}
public class Habit : Entity
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly? ArchivedOn { get; set; }
}
public class Completion : Entity
{
    public Guid HabitId { get; set; }
    public DateOnly Date { get; set; }
}
public class TarotDraw : Entity
{
    public Guid UserId { get; set; }
    public DateOnly Date { get; set; }
    public int Card { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
public class DiceRoll : Entity
{
    public Guid UserId { get; set; }
    public DateOnly Date { get; set; }
    public int Value { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
public class Article : Entity
{
    public string SourceId { get; set; } = "";
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    public string Summary { get; set; } = "";
    public DateTimeOffset PublishedAt { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
    public bool DateEstimated { get; set; }
    public string[] Topics { get; set; } = [];
}
public class FeedState : Entity
{
    public string SourceId { get; set; } = "";
    public DateTimeOffset? LastAttemptAt { get; set; }
    public DateTimeOffset? LastSuccessAt { get; set; }
    public string? Error { get; set; }
}
public class Feedback : Entity
{
    public Guid UserId { get; set; }
    public Guid ArticleId { get; set; }
    public int Vote { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
