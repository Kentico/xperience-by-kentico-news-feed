namespace Kentico.Xperience.Labs.NewsFeed.Services;

/// <summary>
/// Loads the registered feeds. Implemented by the library: it caches each feed, falls back to the last good copy,
/// and sanitizes the items. Sites add feeds with <c>AddNewsFeed</c> instead of implementing this interface.
/// </summary>
public interface INewsFeedService
{
    /// <summary>
    /// Names of the registered feeds, in registration order.
    /// </summary>
    public IReadOnlyList<string> FeedNames { get; }

    public Task<NewsFeedFetchResult> GetFeedAsync(string feedName, bool forceRefresh, CancellationToken cancellationToken);

    /// <summary>
    /// Loads every registered feed in parallel. A failing feed does not affect the others.
    /// </summary>
    public Task<IReadOnlyList<NewsFeedFetchResult>> GetFeedsAsync(bool forceRefresh, CancellationToken cancellationToken);
}

/// <summary>
/// A source of one feed, for example an intranet API. Throw on failure: the library logs the error and shows
/// the last good copy.
/// </summary>
public interface INewsFeedSource
{
    public Task<NewsFeedData> FetchAsync(NewsFeedSourceContext context, CancellationToken cancellationToken);
}

/// <param name="FeedName">The feed's registered name.</param>
/// <param name="Settings">The feed's settings from configuration.</param>
/// <param name="HttpClient">An HTTP client for this feed, with timeout and retry.</param>
public sealed record NewsFeedSourceContext(string FeedName, NewsFeedSettings Settings, HttpClient HttpClient);
