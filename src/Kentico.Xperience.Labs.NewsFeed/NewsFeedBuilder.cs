using System.Text.RegularExpressions;

using Kentico.Xperience.Labs.NewsFeed.GraphQL;
using Kentico.Xperience.Labs.NewsFeed.Rss;
using Kentico.Xperience.Labs.NewsFeed.Services;

using Microsoft.Extensions.DependencyInjection;

namespace Kentico.Xperience.Labs.NewsFeed;

/// <summary>
/// Registers feeds. Each feed has a name (lowercase letters, digits, and hyphens) that keys its settings in
/// <c>KenticoLabsNewsFeed:Feeds</c> and its last good copy on disk.
/// </summary>
public sealed partial class NewsFeedBuilder
{
    private readonly List<NewsFeedRegistration> registrations = [];

    internal NewsFeedBuilder()
    {
    }

    internal IReadOnlyList<NewsFeedRegistration> Registrations => registrations;

    /// <summary>
    /// A feed read from a headless channel's GraphQL endpoint (settings: <c>EndpointUrl</c>, <c>BearerToken</c>).
    /// </summary>
    public NewsFeedBuilder AddGraphQL(string name, Action<GraphQLFeedSourceBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ValidateName(name);

        var builder = new GraphQLFeedSourceBuilder();
        configure(builder);
        var definition = builder.Build(name);

        return Add(new NewsFeedRegistration(name, NewsFeedSourceKind.GraphQL, HasOwnUrl: false, _ => new GraphQLFeedSource(definition, name)));
    }

    /// <summary>
    /// An RSS 2.0 or Atom feed.
    /// </summary>
    public NewsFeedBuilder AddRss(string name, Action<RssFeedSourceBuilder>? configure = null)
    {
        ValidateName(name);

        var builder = new RssFeedSourceBuilder();
        configure?.Invoke(builder);
        var source = builder.Build();

        return Add(new NewsFeedRegistration(name, NewsFeedSourceKind.Rss, builder.FeedUrl is not null, _ => source));
    }

    /// <summary>
    /// A feed from a custom source. <typeparamref name="TSource"/> is created once, with its dependencies from the container.
    /// </summary>
    public NewsFeedBuilder AddSource<TSource>(string name)
        where TSource : class, INewsFeedSource
    {
        ValidateName(name);

        return Add(new NewsFeedRegistration(name, NewsFeedSourceKind.Custom, HasOwnUrl: false, ActivatorUtilities.GetServiceOrCreateInstance<TSource>));
    }

    /// <summary>
    /// Adds Kentico's feeds after the site's own, except names the site already uses. Returns the feeds added.
    /// </summary>
    internal IReadOnlyList<KenticoFeed> AddKenticoFeeds()
    {
        var added = KenticoFeeds.All.Where(feed => !registrations.Exists(existing => existing.Name == feed.Name)).ToList();
        foreach (var feed in added)
        {
            AddRss(feed.Name, rss => rss.Url(feed.Url));
        }

        return added;
    }

    private NewsFeedBuilder Add(NewsFeedRegistration registration)
    {
        if (registrations.Exists(existing => existing.Name == registration.Name))
        {
            throw new ArgumentException($"A news feed named '{registration.Name}' is already registered.", nameof(registration));
        }

        registrations.Add(registration);
        return this;
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrEmpty(name) || !FeedName().IsMatch(name))
        {
            throw new ArgumentException($"News feed name '{name}' must contain only lowercase letters, digits, and hyphens.", nameof(name));
        }
    }

    [GeneratedRegex("^[a-z0-9-]+$")]
    private static partial Regex FeedName();
}

internal enum NewsFeedSourceKind
{
    GraphQL,
    Rss,
    Custom,
}

internal sealed record NewsFeedRegistration(
    string Name,
    NewsFeedSourceKind Kind,
    bool HasOwnUrl,
    Func<IServiceProvider, INewsFeedSource> CreateSource);

internal sealed class NewsFeedRegistrations(IReadOnlyList<NewsFeedRegistration> registrations)
{
    public IReadOnlyList<NewsFeedRegistration> All { get; } = registrations;
}
