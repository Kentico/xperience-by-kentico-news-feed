using System.ComponentModel.DataAnnotations;

using Microsoft.Extensions.Options;

namespace Kentico.Xperience.Labs.NewsFeed.Services;

internal sealed class NewsFeedOptionsValidator(NewsFeedRegistrations registrations) : IValidateOptions<NewsFeedOptions>
{
    private const string Prefix = $"{NewsFeedOptions.SectionName}:Feeds";

    public ValidateOptionsResult Validate(string? name, NewsFeedOptions options)
    {
        var failures = new List<string>();
        var registered = registrations.All.Select(registration => registration.Name).ToHashSet(StringComparer.Ordinal);

        if (!registered.Any(feed => options.Feeds.GetValueOrDefault(feed)?.Enabled ?? true))
        {
            failures.Add("Every news feed is disabled. Enable one, or add one with AddNewsFeed(configuration, feeds => feeds.AddGraphQL(…)).");
        }

        // Root settings (Feeds is checked per feed below)
        var rootResults = new List<ValidationResult>();
        if (!Validator.TryValidateObject(options, new ValidationContext(options), rootResults, validateAllProperties: true))
        {
            failures.AddRange(rootResults.Select(result => $"{NewsFeedOptions.SectionName}: {result.ErrorMessage}"));
        }

        foreach (string configured in options.Feeds.Keys.Where(key => !registered.Contains(key)))
        {
            failures.Add($"{Prefix}:{configured} has no registered feed. Registered feeds: {string.Join(", ", registered)}.");
        }

        foreach (var registration in registrations.All)
        {
            var settings = options.Feeds.GetValueOrDefault(registration.Name) ?? new NewsFeedSettings();
            if (!settings.Enabled)
            {
                continue;
            }

            string prefix = $"{Prefix}:{registration.Name}";

            var results = new List<ValidationResult>();
            if (!Validator.TryValidateObject(settings, new ValidationContext(settings), results, validateAllProperties: true))
            {
                failures.AddRange(results.Select(result => $"{prefix}: {result.ErrorMessage}"));
            }

            bool needsEndpoint = registration.Kind == NewsFeedSourceKind.GraphQL
                || (registration.Kind == NewsFeedSourceKind.Rss && !registration.HasOwnUrl);
            if (needsEndpoint && !IsHttpUrl(settings.EndpointUrl))
            {
                failures.Add($"{prefix}:EndpointUrl must be an absolute http or https URL.");
            }

            if (registration.Kind == NewsFeedSourceKind.GraphQL && string.IsNullOrWhiteSpace(settings.BearerToken))
            {
                failures.Add($"{prefix}:BearerToken is required: the headless channel's API key.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static bool IsHttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
