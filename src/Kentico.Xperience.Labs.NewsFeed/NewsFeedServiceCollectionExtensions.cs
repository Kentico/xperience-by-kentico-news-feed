using Kentico.Xperience.Labs.NewsFeed.Services;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Kentico.Xperience.Labs.NewsFeed;

public static class NewsFeedServiceCollectionExtensions
{
    /// <summary>
    /// Largest feed response read, in bytes (10 MB). A larger response fails the fetch.
    /// </summary>
    public const long MaxResponseBytes = 10 * 1024 * 1024;

    /// <summary>
    /// Registers the News Feed services, the feeds <paramref name="configure"/> adds, and Kentico's public RSS feeds
    /// (<c>xbyk-security</c>, <c>xbyk-releases</c>, <c>community-blog</c>). Settings come from the
    /// <see cref="NewsFeedOptions.SectionName"/> configuration section and are validated on start.
    /// </summary>
    /// <remarks>
    /// Set <c>Enabled</c> to <c>false</c> in a feed's settings to turn it off. A feed added with the name of a
    /// Kentico feed replaces it.
    /// </remarks>
    /// <example>
    /// <code>
    /// builder.Services.AddNewsFeed(builder.Configuration, feeds => feeds
    ///     .AddGraphQL("news", source => source
    ///         .Schema(typeof(Program).Assembly, "NewsFeed.news.graphql")
    ///         .Root("acmeNewsCollection", args => args.Take(50))
    ///         .Item("AcmeNews", item => item.Heading("newsTitle").DescriptionHtml("newsBody")))
    ///     .AddRss("blog", rss => rss.Url("https://www.example.com/blog/rss")));
    /// </code>
    /// </example>
    public static IServiceCollection AddNewsFeed(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<NewsFeedBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var builder = new NewsFeedBuilder();
        configure?.Invoke(builder);
        var kenticoFeeds = builder.AddKenticoFeeds();

        services.TryAddSingleton(TimeProvider.System);

        foreach (var registration in builder.Registrations)
        {
            services.AddHttpClient(NewsFeedService.HttpClientName(registration.Name))
                // Feeds are often public and untrusted: a huge response fails the fetch instead of filling memory
                .ConfigureHttpClient(client => client.MaxResponseContentBufferSize = MaxResponseBytes)
                .AddStandardResilienceHandler();
        }

        services.AddSingleton(new NewsFeedRegistrations(builder.Registrations));
        services.AddSingleton<IValidateOptions<NewsFeedOptions>, NewsFeedOptionsValidator>();
        services
            .AddOptions<NewsFeedOptions>()
            // Before Bind, so the site's settings override single values
            .Configure(options =>
            {
                foreach (var feed in kenticoFeeds)
                {
                    options.Feeds[feed.Name] = feed.CreateDefaultSettings();
                }
            })
            .Bind(configuration.GetSection(NewsFeedOptions.SectionName))
            .ValidateOnStart();

        services.AddSingleton<LastGoodCopyStore>();
        services.AddSingleton<INewsFeedService, NewsFeedService>();

        return services;
    }
}
