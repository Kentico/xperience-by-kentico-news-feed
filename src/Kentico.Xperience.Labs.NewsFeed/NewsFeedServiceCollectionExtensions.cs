using Kentico.Xperience.Labs.NewsFeed.Services;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Kentico.Xperience.Labs.NewsFeed;

public static class NewsFeedServiceCollectionExtensions
{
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
            services.AddHttpClient(NewsFeedService.HttpClientName(registration.Name)).AddStandardResilienceHandler();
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
