using System.Text;
using System.Xml;
using Dayloom.Api.News;
using Dayloom.Core;

namespace Dayloom.Tests;

public class RulesTests
{
    [Fact]
    public void ClassifierDoesNotFindAcronymsInsideWords()
    {
        var topics = Recommendations.Classify("Новые технологии получения разрешений", "", "habr");
        Assert.DoesNotContain("ai", topics); Assert.DoesNotContain("science", topics);
        Assert.Contains("ai", Recommendations.Classify("Новости ИИ и ChatGPT", "", "habr"));
        Assert.DoesNotContain("culture", Recommendations.Classify("Искусственный интеллект", "", "habr"));
    }
    [Theory]
    [InlineData("2000-12-09", "2026-12-08", 25)]
    [InlineData("2000-12-08", "2026-12-08", 26)]
    [InlineData("2000-02-29", "2025-02-27", 24)]
    [InlineData("2000-02-29", "2025-02-28", 25)]
    public void AgeRespectsBirthdayAndLeapDay(string birth, string today, int age) => Assert.Equal(age, ProfileRules.Age(DateOnly.Parse(birth), DateOnly.Parse(today)));

    [Theory]
    [InlineData("2026-12-09", false)]
    [InlineData("1906-12-07", false)]
    [InlineData("1906-12-08", true)]
    [InlineData("2026-12-08", true)]
    public void BirthdayBounds(string birth, bool valid) => Assert.Equal(valid, ProfileRules.ValidBirthday(DateOnly.Parse(birth), new(2026, 12, 8)));

    [Theory]
    [InlineData("2000-01-19", "Козерог")]
    [InlineData("2000-01-20", "Водолей")]
    [InlineData("2000-02-19", "Рыбы")]
    [InlineData("2000-03-21", "Овен")]
    [InlineData("2000-04-20", "Телец")]
    [InlineData("2000-05-21", "Близнецы")]
    [InlineData("2000-06-21", "Рак")]
    [InlineData("2000-07-23", "Лев")]
    [InlineData("2000-08-23", "Дева")]
    [InlineData("2000-09-23", "Весы")]
    [InlineData("2000-10-23", "Скорпион")]
    [InlineData("2000-11-22", "Стрелец")]
    [InlineData("2000-12-22", "Козерог")]
    public void ZodiacBoundaries(string birth, string expected) => Assert.Equal(expected, ProfileRules.Zodiac(DateOnly.Parse(birth)));

    [Fact]
    public void LearningIsBoundedAndSignalsCanCancel()
    {
        Assert.All(Recommendations.Learn([]).Values, v => Assert.Equal(0, v));
        Assert.Equal(20, Recommendations.Learn(Enumerable.Repeat(new NewsSignal(["ai"], 1), 100))["ai"]);
        Assert.Equal(-20, Recommendations.Learn(Enumerable.Repeat(new NewsSignal(["ai"], -1), 100))["ai"]);
        Assert.Equal(0, Recommendations.Learn([new(["ai"], 1), new(["ai"], -1)])["ai"]);
    }
    [Fact]
    public void ScoreExposesEveryContributionAndInterestChangeReorders()
    {
        var now = DateTimeOffset.UtcNow;
        var weights = Recommendations.Learn([new(["science"], 1)]);
        var a = Recommendations.Score(["science"], ["science"], weights, now.AddHours(-36), now, 1);
        Assert.Equal(30, a.Interests); Assert.Equal(4, a.Learning); Assert.Equal(10, a.Freshness); Assert.Equal(40, a.Reaction); Assert.Equal(84, a.Total);
        var b = Recommendations.Score(["technology"], ["science"], weights, now, now, 0);
        Assert.True(a.Total > b.Total);
        var changed = Recommendations.Score(["technology"], ["technology"], weights, now, now, 0);
        var original = Recommendations.Score(["science"], ["technology"], weights, now.AddHours(-36), now, 0);
        Assert.True(changed.Total > original.Total);
    }
    [Theory]
    [InlineData(-5, 20)]
    [InlineData(0, 20)]
    [InlineData(72, 0)]
    [InlineData(1000, 0)]
    public void FreshnessIsBounded(int hours, double expected)
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(expected, Recommendations.Score([], [], new Dictionary<string, int>(), now.AddHours(-hours), now, 0).Freshness);
    }
    [Fact]
    public void EntertainmentIsStableAndAllCardsHaveContent()
    {
        var date = new DateOnly(2026, 12, 8);
        Assert.Equal(RitualRules.Affirmation(date), RitualRules.Affirmation(date));
        Assert.Equal(RitualRules.Horoscope(date, "Рак"), RitualRules.Horoscope(date, "Рак"));
        Assert.Equal(22, RitualRules.Cards.Select(c => c.Name).Distinct().Count());
        Assert.All(RitualRules.Cards, c => Assert.False(string.IsNullOrWhiteSpace(c.Meaning)));
    }
    [Fact]
    public void RssParsesActualStructureStripsMarkupAndDeduplicatesTrackingLinks()
    {
        const string item = "<item><title>Тестовая новость о науке</title><link>https://example.test/article?utm_source=feed</link><description><![CDATA[<b>Только текст</b> &amp; смысл]]></description><pubDate>Tue, 08 Dec 2026 10:00:00 GMT</pubDate></item>";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes($"<rss><channel>{item}{item}<item><title>Плохая ссылка</title><link>javascript:alert(1)</link></item></channel></rss>"));
        var parsed = Assert.Single(RssAdapter.Parse(stream, "elementy", DateTimeOffset.UtcNow));
        Assert.Equal("https://example.test/article", parsed.Url); Assert.Equal("Только текст & смысл", parsed.Summary); Assert.False(parsed.DateEstimated); Assert.Contains("science", parsed.Topics);
    }
    [Fact]
    public void AtomAndUnknownDatesAreExplicit()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<feed xmlns='http://www.w3.org/2005/Atom'><entry><title>Тест</title><link href='https://example.test/item'/></entry></feed>"));
        Assert.True(Assert.Single(RssAdapter.Parse(stream, "habr", DateTimeOffset.UtcNow)).DateEstimated);
    }
    [Theory]
    [InlineData("<!DOCTYPE rss [<!ENTITY x SYSTEM 'file:///etc/passwd'>]><rss>&x;</rss>")]
    [InlineData("<rss><channel/></rss>")]
    public void UnsafeOrEmptyRssIsAnError(string xml)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        Assert.Throws<XmlException>(() => RssAdapter.Parse(stream, "habr", DateTimeOffset.UtcNow));
    }
}
