using Kentico.Xperience.Labs.NewsFeed.Services;

namespace Kentico.Xperience.Labs.NewsFeed;

/// <summary>
/// Kentico's public RSS feeds, registered by default. A site turns one off with <c>Enabled: false</c> in the feed's
/// settings, or replaces it by registering a feed with the same name.
/// </summary>
internal static class KenticoFeeds
{
    public static IReadOnlyList<KenticoFeed> All { get; } =
    [
        new("xbyk-security", "https://docs.kentico.com/feeds/xbyk-security.xml", "Security advisories"),
        new("xbyk-releases", "https://docs.kentico.com/feeds/xbyk-releases.xml", "Xperience releases", MaxItemsInAll: 10),
        new("community-blog", "https://community.kentico.com/blog/rss", "Community blog"),
    ];
}

internal sealed record KenticoFeed(string Name, string Url, string DisplayName, int? MaxItemsInAll = null)
{
    /// <summary>
    /// Settings before the site's configuration is applied. New for each call: options must not share an instance.
    /// </summary>
    public NewsFeedSettings CreateDefaultSettings() => new()
    {
        DisplayName = DisplayName,
        CacheDurationMinutes = 60,
        MaxItemsInAll = MaxItemsInAll,
    };
}
