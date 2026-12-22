#:package HotChocolate.Utilities.Introspection
#:property RestorePackagesWithLockFile=false

// Exports a headless channel's GraphQL schema (SDL) with an introspection query.
// The channel's endpoint must allow introspection (CMSHeadless:AllowIntrospection).
// Usage: dotnet run scripts/Export-GraphQLSchema.cs -- <endpoint URL> <API key> <output .graphql file>
using System.Net.Http.Headers;

using HotChocolate.Utilities.Introspection;

if (args.Length != 3)
{
    await Console.Error.WriteLineAsync("Usage: dotnet run scripts/Export-GraphQLSchema.cs -- <endpoint URL> <API key> <output .graphql file>");
    return 1;
}

using var client = new HttpClient { BaseAddress = new Uri(args[0]) };
client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", args[1]);

var document = await IntrospectionClient.IntrospectServerAsync(client);
string output = Path.GetFullPath(args[2]);
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
await File.WriteAllTextAsync(output, document.ToString(true).ReplaceLineEndings("\n") + "\n");
Console.WriteLine($"Wrote {output}");
return 0;
