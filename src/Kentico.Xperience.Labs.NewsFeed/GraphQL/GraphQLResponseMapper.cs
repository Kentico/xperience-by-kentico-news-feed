using System.Globalization;
using System.Text.Json;

using Kentico.Xperience.Labs.NewsFeed.Services;

namespace Kentico.Xperience.Labs.NewsFeed.GraphQL;

/// <summary>
/// Reads a GraphQL response with the compiled mapping. Missing or null values map to empty;
/// items of unmapped types are skipped.
/// </summary>
internal static class GraphQLResponseMapper
{
    public static NewsFeedData Map(JsonElement data, CompiledGraphQLFeed feed, Uri endpoint)
    {
        string title = feed.Title is null ? string.Empty : First(data, [feed.Title]) ?? string.Empty;
        string description = feed.Description is null ? string.Empty : First(data, [feed.Description]) ?? string.Empty;
        var items = new List<NewsFeedItemData>();

        foreach (var element in Walk(data, feed.ItemSteps, 0))
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            string? typeName = element.TryGetProperty("__typename", out var typeElement) ? typeElement.GetString() : null;
            var mapping = feed.Items.FirstOrDefault(item => typeName is null || item.MatchTypes.Contains(typeName));
            if (mapping is not null)
            {
                items.Add(MapItem(element, mapping, endpoint));
            }
        }

        return new NewsFeedData(title, description, items);
    }

    private static NewsFeedItemData MapItem(JsonElement element, CompiledItemMapping mapping, Uri endpoint)
    {
        string? Value(GraphQLItemValue value) =>
            mapping.Values.TryGetValue(value, out var paths) ? First(element, paths) : null;

        var publishedAt = ParseDate(Value(GraphQLItemValue.PublishedAt)) ?? ParseDate(First(element, [mapping.FirstPublished]));
        // Page URLs are relative to the site; the sanitizer keeps only absolute ones
        string? ctaUrl = ResolveUrl(Value(GraphQLItemValue.CtaUrl), endpoint);
        string? ctaLabel = ctaUrl is null ? null : Value(GraphQLItemValue.CtaLabel) ?? mapping.DefaultCtaLabel;
        var tags = mapping.Values.TryGetValue(GraphQLItemValue.Tags, out var tagPaths)
            ? tagPaths.SelectMany(path => All(element, path)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : [];

        return new NewsFeedItemData(
            First(element, [mapping.Id]) ?? string.Empty,
            Value(GraphQLItemValue.Heading)?.Trim() ?? string.Empty,
            Value(GraphQLItemValue.DescriptionHtml) ?? string.Empty,
            publishedAt)
        {
            CtaLabel = ctaLabel,
            CtaUrl = ctaUrl,
            Tags = tags,
            ImageUrl = ResolveUrl(Value(GraphQLItemValue.Image), endpoint),
        };
    }

    private static string? ResolveUrl(string? value, Uri endpoint)
    {
        // Scheme check, not UriKind.Absolute alone: on Linux "/path" parses as an absolute file URI
        if (value is null || IsHttpUrl(value))
        {
            return value;
        }

        return Uri.TryCreate(new Uri(endpoint.GetLeftPart(UriPartial.Authority)), value, out var resolved)
            ? resolved.AbsoluteUri
            : null;
    }

    private static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static DateTimeOffset? ParseDate(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? date.ToUniversalTime()
            : null;

    private static string? First(JsonElement element, IReadOnlyList<ValuePath> paths) =>
        paths.SelectMany(path => All(element, path)).FirstOrDefault();

    private static IEnumerable<string> All(JsonElement element, ValuePath path) =>
        Walk(element, path.Steps, 0)
            .Select(leaf => ToText(leaf, path.Leaf))
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .Select(text => text!);

    private static IEnumerable<JsonElement> Walk(JsonElement element, IReadOnlyList<JsonStep> steps, int index)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
            {
                foreach (var result in Walk(child, steps, index))
                {
                    yield return result;
                }
            }

            yield break;
        }

        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            yield break;
        }

        if (index == steps.Count)
        {
            yield return element;
            yield break;
        }

        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(steps[index].Key, out var value))
        {
            yield break;
        }

        if (steps[index].UnwrapItems && (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("items", out value)))
        {
            yield break;
        }

        foreach (var result in Walk(value, steps, index + 1))
        {
            yield return result;
        }
    }

    private static string? ToText(JsonElement element, LeafKind leaf) => leaf switch
    {
        LeafKind.Tag => Property(element, "title") ?? Property(element, "name"),
        LeafKind.Asset => Property(element, "path"),
        LeafKind.WebPage => Property(element, "url"),
        LeafKind.Scalar => Scalar(element),
        _ => null,
    };

    private static string? Property(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? Scalar(value) : null;

    private static string? Scalar(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => element.GetRawText(),
        JsonValueKind.Undefined or JsonValueKind.Object or JsonValueKind.Array or JsonValueKind.Null => null,
        _ => null,
    };
}
