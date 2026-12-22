using System.Security.Cryptography;
using System.Text;

using CMS.Helpers;
using CMS.Membership;

using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Admin.Base.Authentication;
using Kentico.Xperience.Labs.NewsFeed.Services;

using Microsoft.Extensions.Options;

namespace Kentico.Xperience.Labs.NewsFeed.Admin;

[UIPermission(SystemPermissions.VIEW)]
[UIPermission(SystemPermissions.UPDATE)]
[UIEvaluatePermission(SystemPermissions.VIEW)]
public class NewsFeedTemplatePage(
    INewsFeedService newsFeedService,
    IOptionsMonitor<NewsFeedOptions> options,
    IAuthenticatedUserAccessor userAccessor)
    : Page<NewsFeedTemplateProperties>
{
    private const string DefaultError = "The news feed could not be loaded.";

    public override async Task<NewsFeedTemplateProperties> ConfigureTemplateProperties(NewsFeedTemplateProperties properties)
    {
        var feeds = options.CurrentValue.Feeds;

        properties.Feeds = newsFeedService.FeedNames
            .Select(name => new NewsFeedSummaryClientProperties
            {
                Name = name,
                Title = feeds.GetValueOrDefault(name)?.DisplayName is { Length: > 0 } displayName ? displayName : name,
            })
            .ToArray();

        var user = await userAccessor.Get();
        properties.UserKey = user is null ? string.Empty : GetUserKey(user.UserGUID, ValidationHelper.HashStringSalt);
        properties.FirstVisitNewItemDays = options.CurrentValue.FirstVisitNewItemDays;

        return properties;
    }

    // The client calls this once per feed, in parallel. Failures show in the feed's own view, not as notifications.
    [PageCommand(Permission = SystemPermissions.VIEW)]
    public async Task<ICommandResponse<NewsFeedClientProperties>> LoadFeed(NewsFeedCommandArguments args, CancellationToken cancellationToken)
    {
        if (!IsRegistered(args.FeedName))
        {
            return ResponseFrom(new NewsFeedClientProperties()).AddErrorMessage(UnknownFeed(args.FeedName));
        }

        var result = await newsFeedService.GetFeedAsync(args.FeedName!, forceRefresh: false, cancellationToken);

        return ResponseFrom(MapFeed(result));
    }

    // Refreshes one feed, or every feed when the client sends no name (the All feeds view)
    [PageCommand(Permission = SystemPermissions.UPDATE)]
    public async Task<ICommandResponse<NewsFeedRefreshResult>> RefreshFeed(NewsFeedCommandArguments args, CancellationToken cancellationToken)
    {
        IReadOnlyList<NewsFeedFetchResult> results;

        if (string.IsNullOrEmpty(args.FeedName))
        {
            results = await newsFeedService.GetFeedsAsync(forceRefresh: true, cancellationToken);
        }
        else if (IsRegistered(args.FeedName))
        {
            results = [await newsFeedService.GetFeedAsync(args.FeedName, forceRefresh: true, cancellationToken)];
        }
        else
        {
            return ResponseFrom(new NewsFeedRefreshResult()).AddErrorMessage(UnknownFeed(args.FeedName));
        }

        var response = ResponseFrom(new NewsFeedRefreshResult { Feeds = results.Select(MapFeed).ToArray() });
        var failed = results.Where(result => !result.IsSuccess).ToList();

        if (failed.Count == 0)
        {
            return response.AddSuccessMessage(results.Count == 1 ? "News feed refreshed." : "News feeds refreshed.");
        }

        string message = string.Join(" ", failed.Select(result =>
            results.Count == 1 ? GetStatusMessage(result) : $"{result.Data.Title}: {GetStatusMessage(result)}"));

        return failed.All(result => result.IsStale)
            ? response.AddWarningMessage(message)
            : response.AddErrorMessage(message);
    }

    // Keys the client's unread state in local storage. An HMAC, so the browser never holds the user GUID and the key
    // cannot be computed without the site's salt.
    private static string GetUserKey(Guid userGuid, string salt)
    {
        byte[] hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(salt), Encoding.UTF8.GetBytes(userGuid.ToString("N")));

        return Convert.ToHexStringLower(hash);
    }

    private bool IsRegistered(string? feedName) =>
        feedName is not null && newsFeedService.FeedNames.Contains(feedName, StringComparer.Ordinal);

    private static string UnknownFeed(string? feedName) => $"No news feed named '{feedName}' is registered.";

    private static string GetStatusMessage(NewsFeedFetchResult result)
    {
        string error = string.IsNullOrWhiteSpace(result.ErrorMessage) ? DefaultError : result.ErrorMessage;

        return result.IsStale
            ? $"{error} Showing the copy saved {result.Data.RetrievedAtUtc:u}."
            : error;
    }

    private NewsFeedClientProperties MapFeed(NewsFeedFetchResult result)
    {
        var feed = result.Data;

        return new NewsFeedClientProperties
        {
            Name = result.FeedName,
            Title = feed.Title,
            Description = feed.Description,
            Items = feed.Items.Select(MapItem).ToArray(),
            LastRetrievedUtc = feed.RetrievedAtUtc == default ? string.Empty : feed.RetrievedAtUtc.ToString("u"),
            IsFromCache = result.IsFromCache,
            HasError = !result.IsSuccess,
            IsStale = result.IsStale,
            StatusMessage = result.IsSuccess ? string.Empty : GetStatusMessage(result),
            MaxItemsInAll = options.CurrentValue.Feeds.GetValueOrDefault(result.FeedName)?.MaxItemsInAll,
        };
    }

    private static NewsFeedItemClientProperties MapItem(NewsFeedItemData item) =>
        new()
        {
            Id = item.Id,
            FeedName = item.FeedName,
            Heading = item.Heading,
            DescriptionHtml = item.DescriptionHtml,
            CtaLabel = item.CtaLabel,
            CtaUrl = item.CtaUrl,
            ImageUrl = item.ImageUrl,
            Tags = item.Tags,
            PublishedAtUtc = item.PublishedAtUtc,
        };
}

public sealed class NewsFeedTemplateProperties : TemplateClientProperties
{
    /// <summary>
    /// Registered feeds in registration order, so the client can draw the feed switch before any feed loads.
    /// </summary>
    public IReadOnlyList<NewsFeedSummaryClientProperties> Feeds { get; set; } = [];

    /// <summary>
    /// HMAC of the user GUID that keys the unread state in the browser's local storage. Empty without a user.
    /// </summary>
    public string UserKey { get; set; } = string.Empty;

    /// <summary>
    /// On a first visit, items from this many past days are new; <c>0</c>: every item. From <see cref="NewsFeedOptions.FirstVisitNewItemDays"/>.
    /// </summary>
    public int FirstVisitNewItemDays { get; set; }
}

public sealed class NewsFeedSummaryClientProperties
{
    public string Name { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
}

public sealed class NewsFeedCommandArguments
{
    /// <summary>
    /// The feed to load or refresh. <see cref="NewsFeedTemplatePage.RefreshFeed"/> refreshes every feed when it is empty.
    /// </summary>
    public string? FeedName { get; set; }
}

public sealed class NewsFeedRefreshResult
{
    public IReadOnlyList<NewsFeedClientProperties> Feeds { get; set; } = [];
}

public sealed class NewsFeedClientProperties
{
    public string Name { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public IReadOnlyList<NewsFeedItemClientProperties> Items { get; set; } = [];

    public string LastRetrievedUtc { get; set; } = string.Empty;

    public bool IsFromCache { get; set; }

    public bool HasError { get; set; }

    public bool IsStale { get; set; }

    public string StatusMessage { get; set; } = string.Empty;

    public int? MaxItemsInAll { get; set; }
}

public sealed class NewsFeedItemClientProperties
{
    public string Id { get; set; } = string.Empty;

    public string FeedName { get; set; } = string.Empty;

    public string Heading { get; set; } = string.Empty;

    public string DescriptionHtml { get; set; } = string.Empty;

    public string? CtaLabel { get; set; }

    public string? CtaUrl { get; set; }

    public string? ImageUrl { get; set; }

    public IReadOnlyList<string> Tags { get; set; } = [];

    public DateTimeOffset? PublishedAtUtc { get; set; }
}
