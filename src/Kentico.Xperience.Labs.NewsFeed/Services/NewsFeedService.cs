using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Kentico.Xperience.Labs.NewsFeed.Services;

/// <summary>
/// Runs every feed through the same pipeline: memory cache, source fetch, last good copy on failure,
/// then sanitization, IDs, sorting, and the item limit.
/// </summary>
internal sealed class NewsFeedService : INewsFeedService
{
    private const string GenericError = "The feed could not be loaded.";

    private readonly Dictionary<string, INewsFeedSource> sources;
    private readonly IOptionsMonitor<NewsFeedOptions> options;
    private readonly IMemoryCache cache;
    private readonly IHttpClientFactory httpClientFactory;
    private readonly LastGoodCopyStore lastGoodCopy;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<NewsFeedService> logger;

    public NewsFeedService(
        NewsFeedRegistrations registrations,
        IServiceProvider serviceProvider,
        IOptionsMonitor<NewsFeedOptions> options,
        IMemoryCache cache,
        IHttpClientFactory httpClientFactory,
        LastGoodCopyStore lastGoodCopy,
        TimeProvider timeProvider,
        ILogger<NewsFeedService> logger)
    {
        FeedNames = [.. registrations.All.Select(registration => registration.Name)];
        sources = registrations.All.ToDictionary(registration => registration.Name, registration => registration.CreateSource(serviceProvider), StringComparer.Ordinal);
        this.options = options;
        this.cache = cache;
        this.httpClientFactory = httpClientFactory;
        this.lastGoodCopy = lastGoodCopy;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    public IReadOnlyList<string> FeedNames { get; }

    internal static string HttpClientName(string feedName) => $"Kentico.Xperience.Labs.NewsFeed:{feedName}";

    public async Task<IReadOnlyList<NewsFeedFetchResult>> GetFeedsAsync(bool forceRefresh, CancellationToken cancellationToken) =>
        await Task.WhenAll(FeedNames.Select(feedName => GetFeedAsync(feedName, forceRefresh, cancellationToken)));

    public async Task<NewsFeedFetchResult> GetFeedAsync(string feedName, bool forceRefresh, CancellationToken cancellationToken)
    {
        if (!sources.TryGetValue(feedName, out var source))
        {
            throw new ArgumentException($"No news feed named '{feedName}' is registered.", nameof(feedName));
        }

        var currentOptions = options.CurrentValue;
        var settings = currentOptions.Feeds.GetValueOrDefault(feedName) ?? new NewsFeedSettings();
        string cacheKey = $"Kentico.Xperience.Labs.NewsFeed:{feedName}";

        // A forced refresh skips the cached copy but keeps it until the new fetch succeeds
        if (!forceRefresh && cache.TryGetValue(cacheKey, out NewsFeedData? cached) && cached is not null)
        {
            return new NewsFeedFetchResult(feedName, cached, IsSuccess: true, IsFromCache: true, ErrorMessage: null);
        }

        try
        {
            var context = new NewsFeedSourceContext(feedName, settings, httpClientFactory.CreateClient(HttpClientName(feedName)));
            var data = Prepare(feedName, settings, await source.FetchAsync(context, cancellationToken));

            // Size 1: a host cache with a SizeLimit rejects entries without a size
            cache.Set(cacheKey, data, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(settings.CacheDurationMinutes),
                Size = 1,
            });
            if (currentOptions.LastGoodCopyEnabled)
            {
                await lastGoodCopy.SaveAsync(feedName, data, cancellationToken);
            }

            return new NewsFeedFetchResult(feedName, data, IsSuccess: true, IsFromCache: false, ErrorMessage: null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "News feed '{FeedName}' could not be loaded.", feedName);

            string message = ex switch
            {
                NewsFeedMappingException or NewsFeedSourceException => ex.Message,
                HttpRequestException => $"{GenericError} {ex.Message}",
                _ => GenericError,
            };

            var saved = currentOptions.LastGoodCopyEnabled ? await lastGoodCopy.LoadAsync(feedName, cancellationToken) : null;

            return saved is null
                ? new NewsFeedFetchResult(feedName, NewsFeedData.Empty(Title(feedName, settings, null)), IsSuccess: false, IsFromCache: false, message)
                : new NewsFeedFetchResult(feedName, saved, IsSuccess: false, IsFromCache: true, message, IsStale: true);
        }
    }

    private NewsFeedData Prepare(string feedName, NewsFeedSettings settings, NewsFeedData data)
    {
        var items = data.Items
            .Select(item => NewsFeedContentSanitizer.Sanitize(item) with
            {
                Id = string.IsNullOrWhiteSpace(item.Id) ? DeriveId(item) : item.Id,
                FeedName = feedName,
            })
            .OrderByDescending(item => item.PublishedAtUtc.HasValue)
            .ThenByDescending(item => item.PublishedAtUtc)
            .Take(settings.MaxItems)
            .ToList();

        return new NewsFeedData(
            Title(feedName, settings, data.Title),
            string.IsNullOrWhiteSpace(settings.Description) ? data.Description : settings.Description,
            items)
        {
            RetrievedAtUtc = timeProvider.GetUtcNow(),
        };
    }

    private static string Title(string feedName, NewsFeedSettings settings, string? sourceTitle)
    {
        if (!string.IsNullOrWhiteSpace(settings.DisplayName))
        {
            return settings.DisplayName;
        }

        return string.IsNullOrWhiteSpace(sourceTitle) ? feedName : sourceTitle;
    }

    private static string DeriveId(NewsFeedItemData item)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{item.Heading}|{item.PublishedAtUtc:O}"));

        return Convert.ToHexStringLower(bytes)[..32];
    }
}
