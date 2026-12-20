namespace Kentico.Xperience.NewsFeed.Admin;

internal static class DeprecationMessages
{
    public const string PackageRenamed = "Kentico.Xperience.NewsFeed packages are deprecated and 2.0.0 is the final release. Use the Kentico.Xperience.Labs.NewsFeed packages (namespace Kentico.Xperience.Labs.NewsFeed).";
    public const string DiagnosticId = "KXNF0001";
#pragma warning disable S1075 // Obsolete UrlFormat requires a constant
    public const string Url = "https://github.com/Kentico/xperience-by-kentico-news-feed";
#pragma warning restore S1075
}
