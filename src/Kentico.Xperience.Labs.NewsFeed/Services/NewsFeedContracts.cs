namespace Kentico.Xperience.Labs.NewsFeed.Services;

/// <summary>
/// One feed item.
/// </summary>
/// <param name="Id">Stable ID of the item within its feed. When empty, the library derives one from the heading and date.</param>
/// <param name="Heading">Plain text heading.</param>
/// <param name="DescriptionHtml">HTML description. The library sanitizes it.</param>
/// <param name="PublishedAtUtc">Publish date, used for sorting and grouping.</param>
public sealed record NewsFeedItemData(
    string Id,
    string Heading,
    string DescriptionHtml,
    DateTimeOffset? PublishedAtUtc)
{
    public string? CtaLabel { get; init; }

    public string? CtaUrl { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public string? ImageUrl { get; init; }

    /// <summary>
    /// Set by the library: the name of the feed the item belongs to.
    /// </summary>
    public string FeedName { get; init; } = string.Empty;
}

/// <summary>
/// A feed as a source returns it.
/// </summary>
/// <param name="Title">Feed title. Configuration (<see cref="NewsFeedSettings.DisplayName"/>) overrides it.</param>
/// <param name="Description">Feed description. Configuration (<see cref="NewsFeedSettings.Description"/>) overrides it.</param>
/// <param name="Items">The feed items.</param>
public sealed record NewsFeedData(
    string Title,
    string Description,
    IReadOnlyList<NewsFeedItemData> Items)
{
    /// <summary>
    /// Set by the library: when the source returned the data.
    /// </summary>
    public DateTimeOffset RetrievedAtUtc { get; init; }

    public static NewsFeedData Empty(string title) => new(title, string.Empty, []);
}

/// <param name="FeedName">The feed's registered name.</param>
/// <param name="Data">The feed; on failure, an empty feed or the last good copy.</param>
/// <param name="IsSuccess">Whether the latest fetch succeeded.</param>
/// <param name="IsFromCache">Whether <paramref name="Data"/> came from a cache instead of the source.</param>
/// <param name="ErrorMessage">Shown to the user when <paramref name="IsSuccess"/> is <see langword="false"/>.</param>
/// <param name="IsStale">The fetch failed and <paramref name="Data"/> is the last good copy.</param>
public sealed record NewsFeedFetchResult(
    string FeedName,
    NewsFeedData Data,
    bool IsSuccess,
    bool IsFromCache,
    string? ErrorMessage,
    bool IsStale = false);

/// <summary>
/// Thrown when a feed's mapping does not match its schema. The message names the feed, type, and field,
/// and suggests the closest valid names.
/// </summary>
public sealed class NewsFeedMappingException(string message) : Exception(message);

/// <summary>
/// Thrown by a source when it cannot return a feed, for example when the endpoint returns an error.
/// The message is shown to administrators.
/// </summary>
public sealed class NewsFeedSourceException : Exception
{
    public NewsFeedSourceException(string message)
        : base(message)
    {
    }

    public NewsFeedSourceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
