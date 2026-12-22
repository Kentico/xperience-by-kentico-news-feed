using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

using Kentico.Xperience.Labs.NewsFeed.Services;

namespace Kentico.Xperience.Labs.NewsFeed.Rss;

public sealed class RssFeedSourceBuilder
{
    private string ctaLabel = "Read more";

    internal RssFeedSourceBuilder()
    {
    }

    /// <summary>
    /// The feed URL. When not set, <see cref="NewsFeedSettings.EndpointUrl"/> from configuration is used.
    /// </summary>
    public RssFeedSourceBuilder Url(string feedUrl)
    {
        if (NewsFeedContentSanitizer.SanitizeUrl(feedUrl) is null)
        {
            throw new ArgumentException("The feed URL must be an absolute http or https URL.", nameof(feedUrl));
        }

        FeedUrl = feedUrl;
        return this;
    }

    /// <summary>
    /// Label of each item's link. Default: "Read more".
    /// </summary>
    public RssFeedSourceBuilder CtaLabel(string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ctaLabel = label;
        return this;
    }

    internal string? FeedUrl { get; private set; }

    internal RssFeedSource Build() => new(FeedUrl, ctaLabel);
}

/// <summary>
/// Reads RSS 2.0 and Atom feeds.
/// </summary>
internal sealed partial class RssFeedSource(string? url, string ctaLabel) : INewsFeedSource
{
    private static readonly XNamespace atom = "http://www.w3.org/2005/Atom";
    private static readonly XNamespace content = "http://purl.org/rss/1.0/modules/content/";
    private static readonly XNamespace dublinCore = "http://purl.org/dc/elements/1.1/";

    private static readonly Dictionary<string, string> zones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Z"] = "+00:00",
        ["UT"] = "+00:00",
        ["UTC"] = "+00:00",
        ["GMT"] = "+00:00",
        ["EST"] = "-05:00",
        ["EDT"] = "-04:00",
        ["CST"] = "-06:00",
        ["CDT"] = "-05:00",
        ["MST"] = "-07:00",
        ["MDT"] = "-06:00",
        ["PST"] = "-08:00",
        ["PDT"] = "-07:00",
    };

    private static readonly string[] rfc822Formats =
    [
        "d MMM yyyy HH:mm:ss zzz",
        "d MMM yyyy HH:mm zzz",
        "d MMM yy HH:mm:ss zzz",
        "d MMM yy HH:mm zzz",
    ];

    public async Task<NewsFeedData> FetchAsync(NewsFeedSourceContext context, CancellationToken cancellationToken)
    {
        string feedUrl = url ?? context.Settings.EndpointUrl
            ?? throw new NewsFeedSourceException("The feed has no URL.");

        using var response = await context.HttpClient.GetAsync(feedUrl, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new NewsFeedSourceException($"The feed returned {(int)response.StatusCode} {response.ReasonPhrase}.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);

        return await ParseAsync(stream, ctaLabel, cancellationToken);
    }

    internal static async Task<NewsFeedData> ParseAsync(Stream stream, string ctaLabel, CancellationToken cancellationToken)
    {
        XDocument document;
        try
        {
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                Async = true,
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
            });
            document = await XDocument.LoadAsync(reader, LoadOptions.None, cancellationToken);
        }
        catch (XmlException ex)
        {
            throw new NewsFeedSourceException($"The feed is not valid XML: {ex.Message}", ex);
        }

        var root = document.Root;

        return root?.Name.LocalName switch
        {
            "rss" when root.Element("channel") is { } channel => ParseRss(channel, ctaLabel),
            "feed" when root.Name.Namespace == atom => ParseAtom(root, ctaLabel),
            _ => throw new NewsFeedSourceException("The feed is neither RSS 2.0 nor Atom."),
        };
    }

    private static NewsFeedData ParseRss(XElement channel, string ctaLabel)
    {
        var items = channel.Elements("item").Select(item =>
        {
            string heading = Text(item.Element("title")) ?? string.Empty;
            string? link = Text(item.Element("link"));
            var publishedAt = ParseDate(Text(item.Element("pubDate")) ?? Text(item.Element(dublinCore + "date")));
            string id = Text(item.Element("guid")) ?? link ?? Hash(heading, publishedAt);
            string description = Text(item.Element("description")) ?? Text(item.Element(content + "encoded")) ?? string.Empty;

            return CreateItem(id, heading, description, publishedAt, link, ctaLabel, item.Elements("category").Select(Text));
        });

        return new NewsFeedData(Text(channel.Element("title")) ?? string.Empty, Text(channel.Element("description")) ?? string.Empty, [.. items]);
    }

    private static NewsFeedData ParseAtom(XElement feed, string ctaLabel)
    {
        var items = feed.Elements(atom + "entry").Select(entry =>
        {
            string heading = Text(entry.Element(atom + "title")) ?? string.Empty;
            string? link = entry.Elements(atom + "link")
                .Where(element => (string?)element.Attribute("rel") is null or "alternate")
                .Select(element => (string?)element.Attribute("href"))
                .FirstOrDefault(href => !string.IsNullOrWhiteSpace(href));
            var publishedAt = ParseDate(Text(entry.Element(atom + "published")) ?? Text(entry.Element(atom + "updated")));
            string id = Text(entry.Element(atom + "id")) ?? link ?? Hash(heading, publishedAt);
            string description = AtomHtml(entry.Element(atom + "summary")) ?? AtomHtml(entry.Element(atom + "content")) ?? string.Empty;
            var tags = entry.Elements(atom + "category").Select(element => ((string?)element.Attribute("label") ?? (string?)element.Attribute("term"))?.Trim());

            return CreateItem(id, heading, description, publishedAt, link, ctaLabel, tags);
        });

        return new NewsFeedData(Text(feed.Element(atom + "title")) ?? string.Empty, Text(feed.Element(atom + "subtitle")) ?? string.Empty, [.. items]);
    }

    private static NewsFeedItemData CreateItem(
        string id,
        string heading,
        string description,
        DateTimeOffset? publishedAt,
        string? link,
        string ctaLabel,
        IEnumerable<string?> tags)
    {
        bool hasLink = NewsFeedContentSanitizer.SanitizeUrl(link) is not null;

        return new NewsFeedItemData(id, heading, description, publishedAt)
        {
            CtaUrl = hasLink ? link : null,
            CtaLabel = hasLink ? ctaLabel : null,
            Tags = [.. tags.Where(tag => !string.IsNullOrWhiteSpace(tag)).Select(tag => tag!).Distinct(StringComparer.OrdinalIgnoreCase)],
        };
    }

    /// <summary>
    /// An Atom text construct as HTML: <c>html</c> is HTML once decoded, <c>xhtml</c> is markup inside a div,
    /// and <c>text</c> (the default) is plain text.
    /// </summary>
    private static string? AtomHtml(XElement? element)
    {
        if (element is null)
        {
            return null;
        }

        string? value = (string?)element.Attribute("type") switch
        {
            "html" => Text(element),
            "xhtml" => XhtmlToHtml(element.Elements().FirstOrDefault()),
            _ => Text(element) is { } text ? WebUtility.HtmlEncode(text) : null,
        };

        return string.IsNullOrEmpty(value) ? null : value;
    }

    // The markup inside an xhtml construct's div, without the XHTML namespace on every element
    private static string? XhtmlToHtml(XElement? div)
    {
        if (div is null)
        {
            return null;
        }

        var copy = new XElement(div);
        foreach (var descendant in copy.DescendantsAndSelf())
        {
            descendant.Name = descendant.Name.LocalName;
            descendant.Attributes().Where(attribute => attribute.IsNamespaceDeclaration).Remove();
        }

        return string.Concat(copy.Nodes().Select(node => node.ToString(SaveOptions.DisableFormatting))).Trim();
    }

    private static string? Text(XElement? element)
    {
        string? value = element?.Value.Trim();

        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static string Hash(string heading, DateTimeOffset? publishedAt)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{heading}|{publishedAt:O}"));

        return Convert.ToHexStringLower(bytes)[..32];
    }

    /// <summary>
    /// RFC 822 dates with tolerant parsing (for example <c>Wed, 02 Dec 2026 07:00:00 Z</c>), then ISO 8601.
    /// Unparseable dates map to <see langword="null"/>.
    /// </summary>
    internal static DateTimeOffset? ParseDate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string value = text.Trim();
        int comma = value.IndexOf(',', StringComparison.Ordinal);
        if (comma is > 0 and <= 9)
        {
            value = value[(comma + 1)..].Trim();
        }

        int lastSpace = value.LastIndexOf(' ');
        if (lastSpace > 0)
        {
            string zone = value[(lastSpace + 1)..];
            if (zones.TryGetValue(zone, out string? offset))
            {
                value = value[..lastSpace] + " " + offset;
            }
            else if (NumericZone().Match(zone) is { Success: true } match)
            {
                value = $"{value[..lastSpace]} {match.Groups[1].Value}{match.Groups[2].Value}:{match.Groups[3].Value}";
            }
        }

        if (DateTimeOffset.TryParseExact(value, rfc822Formats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var date)
            || DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out date))
        {
            return date.ToUniversalTime();
        }

        return null;
    }

    [GeneratedRegex(@"^([+-])(\d{2})(\d{2})$")]
    private static partial Regex NumericZone();
}
