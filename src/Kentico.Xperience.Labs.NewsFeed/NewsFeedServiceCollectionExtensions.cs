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
    /// Registers the News Feed services and the feeds <paramref name="configure"/> adds. Settings come from the
    /// <see cref="NewsFeedOptions.SectionName"/> configuration section and are validated on start.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddNewsFeed(builder.Configuration, feeds => feeds
    ///     .AddGraphQL("news", source => source
    ///         .Schema(typeof(Program).Assembly, "NewsFeed.news.graphql")
    ///         .Root("acmeNewsCollection", args => args.Take(50))
    ///         .Item("AcmeNews", item => item.Heading("newsTitle").DescriptionHtml("newsBody")))
    ///     .AddRss("security", rss => rss.Url("https://docs.kentico.com/feeds/xbyk-security.xml")));
    /// </code>
    /// </example>
    public static IServiceCollection AddNewsFeed(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<NewsFeedBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(configure);

        var builder = new NewsFeedBuilder();
        configure(builder);

        services.AddMemoryCache();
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
            .Bind(configuration.GetSection(NewsFeedOptions.SectionName))
            .ValidateOnStart();

        services.AddSingleton<LastGoodCopyStore>();
        services.AddSingleton<INewsFeedService, NewsFeedService>();

        return services;
    }
}
