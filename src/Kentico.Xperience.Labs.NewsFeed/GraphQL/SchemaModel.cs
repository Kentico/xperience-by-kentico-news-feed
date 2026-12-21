using HotChocolate.Language;

using Kentico.Xperience.Labs.NewsFeed.Services;

namespace Kentico.Xperience.Labs.NewsFeed.GraphQL;

internal enum SchemaTypeKind
{
    Object,
    Interface,
    Union,
    InputObject,
    Enum,
    Scalar,
}

/// <param name="Name">Named type, without list and non-null wrappers.</param>
/// <param name="IsList">Whether the field returns a list.</param>
/// <param name="Text">The type in GraphQL notation, for example <c>[_Tag!]</c>.</param>
internal sealed record SchemaTypeRef(string Name, bool IsList, string Text);

internal sealed record SchemaField(string Name, SchemaTypeRef Type, IReadOnlyDictionary<string, SchemaTypeRef> Arguments);

internal sealed class SchemaType(string name, SchemaTypeKind kind)
{
    public string Name { get; } = name;

    public SchemaTypeKind Kind { get; } = kind;

    /// <summary>
    /// Fields of object and interface types, or input fields of input types.
    /// </summary>
    public Dictionary<string, SchemaField> Fields { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Interfaces an object or interface type implements.
    /// </summary>
    public List<string> Interfaces { get; } = [];

    /// <summary>
    /// Members of a union, or object types that implement an interface.
    /// </summary>
    public List<string> PossibleTypes { get; } = [];

    public HashSet<string> EnumValues { get; } = new(StringComparer.Ordinal);

    public bool IsComposite => Kind is SchemaTypeKind.Object or SchemaTypeKind.Interface or SchemaTypeKind.Union;

    public bool IsLeaf => Kind is SchemaTypeKind.Scalar or SchemaTypeKind.Enum;
}

/// <summary>
/// The parts of a GraphQL schema the mapping needs, read once from the exported SDL.
/// </summary>
internal sealed class SchemaModel
{
    private static readonly string[] builtInScalars = ["String", "Int", "Float", "Boolean", "ID"];

    private SchemaModel(Dictionary<string, SchemaType> types, string queryTypeName)
    {
        Types = types;
        QueryTypeName = queryTypeName;
    }

    public IReadOnlyDictionary<string, SchemaType> Types { get; }

    public string QueryTypeName { get; }

    public SchemaType Query => Types[QueryTypeName];

    public SchemaType? Find(string name) => Types.GetValueOrDefault(name);

    public SchemaType Get(string name) =>
        Types.TryGetValue(name, out var type) ? type : new SchemaType(name, SchemaTypeKind.Scalar);

    /// <summary>
    /// Parses SDL with HotChocolate's parser. Nothing from HotChocolate leaves this method.
    /// </summary>
    public static SchemaModel Parse(string sdl)
    {
        DocumentNode document;
        try
        {
            document = Utf8GraphQLParser.Parse(sdl);
        }
        catch (SyntaxException ex)
        {
            throw new NewsFeedMappingException($"The schema could not be parsed: {ex.Message}");
        }

        var types = new Dictionary<string, SchemaType>(StringComparer.Ordinal);
        foreach (string scalar in builtInScalars)
        {
            types[scalar] = new SchemaType(scalar, SchemaTypeKind.Scalar);
        }

        string queryTypeName = "Query";

        foreach (var definition in document.Definitions)
        {
            switch (definition)
            {
                case SchemaDefinitionNode schema:
                    var query = schema.OperationTypes.FirstOrDefault(operation => operation.Operation == OperationType.Query);
                    if (query is not null)
                    {
                        queryTypeName = query.Type.Name.Value;
                    }

                    break;

                case ObjectTypeDefinitionNode objectType:
                    var objectModel = Add(types, objectType.Name.Value, SchemaTypeKind.Object);
                    AddFields(objectModel, objectType.Fields);
                    objectModel.Interfaces.AddRange(objectType.Interfaces.Select(item => item.Name.Value));
                    break;

                case InterfaceTypeDefinitionNode interfaceType:
                    var interfaceModel = Add(types, interfaceType.Name.Value, SchemaTypeKind.Interface);
                    AddFields(interfaceModel, interfaceType.Fields);
                    interfaceModel.Interfaces.AddRange(interfaceType.Interfaces.Select(item => item.Name.Value));
                    break;

                case UnionTypeDefinitionNode unionType:
                    Add(types, unionType.Name.Value, SchemaTypeKind.Union)
                        .PossibleTypes.AddRange(unionType.Types.Select(item => item.Name.Value));
                    break;

                case InputObjectTypeDefinitionNode inputType:
                    var inputModel = Add(types, inputType.Name.Value, SchemaTypeKind.InputObject);
                    foreach (var field in inputType.Fields)
                    {
                        inputModel.Fields[field.Name.Value] = new SchemaField(field.Name.Value, ToTypeRef(field.Type), new Dictionary<string, SchemaTypeRef>());
                    }

                    break;

                case EnumTypeDefinitionNode enumType:
                    Add(types, enumType.Name.Value, SchemaTypeKind.Enum)
                        .EnumValues.UnionWith(enumType.Values.Select(value => value.Name.Value));
                    break;

                case ScalarTypeDefinitionNode scalarType:
                    Add(types, scalarType.Name.Value, SchemaTypeKind.Scalar);
                    break;

                default:
                    break;
            }
        }

        foreach (var type in types.Values.Where(type => type.Kind == SchemaTypeKind.Object))
        {
            foreach (string interfaceName in type.Interfaces)
            {
                if (types.TryGetValue(interfaceName, out var interfaceType))
                {
                    interfaceType.PossibleTypes.Add(type.Name);
                }
            }
        }

        if (!types.TryGetValue(queryTypeName, out var queryType) || queryType.Kind != SchemaTypeKind.Object)
        {
            throw new NewsFeedMappingException($"The schema has no query type '{queryTypeName}'.");
        }

        return new SchemaModel(types, queryTypeName);
    }

    private static SchemaType Add(Dictionary<string, SchemaType> types, string name, SchemaTypeKind kind)
    {
        var type = new SchemaType(name, kind);
        types[name] = type;

        return type;
    }

    private static void AddFields(SchemaType type, IEnumerable<FieldDefinitionNode> fields)
    {
        foreach (var field in fields)
        {
            var arguments = field.Arguments.ToDictionary(argument => argument.Name.Value, argument => ToTypeRef(argument.Type), StringComparer.Ordinal);
            type.Fields[field.Name.Value] = new SchemaField(field.Name.Value, ToTypeRef(field.Type), arguments);
        }
    }

    private static SchemaTypeRef ToTypeRef(ITypeNode node)
    {
        string text = node.ToString(indented: false);
        bool isList = false;
        var current = node;

        while (current is not NamedTypeNode)
        {
            switch (current)
            {
                case NonNullTypeNode nonNull:
                    current = nonNull.Type;
                    break;
                case ListTypeNode list:
                    isList = true;
                    current = list.Type;
                    break;
                default:
                    throw new NewsFeedMappingException($"Unsupported type node '{text}'.");
            }
        }

        return new SchemaTypeRef(((NamedTypeNode)current).Name.Value, isList, text);
    }
}
