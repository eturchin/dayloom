using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Dayloom.Core;

namespace Dayloom.Api.News;

public record FeedDefinition(string Id, string Name, string Url);
public record FeedItem(string Url, string Title, string Summary, DateTimeOffset PublishedAt, bool DateEstimated, string[] Topics);
public static partial class RssAdapter
{
    public static readonly FeedDefinition[] Feeds =
    [
        new("habr", "Хабр", "https://habr.com/ru/rss/news/?fl=ru"),
        new("lenta", "Лента.ру", "https://lenta.ru/rss"),
        new("elementy", "Элементы", "https://elementy.ru/rss/news")
    ];
    public static FeedItem[] Parse(Stream stream, string source, DateTimeOffset fetchedAt)
    {
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 3_000_000 });
        var doc = XDocument.Load(reader);
        var results = new List<FeedItem>();
        foreach (var e in doc.Descendants().Where(e => e.Name.LocalName is "item" or "entry").Take(60))
        {
            string Value(params string[] names) => e.Elements().FirstOrDefault(n => names.Contains(n.Name.LocalName))?.Value ?? "";
            var linkElement = e.Elements().FirstOrDefault(n => n.Name.LocalName == "link" && (n.Attribute("rel") is null || n.Attribute("rel")?.Value == "alternate"));
            var link = linkElement?.Attribute("href")?.Value ?? linkElement?.Value;
            if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo)) continue;
            var builder = new UriBuilder(uri) { Fragment = "" };
            builder.Query = string.Join("&", uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Where(p => !p.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)));
            var url = builder.Uri.AbsoluteUri;
            var title = PlainText(Value("title"), 500);
            if (title.Length == 0 || url.Length > 2048) continue;
            var summary = PlainText(Value("description", "summary", "content", "encoded"), 350);
            var validDate = DateTimeOffset.TryParse(Value("pubDate", "published", "updated", "date"), CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var published);
            results.Add(new(url, title, summary, validDate ? published.ToUniversalTime() : fetchedAt, !validDate, Recommendations.Classify(title, summary, source)));
        }
        if (results.Count == 0) throw new XmlException("Источник вернул ленту без подходящих новостей.");
        return results.DistinctBy(x => x.Url).ToArray();
    }
    public static string PlainText(string input, int maxLength)
    {
        var text = Spaces().Replace(WebUtility.HtmlDecode(Tags().Replace(input, " ")), " ").Trim();
        return text.Length <= maxLength ? text : text[..(maxLength - 1)] + "…";
    }
    [GeneratedRegex("<[^>]*>")] private static partial Regex Tags();
    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
}
