using Kentico.Xperience.Labs.NewsFeed.Services;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;

namespace Kentico.Xperience.Labs.NewsFeed.Tests;

public class NewsFeedServiceTests
{
    private string contentRoot = string.Empty;

    [SetUp]
    public void SetUp()
    {
        contentRoot = Path.Combine(Path.GetTempPath(), "newsfeed-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(contentRoot);
        FakeSource.Reset();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(contentRoot, recursive: true);

    // Without Kentico's default feeds, which would be fetched from the internet
    private ServiceProvider BuildProvider(Action<NewsFeedBuilder> configure, Dictionary<string, string?>? settings = null)
    {
        var all = KenticoFeeds.All.ToDictionary(feed => $"KenticoLabsNewsFeed:Feeds:{feed.Name}:Enabled", _ => (string?)"false");
        foreach (var (key, value) in settings ?? [])
        {
            all[key] = value;
        }

        return BuildDefaultProvider(configure, all);
    }

    private ServiceProvider BuildDefaultProvider(Action<NewsFeedBuilder>? configure = null, Dictionary<string, string?>? settings = null) =>
        new ServiceCollection()
            .AddLogging()
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ContentRootPath = contentRoot })
            .AddNewsFeed(new ConfigurationBuilder().AddInMemoryCollection(settings ?? []).Build(), configure)
            .BuildServiceProvider();

    private static NewsFeedItemData Item(string id, int day, string heading = "H") =>
        new(id, heading, "<p>ok</p><script>bad()</script>", new DateTimeOffset(2026, 12, day, 0, 0, 0, TimeSpan.Zero));

    [Test]
    public async Task Prepares_Items_And_Caches()
    {
        FakeSource.Next = () => new NewsFeedData("Source title", "Source description",
            [Item("a", 1), Item("", 3, "No id"), new NewsFeedItemData("c", "Undated", "", null), Item("d", 2)]);
        using var provider = BuildProvider(feeds => feeds.AddSource<FakeSource>("news"),
            new() { ["KenticoLabsNewsFeed:Feeds:news:MaxItems"] = "3", ["KenticoLabsNewsFeed:Feeds:news:DisplayName"] = "News" });
        var service = provider.GetRequiredService<INewsFeedService>();

        var first = await service.GetFeedAsync("news", forceRefresh: false, CancellationToken.None);
        var second = await service.GetFeedAsync("news", forceRefresh: false, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(first.IsSuccess, Is.True);
            Assert.That(first.IsFromCache, Is.False);
            Assert.That(first.Data.Title, Is.EqualTo("News"));
            Assert.That(first.Data.Description, Is.EqualTo("Source description"));
            Assert.That(first.Data.Items.Select(item => item.Heading), Is.EqualTo(new[] { "No id", "H", "H" }), "newest first, undated last, MaxItems applied");
            Assert.That(first.Data.Items[0].Id, Has.Length.EqualTo(32));
            Assert.That(first.Data.Items.Select(item => item.FeedName), Is.All.EqualTo("news"));
            Assert.That(first.Data.Items[0].DescriptionHtml, Is.EqualTo("<p>ok</p>"));
            Assert.That(first.Data.RetrievedAtUtc, Is.Not.EqualTo(default(DateTimeOffset)));
            Assert.That(second.IsFromCache, Is.True);
            Assert.That(FakeSource.Calls, Is.EqualTo(1));
            Assert.That(File.Exists(LastGoodCopyStore.GetFilePath(contentRoot, "news")), Is.True);
        });
    }

    [Test]
    public async Task Caches_Apart_From_Host_Cache_With_Size_Limit()
    {
        FakeSource.Next = () => new NewsFeedData("T", "", [Item("a", 1)]);
        using var provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { ContentRootPath = contentRoot })
            .AddMemoryCache(cache => cache.SizeLimit = 10)
            .AddNewsFeed(new ConfigurationBuilder().Build(), feeds => feeds.AddSource<FakeSource>("news"))
            .BuildServiceProvider();
        var service = provider.GetRequiredService<INewsFeedService>();

        var first = await service.GetFeedAsync("news", forceRefresh: false, CancellationToken.None);
        var second = await service.GetFeedAsync("news", forceRefresh: false, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(first.IsSuccess, Is.True);
            Assert.That(second.IsFromCache, Is.True);
        });
    }

    [Test]
    public void Feed_Http_Clients_Limit_Response_Size()
    {
        using var provider = BuildProvider(feeds => feeds.AddRss("rss", rss => rss.Url("https://example.com/rss")));

        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(NewsFeedService.HttpClientName("rss"));

        Assert.That(client.MaxResponseContentBufferSize, Is.EqualTo(NewsFeedServiceCollectionExtensions.MaxResponseBytes));
    }

    [Test]
    public async Task Forced_Refresh_Fetches_Again()
    {
        FakeSource.Next = () => new NewsFeedData("T", "", [Item("a", 1)]);
        using var provider = BuildProvider(feeds => feeds.AddSource<FakeSource>("news"));
        var service = provider.GetRequiredService<INewsFeedService>();

        await service.GetFeedAsync("news", forceRefresh: false, CancellationToken.None);
        var refreshed = await service.GetFeedAsync("news", forceRefresh: true, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(refreshed.IsFromCache, Is.False);
            Assert.That(FakeSource.Calls, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Failure_Returns_Last_Good_Copy_As_Stale()
    {
        FakeSource.Next = () => new NewsFeedData("T", "", [Item("a", 1)]);
        using (var provider = BuildProvider(feeds => feeds.AddSource<FakeSource>("news")))
        {
            await provider.GetRequiredService<INewsFeedService>().GetFeedAsync("news", forceRefresh: false, CancellationToken.None);
        }

        FakeSource.Next = () => throw new NewsFeedSourceException("Endpoint down.");
        using var restarted = BuildProvider(feeds => feeds.AddSource<FakeSource>("news"));
        var result = await restarted.GetRequiredService<INewsFeedService>().GetFeedAsync("news", forceRefresh: false, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.IsStale, Is.True);
            Assert.That(result.IsFromCache, Is.True);
            Assert.That(result.ErrorMessage, Is.EqualTo("Endpoint down."));
            Assert.That(result.Data.Items.Single().Id, Is.EqualTo("a"));
        });
    }

    [Test]
    public async Task Failure_Without_Copy_Returns_Empty_With_Generic_Message()
    {
        FakeSource.Next = () => throw new InvalidOperationException("internal detail");
        using var provider = BuildProvider(feeds => feeds.AddSource<FakeSource>("news"));

        var result = await provider.GetRequiredService<INewsFeedService>().GetFeedAsync("news", forceRefresh: false, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.IsStale, Is.False);
            Assert.That(result.Data.Items, Is.Empty);
            Assert.That(result.Data.Title, Is.EqualTo("news"));
            Assert.That(result.ErrorMessage, Is.EqualTo("The feed could not be loaded."));
        });
    }

    [Test]
    public async Task GetFeedsAsync_Returns_Every_Feed_When_One_Fails()
    {
        using var provider = BuildProvider(feeds => feeds
            .AddSource<FakeSource>("good")
            .AddSource<FailingSource>("bad"));

        FakeSource.Next = () => new NewsFeedData("T", "", [Item("a", 1)]);
        var results = await provider.GetRequiredService<INewsFeedService>().GetFeedsAsync(forceRefresh: false, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(results.Select(result => result.FeedName), Is.EqualTo(new[] { "good", "bad" }));
            Assert.That(results[0].IsSuccess, Is.True);
            Assert.That(results[1].IsSuccess, Is.False);
        });
    }

    [Test]
    public async Task Unknown_Feed_Throws()
    {
        using var provider = BuildProvider(feeds => feeds.AddSource<FakeSource>("news"));

        await Assert.ThrowsAsync<ArgumentException>(() => provider.GetRequiredService<INewsFeedService>().GetFeedAsync("other", false, CancellationToken.None));
    }

    [TestCase("News")]
    [TestCase("has space")]
    [TestCase("")]
    public void Rejects_Invalid_Feed_Names(string name) =>
        Assert.Throws<ArgumentException>(() => BuildProvider(feeds => feeds.AddSource<FakeSource>(name)));

    [Test]
    public void Rejects_Duplicate_Feed_Names() =>
        Assert.Throws<ArgumentException>(() => BuildProvider(feeds => feeds.AddSource<FakeSource>("a").AddRss("a")));

    [Test]
    public void Validation_Requires_GraphQL_Endpoint_And_Token_And_Known_Feeds()
    {
        using var provider = BuildProvider(
            feeds => feeds
                .AddGraphQL("headless", source => Fixtures.FeedItemMapping(source))
                .AddRss("rss-from-config")
                .AddRss("rss-with-url", rss => rss.Url("https://example.com/rss")),
            new()
            {
                ["KenticoLabsNewsFeed:Feeds:headless:EndpointUrl"] = "/relative",
                ["KenticoLabsNewsFeed:Feeds:unknown:DisplayName"] = "Unknown",
                ["KenticoLabsNewsFeed:Feeds:rss-with-url:MaxItems"] = "0",
            });

        var ex = Assert.Throws<OptionsValidationException>(() => _ = provider.GetRequiredService<IOptions<NewsFeedOptions>>().Value);

        Assert.That(ex!.Failures, Is.EquivalentTo(new[]
        {
            "KenticoLabsNewsFeed:Feeds:unknown has no registered feed. Registered feeds: headless, rss-from-config, rss-with-url, xbyk-security, xbyk-releases, community-blog.",
            "KenticoLabsNewsFeed:Feeds:headless:EndpointUrl must be an absolute http or https URL.",
            "KenticoLabsNewsFeed:Feeds:headless:BearerToken is required: the headless channel's API key.",
            "KenticoLabsNewsFeed:Feeds:rss-from-config:EndpointUrl must be an absolute http or https URL.",
            "KenticoLabsNewsFeed:Feeds:rss-with-url: The field MaxItems must be between 1 and 1000.",
        }));
    }

    [TestCase("-1", false)]
    [TestCase("3651", false)]
    [TestCase("0", true)]
    [TestCase("7", true)]
    public void Validation_Checks_FirstVisitNewItemDays(string days, bool valid)
    {
        using var provider = BuildProvider(
            feeds => feeds.AddSource<FakeSource>("custom"),
            new() { ["KenticoLabsNewsFeed:FirstVisitNewItemDays"] = days });

        void Read() => _ = provider.GetRequiredService<IOptions<NewsFeedOptions>>().Value;

        if (valid)
        {
            Assert.DoesNotThrow(Read);
        }
        else
        {
            var ex = Assert.Throws<OptionsValidationException>(Read);
            Assert.That(ex.Failures, Is.EqualTo(new[] { "KenticoLabsNewsFeed: The field FirstVisitNewItemDays must be between 0 and 3650." }));
        }
    }

    [Test]
    public void Kentico_Feeds_Are_Added_By_Default()
    {
        using var provider = BuildDefaultProvider();
        var options = provider.GetRequiredService<IOptions<NewsFeedOptions>>().Value;

        Assert.Multiple(() =>
        {
            Assert.That(provider.GetRequiredService<INewsFeedService>().FeedNames, Is.EqualTo(new[] { "xbyk-security", "xbyk-releases", "community-blog" }));
            Assert.That(options.Feeds["xbyk-security"].DisplayName, Is.EqualTo("Security advisories"));
            Assert.That(options.Feeds["xbyk-releases"].MaxItemsInAll, Is.EqualTo(10));
            Assert.That(options.Feeds["community-blog"].CacheDurationMinutes, Is.EqualTo(60));
        });
    }

    [Test]
    public void Kentico_Feeds_Come_After_Site_Feeds_And_Settings_Override_Single_Values()
    {
        using var provider = BuildDefaultProvider(feeds => feeds.AddSource<FakeSource>("news"), new()
        {
            ["KenticoLabsNewsFeed:Feeds:xbyk-releases:Enabled"] = "false",
            ["KenticoLabsNewsFeed:Feeds:community-blog:DisplayName"] = "Blog",
        });
        var blog = provider.GetRequiredService<IOptions<NewsFeedOptions>>().Value.Feeds["community-blog"];

        Assert.Multiple(() =>
        {
            Assert.That(provider.GetRequiredService<INewsFeedService>().FeedNames, Is.EqualTo(new[] { "news", "xbyk-security", "community-blog" }));
            Assert.That(blog.DisplayName, Is.EqualTo("Blog"));
            Assert.That(blog.CacheDurationMinutes, Is.EqualTo(60), "keeps the other defaults");
        });
    }

    [Test]
    public async Task Site_Feed_Replaces_Kentico_Feed_With_The_Same_Name()
    {
        FakeSource.Next = () => new NewsFeedData("Own blog", "", [Item("a", 1)]);
        using var provider = BuildDefaultProvider(feeds => feeds.AddSource<FakeSource>("community-blog"));
        var service = provider.GetRequiredService<INewsFeedService>();

        var result = await service.GetFeedAsync("community-blog", forceRefresh: false, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(service.FeedNames, Is.EqualTo(new[] { "community-blog", "xbyk-security", "xbyk-releases" }));
            Assert.That(result.Data.Title, Is.EqualTo("Own blog"), "does not take the Kentico feed's settings");
        });
    }

    [Test]
    public async Task Disabled_Feed_Is_Not_Fetched_And_Needs_No_Settings()
    {
        using var provider = BuildProvider(
            feeds => feeds.AddGraphQL("headless", source => Fixtures.FeedItemMapping(source)).AddSource<FakeSource>("news"),
            new() { ["KenticoLabsNewsFeed:Feeds:headless:Enabled"] = "false" });
        var service = provider.GetRequiredService<INewsFeedService>();

        Assert.That(service.FeedNames, Is.EqualTo(new[] { "news" }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetFeedAsync("headless", false, CancellationToken.None));
    }

    [Test]
    public void Validation_Fails_When_Every_Feed_Is_Disabled()
    {
        using var provider = BuildProvider(_ => { });

        var ex = Assert.Throws<OptionsValidationException>(() => _ = provider.GetRequiredService<IOptions<NewsFeedOptions>>().Value);

        Assert.That(ex!.Failures.Single(), Does.StartWith("Every news feed is disabled."));
    }

    [Test]
    public void Validation_Passes_For_Complete_Settings()
    {
        using var provider = BuildProvider(
            feeds => feeds.AddGraphQL("headless", source => Fixtures.FeedItemMapping(source)).AddSource<FakeSource>("custom"),
            new()
            {
                ["KenticoLabsNewsFeed:Feeds:headless:EndpointUrl"] = "https://cms.example.com/graphql/x",
                ["KenticoLabsNewsFeed:Feeds:headless:BearerToken"] = "t",
            });

        Assert.DoesNotThrow(() => _ = provider.GetRequiredService<IOptions<NewsFeedOptions>>().Value);
    }

    private sealed class FakeSource : INewsFeedSource
    {
        public static Func<NewsFeedData> Next { get; set; } = () => NewsFeedData.Empty("T");

        public static int Calls { get; private set; }

        public static void Reset() => Calls = 0;

        public Task<NewsFeedData> FetchAsync(NewsFeedSourceContext context, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Next());
        }
    }

    private sealed class FailingSource : INewsFeedSource
    {
        public Task<NewsFeedData> FetchAsync(NewsFeedSourceContext context, CancellationToken cancellationToken) =>
            throw new NewsFeedSourceException("down");
    }
}
