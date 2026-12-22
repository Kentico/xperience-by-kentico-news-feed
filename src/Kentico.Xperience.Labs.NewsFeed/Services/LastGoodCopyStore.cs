using System.Text.Json;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// Kentico.Xperience.WebApp brings HotChocolate, which also has a Path type
using Path = System.IO.Path;

namespace Kentico.Xperience.Labs.NewsFeed.Services;

/// <summary>
/// Saves each feed's last successful fetch to <c>App_Data/NewsFeed/{feed}/feed.json</c>, so a failed fetch can
/// show it instead of an empty feed. The copy survives restarts and source outages.
/// </summary>
internal sealed class LastGoodCopyStore(IHostEnvironment environment, ILogger<LastGoodCopyStore> logger) : IDisposable
{
    private const int FileFormatVersion = 2;

    private static readonly JsonSerializerOptions jsonOptions = new(JsonSerializerDefaults.Web);

    private readonly SemaphoreSlim writeLock = new(1, 1);

    internal static string GetFilePath(string contentRootPath, string feedName) =>
        Path.Combine(contentRootPath, "App_Data", "NewsFeed", feedName, "feed.json");

    public async Task SaveAsync(string feedName, NewsFeedData data, CancellationToken cancellationToken)
    {
        string filePath = GetFilePath(environment.ContentRootPath, feedName);

        await writeLock.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

            // Write then move, so a reader never sees a partial file
            string tempPath = filePath + ".tmp";
            await using (var stream = File.Create(tempPath))
            {
                await JsonSerializer.SerializeAsync(stream, new SavedFeed(FileFormatVersion, data), jsonOptions, cancellationToken);
            }

            File.Move(tempPath, filePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A read-only file system must not break the feed; it only loses the fallback
            logger.LogWarning(ex, "News feed '{FeedName}' could not save its last good copy to {FilePath}.", feedName, filePath);
        }
        finally
        {
            writeLock.Release();
        }
    }

    public async Task<NewsFeedData?> LoadAsync(string feedName, CancellationToken cancellationToken)
    {
        string filePath = GetFilePath(environment.ContentRootPath, feedName);
        if (!File.Exists(filePath))
        {
            return null;
        }

        try
        {
            await using var stream = File.OpenRead(filePath);
            var saved = await JsonSerializer.DeserializeAsync<SavedFeed>(stream, jsonOptions, cancellationToken);

            return saved is { Version: FileFormatVersion, Data: not null } ? saved.Data : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            logger.LogWarning(ex, "News feed '{FeedName}' could not read its last good copy from {FilePath}.", feedName, filePath);
            return null;
        }
    }

    public void Dispose() => writeLock.Dispose();

    private sealed record SavedFeed(int Version, NewsFeedData? Data);
}
