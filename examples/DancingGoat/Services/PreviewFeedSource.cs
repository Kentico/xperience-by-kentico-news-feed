#nullable enable

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Kentico.Xperience.Labs.NewsFeed.Services;

using Microsoft.Extensions.Options;

namespace DancingGoat.Services;

/// <summary>
/// Sample-only feed of synthetic items, to check the table of contents grouping and scrolling with more content
/// than the CI repository holds.
/// </summary>
public sealed class PreviewFeedSource(IOptions<NewsFeedPreviewOptions> options, TimeProvider timeProvider) : INewsFeedSource
{
    public Task<NewsFeedData> FetchAsync(NewsFeedSourceContext context, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        // Start of the day, not now: dates that move on every refresh would make read items new again
        var now = new DateTimeOffset(timeProvider.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);

        var items = Enumerable.Range(1, settings.ItemCount)
            .Select(index =>
            {
                int monthOffset = (index - 1) % settings.WindowMonths;
                var publishedAt = now.AddMonths(-monthOffset).AddDays(-(index % 7));

                return new NewsFeedItemData(
                    $"preview-{index}",
                    $"Preview release update {index}",
                    $"<p>This is synthetic preview content item {index} used to validate ToC grouping and scrolling behavior.</p>",
                    publishedAt)
                {
                    Tags = ["Preview", "UX Validation"],
                };
            })
            .ToList();

        return Task.FromResult(new NewsFeedData("Preview", "Synthetic items for checking the layout.", items));
    }
}
