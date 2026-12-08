using System.Text.RegularExpressions;

namespace Dayloom.Core;

public record Topic(string Id, string Label, string[] Keywords);
public record NewsSignal(string[] Topics, int Vote);
public record ScoreBreakdown(double Total, double Interests, double Learning, double Freshness, double Reaction, string[] MatchedInterests);

public static class Recommendations
{
    public static readonly Topic[] Topics =
    [
        new("technology", "Технологии", ["технолог", "программ", "разработ", "компьют", "гаджет", "смартфон", "apple", "microsoft", "linux", "python", "код", "it-", "робот"]),
        new("ai", "Искусственный интеллект", ["нейросет", "искусственный интеллект", "openai", "chatgpt", "llm", "ai-агент", "языковая модел", "ии", "anthropic", "claude"]),
        new("science", "Наука", ["учён", "учен", "исследован", "наук", "биолог", "физик", "эволюц", "космос", "планет", "геном", "оксилипин"]),
        new("culture", "Культура", ["кино", "фильм", "книг", "музык", "театр", "искусство", "искусства", "выставк", "сериал"]),
        new("health", "Здоровье", ["здоров", "врач", "медиц", "спорт", "трениров", "сон", "питан", "болезн"]),
        new("business", "Бизнес", ["бизнес", "эконом", "рынок", "компан", "инвест", "финанс", "стартап", "предприним"]),
        new("world", "Мир", ["стран", "мир", "город", "общество", "полит", "президент", "росси", "сша"])
    ];

    public static string[] Classify(string title, string summary, string source)
    {
        var text = (title + " " + summary).ToLowerInvariant();
        // Prefix matching starts at a Unicode word boundary: "учен" must not match "получения".
        // Short acronyms/words require an end boundary too: "ии" must not match "технологии".
        var found = Topics.Where(t => Patterns[t.Id].Any(p => p.IsMatch(text))).Select(t => t.Id).ToHashSet();
        if (source == "habr") found.Add("technology");
        if (source == "elementy") found.Add("science");
        if (found.Count == 0) found.Add("world");
        return found.Order().ToArray();
    }

    private static readonly Dictionary<string, Regex[]> Patterns = Topics.ToDictionary(t => t.Id,
        t => t.Keywords.Select(k => new Regex(@"(?<![\p{L}\p{N}])" + Regex.Escape(k) +
            (k.Length <= 3 ? @"(?![\p{L}\p{N}])" : ""), RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(100))).ToArray());

    public static Dictionary<string, int> Learn(IEnumerable<NewsSignal> signals)
    {
        var list = signals.ToArray();
        return Topics.ToDictionary(t => t.Id, t => Math.Clamp(4 * list.Where(s => s.Topics.Contains(t.Id)).Sum(s => s.Vote), -20, 20));
    }

    public static ScoreBreakdown Score(string[] topics, string[] interests, IReadOnlyDictionary<string, int> weights,
        DateTimeOffset publishedAt, DateTimeOffset now, int vote)
    {
        var matched = topics.Intersect(interests).Order().ToArray();
        double explicitScore = matched.Length * 30;
        double learned = topics.Sum(t => weights.GetValueOrDefault(t));
        double freshness = Math.Round(20 * Math.Clamp(1 - (now - publishedAt).TotalHours / 72, 0, 1), 2);
        return new(explicitScore + learned + freshness + vote * 40, explicitScore, learned, freshness, vote * 40, matched);
    }
}
