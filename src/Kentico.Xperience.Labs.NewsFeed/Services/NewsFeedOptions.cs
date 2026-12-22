using System.ComponentModel.DataAnnotations;

namespace Kentico.Xperience.Labs.NewsFeed.Services;

public sealed class NewsFeedOptions
{
    public const string SectionName = "KenticoLabsNewsFeed";

    /// <summary>
    /// Settings per feed, keyed by the name the feed was registered with.
    /// </summary>
    public Dictionary<string, NewsFeedSettings> Feeds { get; set; } = new(StringComparer.Ordinal);

    /// <summary>
    /// When <see langword="true"/> (the default), each successful fetch is saved to
    /// <c>App_Data/NewsFeed/{feed}/feed.json</c> and shown when a later fetch fails.
    /// </summary>
    public bool LastGoodCopyEnabled { get; set; } = true;

    /// <summary>
    /// On a user's first visit to a feed (no state in their browser), items published in this many past days
    /// show as new; older items count as seen and read. <c>0</c> shows every item as new.
    /// </summary>
    [Range(0, 3650)]
    public int FirstVisitNewItemDays { get; set; } = 30;
}

/// <summary>
/// Settings of one feed, from <c>KenticoLabsNewsFeed:Feeds:{feed}</c>.
/// </summary>
public sealed class NewsFeedSettings
{
    /// <summary>
    /// When <see langword="false"/>, the feed is not fetched or shown, and its other settings are not validated.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Feed title shown in the administration. Overrides the title the source returns.
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// Feed description. Overrides the description the source returns.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// GraphQL endpoint of a headless channel, or the URL of an RSS or Atom feed.
    /// </summary>
    public string? EndpointUrl { get; set; }

    /// <summary>
    /// Headless channel API key.
    /// </summary>
    public string? BearerToken { get; set; }

    /// <summary>
    /// ID of the headless item a single-item root reads (<c>args.Variable("id", s => s.FeedItemId)</c>).
    /// </summary>
    public string? FeedItemId { get; set; }

    /// <summary>
    /// Other values the feed's mapping reads (<c>args.Variable("x", s => s.Parameters["x"])</c>).
    /// </summary>
    public Dictionary<string, string> Parameters { get; set; } = new(StringComparer.Ordinal);

    [Range(1, 1440)]
    public int CacheDurationMinutes { get; set; } = 5;

    /// <summary>
    /// The newest items kept from each fetch.
    /// </summary>
    [Range(1, 1000)]
    public int MaxItems { get; set; } = 50;

    /// <summary>
    /// The most items of this feed that the <b>All feeds</b> view shows, so a busy feed does not bury the others.
    /// Empty shows every item.
    /// </summary>
    [Range(1, 1000)]
    public int? MaxItemsInAll { get; set; }
}
