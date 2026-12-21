using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Kentico.Xperience.Labs.NewsFeed.Services;

namespace Kentico.Xperience.Labs.NewsFeed.GraphQL;

/// <summary>
/// Reads a feed from a headless channel's GraphQL endpoint with a mapping checked against the exported schema.
/// </summary>
internal sealed class GraphQLFeedSource : INewsFeedSource
{
    private const int MaxErrors = 3;

    private readonly Lazy<CompiledGraphQLFeed> compiled;

    public GraphQLFeedSource(GraphQLSourceDefinition definition, string feedName) =>
        compiled = new Lazy<CompiledGraphQLFeed>(() =>
            GraphQLFeedCompiler.Compile(definition, SchemaModel.Parse(definition.LoadSchema()), feedName));

    /// <summary>
    /// The query this feed sends. Builds and checks the mapping on first use.
    /// </summary>
    internal CompiledGraphQLFeed Compiled => compiled.Value;

    public async Task<NewsFeedData> FetchAsync(NewsFeedSourceContext context, CancellationToken cancellationToken)
    {
        var feed = Compiled;
        var endpoint = new Uri(context.Settings.EndpointUrl!, UriKind.Absolute);
        var variables = feed.Variables.ToDictionary(
            variable => variable.Name,
            variable => variable.Argument.FromSettings is null
                ? variable.Argument.Literal
                : variable.Argument.FromSettings(context.Settings));

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(new { query = feed.Query, variables }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.Settings.BearerToken);

        using var response = await context.HttpClient.SendAsync(request, cancellationToken);
        string body = await response.Content.ReadAsStringAsync(cancellationToken);

        JsonDocument? document = null;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException) when (!response.IsSuccessStatusCode)
        {
            // Reported below with the status code
        }
        catch (JsonException ex)
        {
            throw new NewsFeedSourceException("The GraphQL endpoint did not return JSON.", ex);
        }

        using (document)
        {
            string? errors = document is null ? null : ReadErrors(document.RootElement);

            if (!response.IsSuccessStatusCode)
            {
                throw new NewsFeedSourceException(
                    $"The GraphQL endpoint returned {(int)response.StatusCode} {response.ReasonPhrase}.{(errors is null ? string.Empty : " " + errors)}");
            }

            if (errors is not null)
            {
                throw new NewsFeedSourceException(errors);
            }

            if (!document!.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
            {
                throw new NewsFeedSourceException("The GraphQL response has no data.");
            }

            return GraphQLResponseMapper.Map(data, feed, endpoint);
        }
    }

    private static string? ReadErrors(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("errors", out var errors)
            || errors.ValueKind != JsonValueKind.Array
            || errors.GetArrayLength() == 0)
        {
            return null;
        }

        var messages = errors.EnumerateArray()
            .Select(error => error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var message)
                ? message.GetString()
                : null)
            .Where(message => !string.IsNullOrWhiteSpace(message))
            .Take(MaxErrors);

        return $"The GraphQL endpoint returned errors: {string.Join(" ", messages)}";
    }
}
