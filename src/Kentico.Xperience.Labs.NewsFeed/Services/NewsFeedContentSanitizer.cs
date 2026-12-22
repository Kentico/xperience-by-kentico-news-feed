using AngleSharp.Dom;

using Ganss.Xss;

namespace Kentico.Xperience.Labs.NewsFeed.Services;

/// <summary>
/// Cleans feed content before the administration renders it. Feed content comes from another
/// system (often another organization), so it is not trusted: scripts, event handlers, styles,
/// and non-HTTP links are removed.
/// </summary>
internal static class NewsFeedContentSanitizer
{
    // HtmlSanitizer is thread-safe once configured; it comes with Kentico.Xperience.WebApp
    private static readonly HtmlSanitizer htmlSanitizer = CreateHtmlSanitizer();

    public static NewsFeedItemData Sanitize(NewsFeedItemData item)
    {
        string? ctaUrl = SanitizeUrl(item.CtaUrl);

        return item with
        {
            DescriptionHtml = SanitizeHtml(item.DescriptionHtml),
            CtaUrl = ctaUrl,
            CtaLabel = ctaUrl is null ? null : item.CtaLabel,
            ImageUrl = SanitizeUrl(item.ImageUrl),
            Heading = item.Heading.Trim(),
        };
    }

    public static string SanitizeHtml(string? html) =>
        string.IsNullOrWhiteSpace(html)
            ? string.Empty
            : htmlSanitizer.Sanitize(html);

    /// <summary>
    /// Returns the URL when it is an absolute <c>http</c> or <c>https</c> URL, otherwise <see langword="null"/>.
    /// </summary>
    public static string? SanitizeUrl(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri.AbsoluteUri
            : null;

    private static HtmlSanitizer CreateHtmlSanitizer()
    {
        var sanitizer = new HtmlSanitizer();

        // Feed content must not restyle or overlay the administration
        sanitizer.AllowedAttributes.Remove("style");
        sanitizer.AllowedAttributes.Remove("class");
        sanitizer.AllowedAttributes.Remove("id");
        // name, like id, can shadow document properties (DOM clobbering, e.g. <img name="querySelector">)
        sanitizer.AllowedAttributes.Remove("name");
        sanitizer.AllowedTags.Remove("form");
        sanitizer.AllowedTags.Remove("input");
        sanitizer.AllowedTags.Remove("button");
        sanitizer.AllowedTags.Remove("select");
        sanitizer.AllowedTags.Remove("textarea");

        sanitizer.AllowedSchemes.Clear();
        sanitizer.AllowedSchemes.Add(Uri.UriSchemeHttps);
        sanitizer.AllowedSchemes.Add(Uri.UriSchemeHttp);
        sanitizer.AllowedSchemes.Add(Uri.UriSchemeMailto);

        sanitizer.AllowedAttributes.Add("target");
        sanitizer.AllowedAttributes.Add("rel");

        // Links open outside the administration and get no access to it
        sanitizer.PostProcessNode += (_, e) =>
        {
            if (e.Node is IElement { LocalName: "a" } anchor && anchor.HasAttribute("href"))
            {
                anchor.SetAttribute("target", "_blank");
                anchor.SetAttribute("rel", "noopener noreferrer");
            }
        };

        return sanitizer;
    }
}
