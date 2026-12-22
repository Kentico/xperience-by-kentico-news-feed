using System.Text;
using System.Text.Json;

using Kentico.Xperience.Labs.NewsFeed.Services;

namespace Kentico.Xperience.Labs.NewsFeed.GraphQL;

/// <param name="Key">Property name in the response.</param>
/// <param name="UnwrapItems">The field returns a <c>…Collection</c>; its values are under <c>items</c>.</param>
internal sealed record JsonStep(string Key, bool UnwrapItems);

internal enum LeafKind
{
    Scalar,
    Tag,
    Asset,
    WebPage,
}

internal sealed record ValuePath(string Path, IReadOnlyList<JsonStep> Steps, LeafKind Leaf);

internal sealed record CompiledItemMapping(
    string TypeName,
    IReadOnlySet<string> MatchTypes,
    IReadOnlyDictionary<GraphQLItemValue, IReadOnlyList<ValuePath>> Values,
    ValuePath Id,
    ValuePath FirstPublished,
    string DefaultCtaLabel);

internal sealed record CompiledVariable(string Name, string Type, GraphQLArgumentDefinition Argument);

/// <param name="Query">The query, built once per feed.</param>
/// <param name="Variables">Every argument value, sent as a typed variable.</param>
/// <param name="ItemSteps">Path from <c>data</c> to the items.</param>
/// <param name="Title">Feed title, for a single-item root.</param>
/// <param name="Description">Feed description, for a single-item root.</param>
/// <param name="Items">Item mappings, object types first.</param>
internal sealed record CompiledGraphQLFeed(
    string Query,
    IReadOnlyList<CompiledVariable> Variables,
    IReadOnlyList<JsonStep> ItemSteps,
    ValuePath? Title,
    ValuePath? Description,
    IReadOnlyList<CompiledItemMapping> Items);

/// <summary>
/// Checks a feed's mapping against its schema and builds the query. Runs once per feed, on first use.
/// </summary>
internal sealed class GraphQLFeedCompiler
{
    private const int MaxSuggestions = 3;

    private readonly SchemaModel schema;
    private readonly string feedName;
    private readonly List<CompiledVariable> variables = [];

    private GraphQLFeedCompiler(SchemaModel schema, string feedName)
    {
        this.schema = schema;
        this.feedName = feedName;
    }

    public static CompiledGraphQLFeed Compile(GraphQLSourceDefinition definition, SchemaModel schema, string feedName) =>
        new GraphQLFeedCompiler(schema, feedName).Compile(definition);

    private CompiledGraphQLFeed Compile(GraphQLSourceDefinition definition)
    {
        var operation = new SelectionNode(string.Empty, string.Empty, string.Empty);
        var rootField = RequireField(schema.Query, definition.RootField, "Root");
        var rootNode = operation.Field(rootField.Name, Arguments(rootField, definition.RootArguments, $"Root('{rootField.Name}')"));
        var rootType = schema.Get(rootField.Type.Name);
        var feed = definition.Feed;

        SelectionNode itemsNode;
        SchemaType itemType;
        List<JsonStep> itemSteps;
        ValuePath? title = null;
        ValuePath? description = null;

        if (TryGetCollectionElement(rootType, out var element))
        {
            if (feed.ItemsPath is not null || feed.Title is not null || feed.Description is not null)
            {
                throw Error($"Root('{rootField.Name}') returns a collection, which has no feed title, description, or items path. " +
                    "Remove Feed() and set DisplayName and Description in configuration.");
            }

            itemsNode = rootNode.Field("items");
            itemType = element;
            itemSteps = [new JsonStep(rootNode.ResponseKey, UnwrapItems: true)];
        }
        else
        {
            if (!rootType.IsComposite)
            {
                throw Error($"Root('{rootField.Name}') returns '{rootType.Name}', which has no fields.");
            }

            if (feed.ItemsPath is null)
            {
                throw Error($"Root('{rootField.Name}') returns a single '{rootType.Name}'. Map the path to the items with " +
                    "Feed(feed => feed.Items(\"…\")), or use a …Collection root field.");
            }

            var prefix = new List<JsonStep> { new(rootNode.ResponseKey, UnwrapItems: false) };
            (itemsNode, itemType, itemSteps) = ResolveItems(rootNode, rootType, feed.ItemsPath, feed.ItemsArguments, prefix);

            if (feed.Title is not null)
            {
                title = ResolveValue(rootNode, rootType, feed.Title, "Feed().Title", prefix);
            }

            if (feed.Description is not null)
            {
                description = ResolveValue(rootNode, rootType, feed.Description, "Feed().Description", prefix);
            }
        }

        itemsNode.IncludeTypename = true;

        var items = definition.Items
            .Select(item => CompileItem(itemsNode, itemType, item))
            .OrderBy(item => schema.Get(item.TypeName).Kind == SchemaTypeKind.Object ? 0 : 1)
            .ToList();

        return new CompiledGraphQLFeed(WriteQuery(operation), [.. variables], itemSteps, title, description, items);
    }

    private (SelectionNode Node, SchemaType Type, List<JsonStep> Steps) ResolveItems(
        SelectionNode node,
        SchemaType type,
        string path,
        IReadOnlyList<GraphQLArgumentDefinition> arguments,
        List<JsonStep> prefix)
    {
        var steps = new List<JsonStep>(prefix);
        string[] names = path.Split('.');

        for (int i = 0; i < names.Length; i++)
        {
            string context = $"Feed().Items('{path}')";
            if (type.Kind == SchemaTypeKind.Union)
            {
                throw Error($"{context}: '{type.Name}' is a union; the items path cannot pass through it at '{names[i]}'.");
            }

            var field = RequireField(type, names[i], context);
            bool isLast = i == names.Length - 1;
            var child = node.Field(field.Name, isLast ? Arguments(field, arguments, context) : string.Empty);
            var named = schema.Get(field.Type.Name);

            if (TryGetCollectionElement(named, out var element))
            {
                steps.Add(new JsonStep(child.ResponseKey, UnwrapItems: true));
                node = child.Field("items");
                type = element;
            }
            else if (named.IsComposite)
            {
                steps.Add(new JsonStep(child.ResponseKey, UnwrapItems: false));
                node = child;
                type = named;
            }
            else
            {
                throw Error($"{context}: '{names[i]}' on '{type.Name}' returns '{named.Name}', not items.");
            }
        }

        return (node, type, steps);
    }

    private CompiledItemMapping CompileItem(SelectionNode itemsNode, SchemaType elementType, GraphQLItemDefinition definition)
    {
        string context = $"Item('{definition.TypeName}')";
        var itemTypes = new List<string> { elementType.Name };
        itemTypes.AddRange(elementType.PossibleTypes);

        var type = schema.Find(definition.TypeName)
            ?? throw Error($"{context}: the schema has no type '{definition.TypeName}'.{Suggest(definition.TypeName, itemTypes)}");

        bool isItemType = type.Name == elementType.Name;
        bool isFragmentType = elementType.PossibleTypes.Contains(type.Name)
            || (type.Kind == SchemaTypeKind.Interface
                && (elementType.PossibleTypes.Any(type.PossibleTypes.Contains) || elementType.Interfaces.Contains(type.Name)));

        if (!isItemType && !isFragmentType)
        {
            throw Error($"{context}: the items are '{elementType.Name}', and '{type.Name}' is not one of their types.{Suggest(type.Name, itemTypes)}");
        }

        var target = isItemType ? itemsNode : itemsNode.Fragment(type.Name);

        var matchTypes = new HashSet<string>(StringComparer.Ordinal);
        if (type.Kind == SchemaTypeKind.Object)
        {
            matchTypes.Add(type.Name);
        }
        else
        {
            var candidates = elementType.Kind == SchemaTypeKind.Object ? [elementType.Name] : elementType.PossibleTypes;
            matchTypes.UnionWith(candidates.Where(candidate => candidate == type.Name || type.PossibleTypes.Contains(candidate)));
        }

        var values = definition.Paths.ToDictionary(
            entry => entry.Key,
            entry => (IReadOnlyList<ValuePath>)[.. entry.Value.Select(path => ResolveValue(target, type, path, $"{context}.{entry.Key}", []))]);

        return new CompiledItemMapping(
            type.Name,
            matchTypes,
            values,
            ResolveValue(target, type, "_system.id", $"{context} item ID", []),
            ResolveValue(target, type, "_system.firstPublished", $"{context} publish date", []),
            definition.DefaultCtaLabel);
    }

    private ValuePath ResolveValue(SelectionNode node, SchemaType type, string path, string context, IReadOnlyList<JsonStep> prefix)
    {
        string[] names = path.Split('.');
        var probe = Probe(type, names, 0)
            ?? throw Error($"{context} '{path}': {Explain(type, names, 0)}");

        // Steps from the selections Apply wrote, not from the probe: a field may have an alias in the query
        var steps = Apply(node, type, names, 0);

        return new ValuePath(path, [.. prefix, .. steps], probe.Leaf);
    }

    private sealed record ProbeResult(List<JsonStep> Steps, LeafKind Leaf);

    private static bool BranchesToPossibleTypes(SchemaType type, string fieldName) =>
        type.Kind == SchemaTypeKind.Union || (type.Kind == SchemaTypeKind.Interface && !type.Fields.ContainsKey(fieldName));

    private ProbeResult? Probe(SchemaType type, string[] names, int index)
    {
        if (BranchesToPossibleTypes(type, names[index]))
        {
            return type.PossibleTypes
                .Select(possible => Probe(schema.Get(possible), names, index))
                .FirstOrDefault(result => result is not null);
        }

        if (!type.Fields.TryGetValue(names[index], out var field))
        {
            return null;
        }

        var named = schema.Get(field.Type.Name);
        bool isCollection = TryGetCollectionElement(named, out var element);
        var next = isCollection ? element : named;
        var step = new JsonStep(field.Name, isCollection);

        if (index == names.Length - 1)
        {
            var leaf = LeafOf(next);

            return leaf is null ? null : new ProbeResult([step], leaf.Value);
        }

        if (!next.IsComposite)
        {
            return null;
        }

        var rest = Probe(next, names, index + 1);

        return rest is null ? null : new ProbeResult([step, .. rest.Steps], rest.Leaf);
    }

    /// <summary>
    /// Adds the path's selections to the query and returns the JSON steps that read it (for a union, those of
    /// the first possible type that has the path, as <see cref="Probe"/> picks).
    /// </summary>
    private List<JsonStep> Apply(SelectionNode node, SchemaType type, string[] names, int index)
    {
        if (BranchesToPossibleTypes(type, names[index]))
        {
            List<JsonStep>? first = null;
            foreach (string possible in type.PossibleTypes)
            {
                var possibleType = schema.Get(possible);
                if (Probe(possibleType, names, index) is not null)
                {
                    var branch = Apply(node.Fragment(possible), possibleType, names, index);
                    first ??= branch;
                }
            }

            return first ?? [];
        }

        var field = type.Fields[names[index]];
        var named = schema.Get(field.Type.Name);
        bool isCollection = TryGetCollectionElement(named, out var element);
        var next = isCollection ? element : named;
        var child = node.Field(field.Name);
        var target = isCollection ? child.Field("items") : child;
        var step = new JsonStep(child.ResponseKey, isCollection);

        if (index < names.Length - 1)
        {
            return [step, .. Apply(target, next, names, index + 1)];
        }

        switch (LeafOf(next))
        {
            case LeafKind.Tag:
                target.Field("name");
                target.Field("title");
                break;
            case LeafKind.Asset:
                target.Field("path");
                break;
            case LeafKind.WebPage:
                target.Field("url");
                break;
            case LeafKind.Scalar:
            case null:
            default:
                break;
        }

        return [step];
    }

    private string Explain(SchemaType type, string[] names, int index)
    {
        string name = names[index];
        var owners = BranchesToPossibleTypes(type, name)
            ? type.PossibleTypes.Select(schema.Get).ToList()
            : [type];
        var owner = owners.FirstOrDefault(candidate => candidate.Fields.ContainsKey(name));

        if (owner is null)
        {
            var fieldNames = owners.SelectMany(candidate => candidate.Fields.Keys).Distinct(StringComparer.Ordinal);
            string problem = owners.Count == 1
                ? $"type '{type.Name}' has no field '{name}'."
                : $"no type in '{type.Name}' has a field '{name}'.";

            return problem + Suggest(name, fieldNames);
        }

        var named = schema.Get(owner.Fields[name].Type.Name);
        var next = TryGetCollectionElement(named, out var element) ? element : named;

        if (index == names.Length - 1)
        {
            var examples = next.Fields.Keys.Take(MaxSuggestions).Select(field => $"{string.Join('.', names)}.{field}");

            return $"'{name}' on '{owner.Name}' returns '{next.Name}', an object. Map one of its fields, for example {string.Join(", ", examples)}.";
        }

        if (!next.IsComposite)
        {
            return $"'{name}' on '{owner.Name}' returns '{next.Name}', which has no field '{names[index + 1]}'.";
        }

        return Explain(next, names, index + 1);
    }

    private static LeafKind? LeafOf(SchemaType type) => type switch
    {
        { IsLeaf: true } => LeafKind.Scalar,
        { Name: "_Tag" } => LeafKind.Tag,
        { Name: "_ContentItemAsset" or "_Asset" } => LeafKind.Asset,
        { Name: "_WebPage" } => LeafKind.WebPage,
        _ => null,
    };

    private bool TryGetCollectionElement(SchemaType type, out SchemaType element)
    {
        if (type.Kind == SchemaTypeKind.Object
            && type.Name.EndsWith("Collection", StringComparison.Ordinal)
            && type.Fields.TryGetValue("items", out var items)
            && items.Type.IsList)
        {
            element = schema.Get(items.Type.Name);
            return true;
        }

        element = type;
        return false;
    }

    private SchemaField RequireField(SchemaType type, string name, string context) =>
        type.Fields.TryGetValue(name, out var field)
            ? field
            : throw Error($"{context}: type '{type.Name}' has no field '{name}'.{Suggest(name, type.Fields.Keys)}");

    private string Arguments(SchemaField field, IReadOnlyList<GraphQLArgumentDefinition> arguments, string context)
    {
        if (arguments.Count == 0)
        {
            return string.Empty;
        }

        var parts = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var argument in arguments)
        {
            if (!field.Arguments.TryGetValue(argument.Name, out var argumentType))
            {
                throw Error($"{context}: field '{field.Name}' has no argument '{argument.Name}'.{Suggest(argument.Name, field.Arguments.Keys)}");
            }

            if (!seen.Add(argument.Name))
            {
                throw Error($"{context}: argument '{argument.Name}' is set more than once.");
            }

            if (argument.FromSettings is null)
            {
                ValidateLiteral(JsonSerializer.SerializeToElement(argument.Literal), argumentType, $"{context} argument '{argument.Name}'");
            }

            string variable = $"v{variables.Count}";
            variables.Add(new CompiledVariable(variable, argumentType.Text, argument));
            parts.Add($"{argument.Name}: ${variable}");
        }

        return $"({string.Join(", ", parts)})";
    }

    private void ValidateLiteral(JsonElement value, SchemaTypeRef typeRef, string context)
    {
        if (value.ValueKind == JsonValueKind.Null)
        {
            return;
        }

        if (typeRef.IsList && value.ValueKind == JsonValueKind.Array)
        {
            var elementType = typeRef with { IsList = false };
            foreach (var element in value.EnumerateArray())
            {
                ValidateLiteral(element, elementType, context);
            }

            return;
        }

        var type = schema.Get(typeRef.Name);
        switch (type.Kind)
        {
            case SchemaTypeKind.InputObject:
                if (value.ValueKind != JsonValueKind.Object)
                {
                    throw Error($"{context}: expects an object of input type '{type.Name}'.");
                }

                foreach (var property in value.EnumerateObject())
                {
                    if (!type.Fields.TryGetValue(property.Name, out var inputField))
                    {
                        throw Error($"{context}: input type '{type.Name}' has no field '{property.Name}'.{Suggest(property.Name, type.Fields.Keys)}");
                    }

                    ValidateLiteral(property.Value, inputField.Type, $"{context}.{property.Name}");
                }

                break;

            case SchemaTypeKind.Enum:
                if (value.ValueKind == JsonValueKind.String && !type.EnumValues.Contains(value.GetString()!))
                {
                    throw Error($"{context}: '{value.GetString()}' is not a value of '{type.Name}' ({string.Join(", ", type.EnumValues)}).");
                }

                break;

            case SchemaTypeKind.Object:
            case SchemaTypeKind.Interface:
            case SchemaTypeKind.Union:
            case SchemaTypeKind.Scalar:
            default:
                break;
        }
    }

    private NewsFeedMappingException Error(string message) => new($"News feed '{feedName}': {message}");

    internal static string Suggest(string name, IEnumerable<string> candidates)
    {
        var closest = candidates
            .Distinct(StringComparer.Ordinal)
            .Select(candidate => (Candidate: candidate, Distance: Levenshtein(name.ToLowerInvariant(), candidate.ToLowerInvariant())))
            .OrderBy(pair => pair.Distance)
            .ThenBy(pair => pair.Candidate, StringComparer.Ordinal)
            .Take(MaxSuggestions)
            .Select(pair => pair.Candidate)
            .ToList();

        return closest.Count == 0 ? string.Empty : $" Closest: {string.Join(", ", closest)}.";
    }

    internal static int Levenshtein(string a, string b)
    {
        int[] previous = [.. Enumerable.Range(0, b.Length + 1)];
        int[] current = new int[b.Length + 1];

        for (int i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    private string WriteQuery(SelectionNode operation)
    {
        var builder = new StringBuilder("query NewsFeed");
        if (variables.Count > 0)
        {
            builder.Append('(')
                .AppendJoin(", ", variables.Select(variable => $"${variable.Name}: {variable.Type}"))
                .Append(')');
        }

        builder.Append(" {\n");
        operation.WriteChildren(builder, 1);
        builder.Append("}\n");

        return builder.ToString();
    }
}

/// <summary>
/// A field in the generated query, with its sub-selections and inline fragments.
/// </summary>
internal sealed class SelectionNode(string fieldName, string responseKey, string argumentsText)
{
    private readonly List<SelectionNode> fields = [];
    private readonly List<(string TypeName, SelectionNode Node)> fragments = [];

    public string FieldName { get; } = fieldName;

    public string ResponseKey { get; } = responseKey;

    public string ArgumentsText { get; } = argumentsText;

    public bool IncludeTypename { get; set; }

    public SelectionNode Field(string name, string arguments = "")
    {
        var existing = fields.Find(field => field.FieldName == name && field.ArgumentsText == arguments);
        if (existing is not null)
        {
            return existing;
        }

        string key = fields.Exists(field => field.ResponseKey == name) ? $"{name}{fields.Count}" : name;
        var node = new SelectionNode(name, key, arguments);
        fields.Add(node);

        return node;
    }

    public SelectionNode Fragment(string typeName)
    {
        var existing = fragments.Find(fragment => fragment.TypeName == typeName).Node;
        if (existing is not null)
        {
            return existing;
        }

        var node = new SelectionNode(string.Empty, string.Empty, string.Empty);
        fragments.Add((typeName, node));

        return node;
    }

    public void WriteChildren(StringBuilder builder, int depth)
    {
        string indent = new(' ', depth * 2);

        if (IncludeTypename)
        {
            builder.Append(indent).Append("__typename\n");
        }

        foreach (var field in fields)
        {
            builder.Append(indent);
            if (field.ResponseKey != field.FieldName)
            {
                builder.Append(field.ResponseKey).Append(": ");
            }

            builder.Append(field.FieldName).Append(field.ArgumentsText);
            if (field.HasChildren)
            {
                builder.Append(" {\n");
                field.WriteChildren(builder, depth + 1);
                builder.Append(indent).Append('}');
            }

            builder.Append('\n');
        }

        foreach (var (typeName, node) in fragments)
        {
            builder.Append(indent).Append("... on ").Append(typeName).Append(" {\n");
            node.WriteChildren(builder, depth + 1);
            builder.Append(indent).Append("}\n");
        }
    }

    private bool HasChildren => IncludeTypename || fields.Count > 0 || fragments.Count > 0;
}
