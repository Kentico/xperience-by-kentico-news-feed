using System.Net;
using System.Reflection;
using System.Text;

using Kentico.Xperience.Labs.NewsFeed.GraphQL;

namespace Kentico.Xperience.Labs.NewsFeed.Tests;

internal static class Fixtures
{
    public static Assembly Assembly => typeof(Fixtures).Assembly;

    public const string SchemaResource = "Fixtures.dancinggoat.graphql";

    public static Stream Open(string name) =>
        Assembly.GetManifestResourceStream($"Fixtures.{name}") ?? throw new InvalidOperationException($"Fixture '{name}' not found.");

    public static string Read(string name)
    {
        using var reader = new StreamReader(Open(name));
        return reader.ReadToEnd();
    }

    /// <summary>
    /// The sample's FeedItem mapping, as DancingGoat registers it.
    /// </summary>
    public static GraphQLFeedSourceBuilder FeedItemMapping(GraphQLFeedSourceBuilder source) =>
        source
            .Schema(Assembly, SchemaResource)
            .Root("dancingGoatFeedItemCollection", args => args.Take(50).Sort("feedItemPublishedDate", descending: true))
            .Item("DancingGoatFeedItem", item => item
                .Heading("feedItemTitle")
                .DescriptionHtml("feedItemSummaryHTML")
                .PublishedAt("feedItemPublishedDate")
                .CtaLabel("feedItemCTALabel")
                .CtaUrl("feedItemCTAURL", "feedItemCTAPage._system.url")
                .Tags("feedItemTags")
                .Image("feedItemImage.imageFile"));

    public static GraphQLSourceDefinition Build(Action<GraphQLFeedSourceBuilder> configure, string feedName = "test")
    {
        var builder = new GraphQLFeedSourceBuilder();
        configure(builder);
        return builder.Build(feedName);
    }

    public static CompiledGraphQLFeed Compile(Action<GraphQLFeedSourceBuilder> configure, string feedName = "test")
    {
        var definition = Build(configure, feedName);
        return GraphQLFeedCompiler.Compile(definition, SchemaModel.Parse(definition.LoadSchema()), feedName);
    }
}

/// <summary>
/// Returns queued responses and records requests.
/// </summary>
internal sealed class StubHttpHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> responses = new();

    public List<(HttpRequestMessage Request, string? Body)> Requests { get; } = [];

    public StubHttpHandler Respond(HttpStatusCode status, string body, string mediaType = "application/json")
    {
        responses.Enqueue(_ => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) });
        return this;
    }

    public StubHttpHandler Throw(Exception exception)
    {
        responses.Enqueue(_ => throw exception);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string? body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request, body));

        if (responses.Count == 0)
        {
            throw new InvalidOperationException("No response queued.");
        }

        return responses.Dequeue()(request);
    }
}
