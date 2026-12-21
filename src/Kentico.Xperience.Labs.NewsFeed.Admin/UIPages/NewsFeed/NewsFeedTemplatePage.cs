using CMS.Membership;

using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Labs.NewsFeed.Services;

namespace Kentico.Xperience.Labs.NewsFeed.Admin;

[UIPermission(SystemPermissions.VIEW)]
[UIPermission(SystemPermissions.UPDATE)]
[UIEvaluatePermission(SystemPermissions.VIEW)]
public class NewsFeedTemplatePage(INewsFeedService newsFeedService) : Page<NewsFeedTemplateProperties>
{
    public override Task<NewsFeedTemplateProperties> ConfigureTemplateProperties(NewsFeedTemplateProperties properties) =>
        Task.FromResult(properties);

    // Slice 3 adds the feed switch; until then the page shows the first registered feed
    [PageCommand(Permission = SystemPermissions.VIEW)]
    public async Task<ICommandResponse<NewsFeedTemplateProperties>> LoadFeed(CancellationToken cancellationToken)
    {
        var result = await newsFeedService.GetFeedAsync(newsFeedService.FeedNames[0], forceRefresh: false, cancellationToken);

        return AddStatusMessage(ResponseFrom(BuildTemplateProperties(result)), result, successMessage: null);
    }

    [PageCommand(Permission = SystemPermissions.UPDATE)]
    public async Task<ICommandResponse<NewsFeedTemplateProperties>> RefreshFeed(CancellationToken cancellationToken)
    {
        var result = await newsFeedService.GetFeedAsync(newsFeedService.FeedNames[0], forceRefresh: true, cancellationToken);

        return AddStatusMessage(ResponseFrom(BuildTemplateProperties(result)), result, "News feed refreshed.");
    }

    private static ICommandResponse<NewsFeedTemplateProperties> AddStatusMessage(
        ICommandResponse<NewsFeedTemplateProperties> response,
        NewsFeedFetchResult result,
        string? successMessage)
    {
        if (result.IsSuccess)
        {
            return successMessage is null ? response : response.AddSuccessMessage(successMessage);
        }

        string message = GetStatusMessage(result);

        return result.IsStale
            ? response.AddWarningMessage(message)
            : response.AddErrorMessage(message);
    }

    private static string GetStatusMessage(NewsFeedFetchResult result)
    {
        string error = string.IsNullOrWhiteSpace(result.ErrorMessage) ? "The news feed could not be loaded." : result.ErrorMessage;

        return result.IsStale
            ? $"{error} Showing the copy saved {result.Data.RetrievedAtUtc:u}."
            : error;
    }

    private static NewsFeedTemplateProperties BuildTemplateProperties(NewsFeedFetchResult result)
    {
        var feed = result.Data;

        return new NewsFeedTemplateProperties
        {
            FeedTitle = feed.Title,
            FeedShortDescription = feed.Description,
            FeedItems = feed.Items.Select(MapItem).ToArray(),
            LastRetrievedUtc = feed.RetrievedAtUtc.ToString("u"),
            IsEmpty = feed.Items.Count == 0,
            IsFromCache = result.IsFromCache,
            HasError = !result.IsSuccess,
            IsStale = result.IsStale,
            StatusMessage = result.IsSuccess ? string.Empty : GetStatusMessage(result),
        };
    }

    private static NewsFeedItemClientProperties MapItem(NewsFeedItemData item) =>
        new()
        {
            Heading = item.Heading,
            DescriptionHtml = item.DescriptionHtml,
            CtaLabel = item.CtaLabel,
            CtaUrl = item.CtaUrl,
            Tags = item.Tags,
            PublishedAtUtc = item.PublishedAtUtc,
        };
}

public sealed class NewsFeedTemplateProperties : TemplateClientProperties
{
    public string FeedTitle { get; set; } = string.Empty;

    public string FeedShortDescription { get; set; } = string.Empty;

    public IReadOnlyList<NewsFeedItemClientProperties> FeedItems { get; set; } = [];

    public string LastRetrievedUtc { get; set; } = string.Empty;

    public bool IsEmpty { get; set; }

    public bool IsFromCache { get; set; }

    public bool HasError { get; set; }

    public bool IsStale { get; set; }

    public string StatusMessage { get; set; } = string.Empty;
}

public sealed class NewsFeedItemClientProperties
{
    public string Heading { get; set; } = string.Empty;

    public string DescriptionHtml { get; set; } = string.Empty;

    public string? CtaLabel { get; set; }

    public string? CtaUrl { get; set; }

    public IReadOnlyList<string> Tags { get; set; } = [];

    public DateTimeOffset? PublishedAtUtc { get; set; }
}
