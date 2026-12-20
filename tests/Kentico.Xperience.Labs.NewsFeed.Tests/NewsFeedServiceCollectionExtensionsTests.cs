using Kentico.Xperience.Labs.NewsFeed.Services;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Kentico.Xperience.Labs.NewsFeed.Tests;

public class NewsFeedServiceCollectionExtensionsTests
{
    private static readonly Dictionary<string, string?> validSettings = new()
    {
        [$"{NewsFeedOptions.SectionName}:EndpointUrl"] = "https://localhost/graphql/channel",
        [$"{NewsFeedOptions.SectionName}:FeedItemId"] = "126c371f-0f79-40dd-85ee-5db6f3dd5212",
        [$"{NewsFeedOptions.SectionName}:BearerToken"] = "token",
        [$"{NewsFeedOptions.SectionName}:CacheDurationMinutes"] = "10",
    };

    [Test]
    public void AddNewsFeed_Returns_Same_ServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddNewsFeed<FakeNewsFeedService>(BuildConfiguration(validSettings));

        Assert.That(result, Is.SameAs(services));
    }

    [Test]
    public void AddNewsFeed_Registers_NewsFeedService()
    {
        using var provider = BuildProvider(validSettings);

        Assert.That(provider.GetRequiredService<INewsFeedService>(), Is.TypeOf<FakeNewsFeedService>());
    }

    [Test]
    public void AddNewsFeed_Binds_Options_From_Root_Section()
    {
        using var provider = BuildProvider(validSettings);

        var options = provider.GetRequiredService<IOptions<NewsFeedOptions>>().Value;

        Assert.Multiple(() =>
        {
            Assert.That(options.EndpointUrl, Is.EqualTo("https://localhost/graphql/channel"));
            Assert.That(options.FeedItemId, Is.EqualTo("126c371f-0f79-40dd-85ee-5db6f3dd5212"));
            Assert.That(options.BearerToken, Is.EqualTo("token"));
            Assert.That(options.CacheDurationMinutes, Is.EqualTo(10));
        });
    }

    [Test]
    public void AddNewsFeed_Rejects_Missing_Required_Settings()
    {
        using var provider = BuildProvider([]);

        Assert.Throws<OptionsValidationException>(() => _ = provider.GetRequiredService<IOptions<NewsFeedOptions>>().Value);
    }

    [Test]
    public void AddNewsFeed_Rejects_Relative_EndpointUrl()
    {
        var settings = new Dictionary<string, string?>(validSettings)
        {
            [$"{NewsFeedOptions.SectionName}:EndpointUrl"] = "/graphql/channel",
        };
        using var provider = BuildProvider(settings);

        Assert.Throws<OptionsValidationException>(() => _ = provider.GetRequiredService<IOptions<NewsFeedOptions>>().Value);
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

    private static ServiceProvider BuildProvider(Dictionary<string, string?> settings) =>
        new ServiceCollection()
            .AddNewsFeed<FakeNewsFeedService>(BuildConfiguration(settings))
            .BuildServiceProvider();

    private sealed class FakeNewsFeedService : INewsFeedService
    {
        public Task<NewsFeedFetchResult> GetFeedAsync(bool forceRefresh, CancellationToken cancellationToken) =>
            Task.FromResult(new NewsFeedFetchResult(
                new NewsFeedData(string.Empty, string.Empty, [], DateTimeOffset.UtcNow),
                IsSuccess: true,
                IsFromCache: false,
                ErrorMessage: null));
    }
}
