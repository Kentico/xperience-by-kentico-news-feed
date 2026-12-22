#nullable enable

using DancingGoat.Services;

using Kentico.Xperience.Labs.NewsFeed;
using Kentico.Xperience.Labs.NewsFeed.GraphQL;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DancingGoat;

/// <summary>
/// The sample's feeds: three headless channels that share the <c>DancingGoat.FeedItem</c> type and an
/// optional feed of synthetic items. The library adds Kentico's three RSS feeds.
/// </summary>
public static class NewsFeedServiceCollectionExtensions
{
    private static readonly string[] HEADLESS_FEEDS = ["product-news", "events", "product-updates"];

    public static IServiceCollection AddDancingGoatNewsFeeds(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<NewsFeedPreviewOptions>()
            .Bind(configuration.GetSection(NewsFeedPreviewOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        bool previewEnabled = configuration.GetValue<bool>($"{NewsFeedPreviewOptions.SectionName}:{nameof(NewsFeedPreviewOptions.Enabled)}");

        return services.AddNewsFeed(configuration, feeds =>
        {
            foreach (string feed in HEADLESS_FEEDS)
            {
                feeds.AddGraphQL(feed, source => MapFeedItems(source, feed));
            }

            if (previewEnabled)
            {
                feeds.AddSource<PreviewFeedSource>("preview");
            }
        });
    }

    private static void MapFeedItems(GraphQLFeedSourceBuilder source, string feed) =>
        source
            .Schema(typeof(NewsFeedServiceCollectionExtensions).Assembly, $"NewsFeed.{feed}.graphql")
            .Root("dancingGoatFeedItemCollection", args => args
                .Take(50)
                .Sort("feedItemPublishedDate", descending: true))
            .Item("DancingGoatFeedItem", item => item
                .Heading("feedItemTitle")
                .DescriptionHtml("feedItemSummaryHTML")
                .PublishedAt("feedItemPublishedDate")
                .CtaLabel("feedItemCTALabel")
                .CtaUrl("feedItemCTAURL", "feedItemCTAPage._system.url")
                .Tags("feedItemTags")
                .Image("feedItemImage.imageFile"));
}
