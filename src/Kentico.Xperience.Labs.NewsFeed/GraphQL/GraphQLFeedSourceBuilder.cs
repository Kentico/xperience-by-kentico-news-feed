using System.Reflection;

using Kentico.Xperience.Labs.NewsFeed.Services;

namespace Kentico.Xperience.Labs.NewsFeed.GraphQL;

/// <summary>
/// Maps a headless channel's GraphQL schema to feed items. The library builds the query from this mapping and
/// checks every name against the schema on first use.
/// </summary>
public sealed class GraphQLFeedSourceBuilder
{
    private readonly List<GraphQLItemDefinition> items = [];
    private Func<string>? schemaLoader;
    private string? schemaDescription;
    private string? rootField;
    private IReadOnlyList<GraphQLArgumentDefinition> rootArguments = [];
    private GraphQLFeedDefinition feed = new(null, null, null, []);

    internal GraphQLFeedSourceBuilder()
    {
    }

    /// <summary>
    /// The schema (SDL) exported from the headless channel, embedded in <paramref name="assembly"/>.
    /// </summary>
    /// <param name="assembly">Assembly that embeds the schema file.</param>
    /// <param name="resourceName">The embedded resource's logical name, for example <c>NewsFeed.product-news.graphql</c>.</param>
    public GraphQLFeedSourceBuilder Schema(Assembly assembly, string resourceName)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceName);

        schemaDescription = $"embedded resource '{resourceName}' in {assembly.GetName().Name}";
        schemaLoader = () =>
        {
            using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new NewsFeedMappingException(
                    $"Schema resource '{resourceName}' was not found in {assembly.GetName().Name}. Embedded resources: " +
                    string.Join(", ", assembly.GetManifestResourceNames()) + ".");
            using var reader = new StreamReader(stream);

            return reader.ReadToEnd();
        };

        return this;
    }

    /// <summary>
    /// The schema (SDL) as text.
    /// </summary>
    public GraphQLFeedSourceBuilder SchemaText(string schema)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);

        schemaDescription = "schema text";
        schemaLoader = () => schema;

        return this;
    }

    /// <summary>
    /// The root query field: a single headless item (for example <c>acmeFeed</c>) or a collection
    /// (for example <c>acmeNewsCollection</c>).
    /// </summary>
    public GraphQLFeedSourceBuilder Root(string field, Action<GraphQLArgumentsBuilder>? arguments = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);

        rootField = field;
        rootArguments = GraphQLArgumentsBuilder.Build(arguments);

        return this;
    }

    /// <summary>
    /// Feed title, description, and the path from a single-item root to the items. A collection root needs none of these.
    /// </summary>
    public GraphQLFeedSourceBuilder Feed(Action<GraphQLFeedBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        var builder = new GraphQLFeedBuilder();
        configure(builder);
        feed = builder.Build();

        return this;
    }

    /// <summary>
    /// Maps items of one type. For a union or an interface, map each type you want; items of other types are skipped.
    /// Mapping an interface uses only its fields.
    /// </summary>
    public GraphQLFeedSourceBuilder Item(string typeName, Action<GraphQLItemBuilder> configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(typeName);
        ArgumentNullException.ThrowIfNull(configure);

        var builder = new GraphQLItemBuilder();
        configure(builder);
        items.Add(builder.Build(typeName));

        return this;
    }

    internal GraphQLSourceDefinition Build(string feedName)
    {
        if (schemaLoader is null)
        {
            throw new InvalidOperationException($"News feed '{feedName}': call Schema() with the exported schema file.");
        }

        if (rootField is null)
        {
            throw new InvalidOperationException($"News feed '{feedName}': call Root() with the root query field.");
        }

        if (items.Count == 0)
        {
            throw new InvalidOperationException($"News feed '{feedName}': map at least one item type with Item().");
        }

        return new GraphQLSourceDefinition(schemaLoader, schemaDescription!, rootField, rootArguments, feed, [.. items]);
    }
}

public sealed class GraphQLArgumentsBuilder
{
    private readonly List<GraphQLArgumentDefinition> arguments = [];
    private Dictionary<string, object>? sort;

    internal GraphQLArgumentsBuilder()
    {
    }

    /// <summary>
    /// A fixed argument value. Objects are sent as JSON and checked against the argument's input type.
    /// </summary>
    public GraphQLArgumentsBuilder Value(string name, object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        arguments.Add(new GraphQLArgumentDefinition(name, value, null));

        return this;
    }

    /// <summary>
    /// An argument read from the feed's settings when the feed is fetched, for example
    /// <c>Variable("id", settings => settings.FeedItemId)</c>.
    /// </summary>
    public GraphQLArgumentsBuilder Variable(string name, Func<NewsFeedSettings, object?> value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(value);
        arguments.Add(new GraphQLArgumentDefinition(name, null, value));

        return this;
    }

    public GraphQLArgumentsBuilder Take(int take) => Value("take", take);

    public GraphQLArgumentsBuilder Skip(int skip) => Value("skip", skip);

    public GraphQLArgumentsBuilder Language(string languageName) => Value("languageName", languageName);

    /// <summary>
    /// A filter object for the <c>where</c> argument, for example <c>new { isPublic = new { eq = true } }</c>.
    /// </summary>
    public GraphQLArgumentsBuilder Where(object filter) => Value("where", filter);

    /// <summary>
    /// Sorts by a field. A dotted path reaches nested sorters, for example <c>_system.firstPublished</c>.
    /// Call again to add more sort fields.
    /// </summary>
    public GraphQLArgumentsBuilder Sort(string field, bool descending = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);

        if (sort is null)
        {
            sort = new Dictionary<string, object>(StringComparer.Ordinal);
            arguments.Add(new GraphQLArgumentDefinition("sort", sort, null));
        }

        string[] steps = field.Split('.');
        var level = sort;
        foreach (string step in steps[..^1])
        {
            if (!level.TryGetValue(step, out object? next) || next is not Dictionary<string, object> nested)
            {
                nested = new Dictionary<string, object>(StringComparer.Ordinal);
                level[step] = nested;
            }

            level = nested;
        }

        level[steps[^1]] = descending ? "DESC" : "ASC";

        return this;
    }

    internal static IReadOnlyList<GraphQLArgumentDefinition> Build(Action<GraphQLArgumentsBuilder>? configure)
    {
        if (configure is null)
        {
            return [];
        }

        var builder = new GraphQLArgumentsBuilder();
        configure(builder);

        return [.. builder.arguments];
    }
}

public sealed class GraphQLFeedBuilder
{
    private string? title;
    private string? description;
    private string? itemsPath;
    private IReadOnlyList<GraphQLArgumentDefinition> itemsArguments = [];

    internal GraphQLFeedBuilder()
    {
    }

    /// <summary>
    /// Field of the root item that holds the feed title.
    /// </summary>
    public GraphQLFeedBuilder Title(string path)
    {
        title = path;
        return this;
    }

    /// <summary>
    /// Field of the root item that holds the feed description.
    /// </summary>
    public GraphQLFeedBuilder Description(string path)
    {
        description = path;
        return this;
    }

    /// <summary>
    /// Path from the root item to the items, through objects and collections (<c>a.b</c>).
    /// <paramref name="arguments"/> apply to the last field of the path.
    /// </summary>
    public GraphQLFeedBuilder Items(string path, Action<GraphQLArgumentsBuilder>? arguments = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        itemsPath = path;
        itemsArguments = GraphQLArgumentsBuilder.Build(arguments);

        return this;
    }

    internal GraphQLFeedDefinition Build() => new(title, description, itemsPath, itemsArguments);
}

public sealed class GraphQLItemBuilder
{
    private readonly Dictionary<GraphQLItemValue, string[]> paths = [];
    private string defaultCtaLabel = "Read more";

    internal GraphQLItemBuilder()
    {
    }

    public GraphQLItemBuilder Heading(string path) => Set(GraphQLItemValue.Heading, path);

    public GraphQLItemBuilder DescriptionHtml(string path) => Set(GraphQLItemValue.DescriptionHtml, path);

    /// <summary>
    /// Publish date. When not mapped or empty, <c>_system.firstPublished</c> is used.
    /// </summary>
    public GraphQLItemBuilder PublishedAt(string path) => Set(GraphQLItemValue.PublishedAt, path);

    /// <summary>
    /// Call to action label; the first path with a value wins.
    /// </summary>
    public GraphQLItemBuilder CtaLabel(params string[] paths) => Set(GraphQLItemValue.CtaLabel, paths);

    /// <summary>
    /// Call to action URL; the first path with a value wins, for example
    /// <c>CtaUrl("ctaUrl", "ctaPage._system.url")</c>.
    /// </summary>
    public GraphQLItemBuilder CtaUrl(params string[] paths) => Set(GraphQLItemValue.CtaUrl, paths);

    public GraphQLItemBuilder Cta(string? label, string url)
    {
        if (label is not null)
        {
            CtaLabel(label);
        }

        return CtaUrl(url);
    }

    /// <summary>
    /// Label used when an item has a call to action URL but no label. Default: "Read more".
    /// </summary>
    public GraphQLItemBuilder CtaDefaultLabel(string label)
    {
        defaultCtaLabel = label;
        return this;
    }

    /// <summary>
    /// Tags: taxonomy fields (<c>[_Tag!]</c>, title then name) or text fields.
    /// </summary>
    public GraphQLItemBuilder Tags(string path) => Set(GraphQLItemValue.Tags, path);

    /// <summary>
    /// Image: an asset field (<c>_ContentItemAsset</c>, for example <c>image.imageFile</c>) or a URL; the first path with a value wins.
    /// A relative asset path is resolved against the endpoint's origin.
    /// </summary>
    public GraphQLItemBuilder Image(params string[] paths) => Set(GraphQLItemValue.Image, paths);

    private GraphQLItemBuilder Set(GraphQLItemValue value, params string[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Length == 0 || values.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Paths must not be empty.", nameof(values));
        }

        paths[value] = values;
        return this;
    }

    internal GraphQLItemDefinition Build(string typeName) => new(typeName, paths, defaultCtaLabel);
}

internal enum GraphQLItemValue
{
    Heading,
    DescriptionHtml,
    PublishedAt,
    CtaLabel,
    CtaUrl,
    Tags,
    Image,
}

internal sealed record GraphQLArgumentDefinition(string Name, object? Literal, Func<NewsFeedSettings, object?>? FromSettings);

internal sealed record GraphQLFeedDefinition(
    string? Title,
    string? Description,
    string? ItemsPath,
    IReadOnlyList<GraphQLArgumentDefinition> ItemsArguments);

internal sealed record GraphQLItemDefinition(
    string TypeName,
    IReadOnlyDictionary<GraphQLItemValue, string[]> Paths,
    string DefaultCtaLabel);

internal sealed record GraphQLSourceDefinition(
    Func<string> LoadSchema,
    string SchemaDescription,
    string RootField,
    IReadOnlyList<GraphQLArgumentDefinition> RootArguments,
    GraphQLFeedDefinition Feed,
    IReadOnlyList<GraphQLItemDefinition> Items);
