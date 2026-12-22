# Usage Guide

## Setup

Add the Admin package to your ASP.NET Core application using the .NET CLI. This includes the custom admin UI application and all required services.

```powershell
dotnet add package Kentico.Xperience.Labs.NewsFeed.Admin
```

If you only need the service contracts and DI registration (without the admin UI), you can use the core package separately:

```powershell
dotnet add package Kentico.Xperience.Labs.NewsFeed
```

## Quick Start

[Kentico's own feeds](#kentico-feeds) are on by default, so `builder.Services.AddNewsFeed(builder.Configuration);` and the [admin page registration](#admin-page-registration) are enough to see news. To add your own feed from a headless channel:

1. Export the headless channel's GraphQL schema, and embed it in your project (see [Export the schema](#export-the-schema)).
1. Register your feeds in `Program.cs`:

   ```csharp
   using Kentico.Xperience.Labs.NewsFeed;

   builder.Services.AddNewsFeed(builder.Configuration, feeds => feeds
       .AddGraphQL("news", source => source
           .Schema(typeof(Program).Assembly, "NewsFeed.news.graphql")
           .Root("acmeNewsItemCollection", args => args
               .Take(50)
               .Sort("newsItemPublishedDate", descending: true))
           .Item("AcmeNewsItem", item => item
               .Heading("newsItemTitle")
               .DescriptionHtml("newsItemSummary")
               .PublishedAt("newsItemPublishedDate")
               .CtaUrl("newsItemUrl", "newsItemPage._system.url")
               .Tags("newsItemTags")
               .Image("newsItemImage.imageFile")))
       .AddRss("blog", rss => rss.Url("https://www.example.com/blog/rss")));
   ```

1. Add each feed's settings to `appsettings.json`:

   ```json
   "KenticoLabsNewsFeed": {
     "Feeds": {
       "news": {
         "DisplayName": "Acme news",
         "EndpointUrl": "https://<your-site>/graphql/<channel-guid>",
         "BearerToken": "<headless-api-key>"
       }
     }
   }
   ```

1. Register the admin application (see [Admin page registration](#admin-page-registration)), run the application, and open the **News Feed** application.

## Feeds

Each feed has a name: lowercase letters, digits, and hyphens. The name keys the feed's settings under `KenticoLabsNewsFeed:Feeds` and its [last good copy](#last-good-copy). With two or more feeds, the page has a feed dropdown and an **All feeds** view (see [How the feeds are displayed](#how-the-feeds-are-displayed)).

Every feed goes through the same steps, whatever its source:

1. A cached copy is returned when it is younger than `CacheDurationMinutes`. **Refresh feed** skips it.
1. The source fetches the feed. HTTP requests use a named client per feed with the standard resilience handler (retries, timeouts, circuit breaker).
1. The library [sanitizes](#content-safety) items, gives items without an ID one derived from the heading and date, sorts them newest first, keeps the first `MaxItems`, and applies `DisplayName` and `Description`.
1. On failure, the page shows the last good copy with a warning, or an empty feed with the error.

### Kentico feeds

`AddNewsFeed()` adds Kentico's public RSS feeds after your own:

| Feed name        | Title               | Content                                                                                        |
| ---------------- | ------------------- | ---------------------------------------------------------------------------------------------- |
| `xbyk-security`  | Security advisories | [Xperience by Kentico security advisories](https://docs.kentico.com/feeds/xbyk-security.xml)   |
| `xbyk-releases`  | Xperience releases  | [Xperience by Kentico releases](https://docs.kentico.com/feeds/xbyk-releases.xml), at most 10 in **All feeds** |
| `community-blog` | Community blog      | [Kentico Community Portal blog](https://community.kentico.com/blog/rss)                        |

The server fetches them when a user opens the page, and caches them for 60 minutes. To turn one off, set `Enabled` to `false`:

```json
"KenticoLabsNewsFeed": {
  "Feeds": {
    "community-blog": { "Enabled": false }
  }
}
```

At least one feed must stay enabled, or the application does not start. Disable all three only when you register a feed of your own.

Any other [feed setting](#configuration-reference) you add, for example `DisplayName`, overrides only that default. To replace a feed, register your own feed with the same name.

### Headless channel feeds (GraphQL)

`AddGraphQL()` reads a feed from an Xperience headless channel. You map your content type's fields; the library builds the GraphQL query from the mapping and checks every type, field, argument, sort field, and enum value against the exported schema the first time the feed loads. A mistake fails with a message that names the feed, the type, and the field, with the closest names, for example:

```text
News feed 'news': Item('AcmeNewsItem').Heading 'newsItemTitel': type 'AcmeNewsItem' has no field 'newsItemTitel'. Closest: newsItemTitle, newsItemTags, newsItemTeaser.
```

#### Export the schema

Export the schema from a running site whose headless channel has your content types, with one of the channel's API keys:

```powershell
dotnet run --file scripts/Export-GraphQLSchema.cs -- <endpoint-url> <api-key> NewsFeed/news.graphql
```

The script is in this repository: copy it to your project, or use any GraphQL tool that writes SDL. Embed the file with a fixed resource name:

```xml
<ItemGroup>
  <EmbeddedResource Include="NewsFeed\*.graphql" LogicalName="NewsFeed.%(Filename)%(Extension)" />
</ItemGroup>
```

Export the schema again after you change the channel's content types. The schema is read only on your machine and in your build: the library never asks the endpoint for it.

#### Root

`Root()` names the query field that returns the items:

- a collection, such as `acmeNewsItemCollection`: its items are the feed's items. Set the feed title and description with `DisplayName` and `Description`.
- a single item, such as `acmeNewsFeed`: map the path to the items, and optionally the title and description:

  ```csharp
  .Root("acmeNewsFeed", args => args.Variable("id", settings => settings.FeedItemId))
  .Feed(feed => feed
      .Title("newsFeedTitle")
      .Description("newsFeedDescription")
      .Items("newsFeedItems", args => args.Sort("newsItemPublishedDate", descending: true)))
  ```

Arguments are sent as GraphQL variables with the types from the schema:

| Method                          | Argument                                                                                      |
| ------------------------------- | --------------------------------------------------------------------------------------------- |
| `Take(n)`, `Skip(n)`            | `take`, `skip`                                                                                |
| `Sort(field, descending)`       | `sort`. Call again for more fields; `_system.firstPublished` reaches system fields.           |
| `Where(object)`                 | `where`, for example `new { newsItemIsPublic = new { eq = true } }`                           |
| `Language(name)`                | `languageName`                                                                                |
| `Value(name, value)`            | any argument, with a fixed value                                                              |
| `Variable(name, settings => …)` | any argument, read from the feed's settings when it loads (`FeedItemId`, or `Parameters["…"]`) |

#### Items

`Item(typeName, …)` maps one type. The type can be the items' type, a member of a union of item types, or an interface the item types implement; map each type you want shown, and items of other types are skipped.

| Method                     | Value                                                                                      |
| -------------------------- | ------------------------------------------------------------------------------------------ |
| `Heading(path)`            | Text                                                                                       |
| `DescriptionHtml(path)`    | Rich text                                                                                  |
| `PublishedAt(path)`        | Date or date and time. Falls back to `_system.firstPublished`.                             |
| `CtaUrl(paths)`            | URL, or a page reference's `_system.url`. The first path with a value wins.                |
| `CtaLabel(paths)`          | Text. Falls back to `CtaDefaultLabel()` ("Read more") when the item has a URL.             |
| `Tags(path)`               | Taxonomy field (tag titles) or text                                                        |
| `Image(paths)`             | Asset field (`_ContentItemAsset`), for example `image.imageFile`, or a URL                 |

A path walks fields with dots. Through a collection it uses the first item, and through a union every member that has the field. The item ID is always `_system.id`.

### RSS and Atom feeds

`AddRss()` reads an RSS 2.0 or Atom feed. Give the URL in code with `Url()`, or in the feed's `EndpointUrl` setting. Each item's link becomes its call to action, labelled "Read more" (change it with `CtaLabel()`); categories become tags. The feed's title and description come from the feed unless `DisplayName` and `Description` are set. Feeds with a DTD are rejected.

### Custom sources

Implement `INewsFeedSource` to read a feed from anything else, and register it with `AddSource<T>("name")`. The source is created once, with its dependencies from the container:

```csharp
public sealed class ReleaseNotesSource(IReleaseNotesClient client) : INewsFeedSource
{
    public async Task<NewsFeedData> FetchAsync(NewsFeedSourceContext context, CancellationToken cancellationToken)
    {
        var notes = await client.GetLatestAsync(cancellationToken);

        return new NewsFeedData("Release notes", string.Empty, [.. notes.Select(note =>
            new NewsFeedItemData(note.Id, note.Title, note.Html, note.Date) { CtaUrl = note.Url, CtaLabel = "Details" })]);
    }
}
```

`context` carries the feed's name, its settings, and an `HttpClient` with the resilience handler. Throw `NewsFeedSourceException` for failures the page should show; other exceptions show a generic message and are logged. The library caches, sanitizes, sorts, and saves the result, so the source does not.

### Content safety

Feed content usually comes from another system, often another organization, so the library does not trust it. Before a feed is cached, it:

- sanitizes `DescriptionHtml`: removes scripts, event handlers, `style`, `class`, `id`, and `name` attributes, forms, and links that are not `http`, `https`, or `mailto`; links open in a new tab with `rel="noopener noreferrer"`
- keeps `CtaUrl` and `ImageUrl` only when they are absolute `http` or `https` URLs, and drops the call to action otherwise

Responses larger than 10 MB fail the fetch (the feed shows its last good copy, if any), so a huge feed cannot exhaust memory.

### Last good copy

After each successful fetch, the library saves the feed to `App_Data/NewsFeed/{feed}/feed.json` under the application content root. When a later fetch fails, the page shows that copy with a warning instead of an empty feed, including after a restart. Only feed data is saved, never settings or tokens.

If the file system is read-only, saving logs a warning and the feed keeps working without the fallback. Set `LastGoodCopyEnabled` to `false` to turn it off. Each application instance keeps its own copy.

## Configuration reference

Settings live under the `KenticoLabsNewsFeed` section in `appsettings.json`. `AddNewsFeed()` validates them on startup: every feed in `Feeds` must be registered in code, every enabled feed must have the settings its source needs, and at least one feed must be enabled.

| Property                | Type   | Default | Description                                                                                                                                                            |
| ----------------------- | ------ | ------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `Feeds`                 | object | —       | Settings per feed, keyed by feed name.                                                                                                                                 |
| `LastGoodCopyEnabled`   | `bool` | `true`  | Save each successful fetch to `App_Data/NewsFeed` and show it when a fetch fails.                                                                                      |
| `FirstVisitNewItemDays` | `int`  | `30`    | On a user's first visit to a feed, items from this many past days show as new; older items count as seen and read. `0` shows every item as new. Range: 0–3650. |

Feed settings:

| Property               | Type     | Default | Description                                                                                     |
| ---------------------- | -------- | ------- | ----------------------------------------------------------------------------------------------- |
| `Enabled`              | `bool`   | `true`  | `false`: the feed is not fetched or shown, and its other settings are not checked.              |
| `DisplayName`          | `string` | —       | Feed title. Overrides the title from the source.                                                |
| `Description`          | `string` | —       | Feed description. Overrides the description from the source.                                    |
| `EndpointUrl`          | `string` | —       | GraphQL: the headless channel's endpoint (required). RSS: the feed URL, when `Url()` is not set. |
| `BearerToken`          | `string` | —       | GraphQL: the headless channel's API key (required).                                             |
| `FeedItemId`           | `string` | —       | ID of a single root item, for `Variable("id", settings => settings.FeedItemId)`.                |
| `Parameters`           | object   | —       | Other values for `Variable()` or custom sources.                                                |
| `CacheDurationMinutes` | `int`    | `5`     | How long a fetched feed is held in memory. Range: 1–1440.                                       |
| `MaxItems`             | `int`    | `50`    | Most items shown. Range: 1–1000.                                                                |
| `MaxItemsInAll`        | `int`    | —       | Most of this feed's items in **All feeds**, so a busy feed does not bury the others. Range: 1–1000. |

The [DancingGoat example](../examples/DancingGoat/NewsFeedServiceCollectionExtensions.cs) registers three headless channel feeds that share one mapping, and a custom source. The defaults in the table do not apply to [Kentico's feeds](#kentico-feeds), which have their own title and cache duration.

## Admin page registration

The admin page is registered via Xperience's `UIApplication` assembly attribute. You control identifiers, display names, icons, and the category it appears under.

```csharp
// Program.cs (or any file compiled into your application assembly)

using Kentico.Xperience.Admin.Base;
using Kentico.Xperience.Labs.NewsFeed.Admin;

// Optional: create a new admin category to group the application under.
[assembly: UICategory(
    "MyApp.Admin.NewsFeed.Category",   // unique identifier
    "My Application",                   // display label
    Icons.Cup,                          // icon
    100)]                               // sort order

// Register the News Feed admin page.
[assembly: UIApplication(
    "MyApp.Admin.NewsFeed.Application",           // unique application identifier
    typeof(NewsFeedTemplatePage),                              // page class from the library
    "news",                                                    // URL slug for this page
    "News Feed",                                               // display name
    "MyApp.Admin.NewsFeed.Category",                          // parent category identifier
    Icons.Cup,                                                 // icon
    "@kentico/xperience-labs-news-feed-admin/NewsFeed")] // React module entry point
```

You can place the application inside any existing category — the category identifier string just needs to match a registered `UICategory`.

### Permissions

The admin page uses two standard Xperience permissions:

| Permission | Grants                                                                    |
| ---------- | ------------------------------------------------------------------------- |
| `View`     | Read-only access. Required to see the application tile and load the feed. |
| `Update`   | Allows the "Refresh feed" action to bypass cache and force a fresh fetch. |

Configure these through Xperience's standard role and permission management.

## Local development

To work on the admin client (the React UI) with the DancingGoat example, see [Contributing Setup](./Contributing-Setup.md).

## How the feeds are displayed

The page loads every feed in parallel when it opens, from the cache when it can, so a slow feed does not hold up the others. It opens on **All feeds**, or on the feed itself when there is only one.

The sidebar has:

- the feed title, or with two or more feeds a **Feed** dropdown: **All feeds**, then each feed with its item count and how many items are new ("3 new · 12 items"). A feed that failed shows "Could not load" in red, or "Showing saved copy" when it shows its [last good copy](#last-good-copy).
- a tag filter: an item shows when it has any selected tag
- a table of contents that groups items by month, with a dot before new items and a ring before items whose call to action has not been opened (hovering the entry explains it)
- **Refresh feed**, which fetches the selected feed again and skips the cache, and when it was last fetched
- **Mark all as read** (see [New and read items](#new-and-read-items))

The feed's description sits above its items. Picking another feed or tag scrolls both lists back to the top.

**All feeds** merges every feed's items by date, labels each card with its feed, and takes at most `MaxItemsInAll` items from each feed. There, the button is **Refresh all feeds**.

A failing feed shows its error or warning only in its own view (and in **All feeds**); the other feeds are not affected.

Each card shows the item's heading, date, image, tags, description, and call to action. A card shows up to three tags, tags picked in the tag filter first, and a **+N** tag whose tooltip lists the rest.

### New and read items

The page keeps track, for each user, of the items they have seen and read:

- **New**: the item has not been seen. The card shows a **New** badge, which fades out once the card has been in view for one second (at least half of the card, or half of the pane for a tall card, while the browser tab is visible).
- **Read**: the item's call to action was opened (click or middle click); the card then shows "✓ Opened". Only a click shows it: items counted as read because they are old or because of **Mark all as read** do not. An item without a call to action or without a date is read once it has been seen. A date in the future counts as no date until it passes, so a scheduled item cannot hide items that arrive before it.
- On a user's first visit to a feed, items older than `FirstVisitNewItemDays` (default 30) count as seen and read, so a feed's whole history does not show as new. Set it to `0` to show every item as new. It applies only to users with no state yet for that feed.
- **Mark all as read** marks every item of the feeds in view seen and read, and keeps the "Opened" marks. Items that arrive later with a newer date are new again. In **All feeds** it waits until every feed has loaded.

The state lives only in the browser's local storage, one key per feed and user: `kentico-labs-news-feed:{feed}:{user key}`. The user key is an HMAC-SHA256 of the user's GUID keyed with the site's `CMSHashStringSalt`, so the GUID is not stored and another user of the same browser has separate state. Nothing is sent to the server, nothing is cleared on sign-out, and the state does not follow the user to another browser. To keep it small, item IDs are stored as short hashes, each list keeps at most 1,000 IDs (the largest `MaxItems`), IDs of items that left the feed are dropped, and the user's keys for feeds that are no longer registered, or are disabled, are removed.

## Upgrading from Kentico.Xperience.NewsFeed

Version 3.0.0 renames the packages to the Kentico Labs names and needs Xperience by Kentico 32.0.0 or newer. The last release under the old names, 2.0.0, marks them deprecated.

1. Update Xperience by Kentico to 32.0.0 or newer.
1. Replace the package references:

   ```powershell
   dotnet remove package Kentico.Xperience.NewsFeed.Admin
   dotnet remove package Kentico.Xperience.NewsFeed
   dotnet add package Kentico.Xperience.Labs.NewsFeed.Admin
   ```

1. Replace the namespaces in your code:
   - `Kentico.Xperience.NewsFeed.Services` → `Kentico.Xperience.Labs.NewsFeed.Services`
   - `Kentico.Xperience.NewsFeed.Admin` → `Kentico.Xperience.Labs.NewsFeed.Admin`
   - `AddNewsFeed()` is in the `Kentico.Xperience.Labs.NewsFeed` namespace: add `using Kentico.Xperience.Labs.NewsFeed;`
1. Replace your `INewsFeedService` implementation with a feed registration: `AddNewsFeed(configuration, feeds => …)` with `AddGraphQL()` and a mapping of your content type, `AddRss()`, or your own `INewsFeedSource` with `AddSource<T>()`. See [Feeds](#feeds). [Kentico's feeds](#kentico-feeds) are now on by default; disable the ones you do not want.
1. Move your settings from the `Kentico:NewsFeed` section to `KenticoLabsNewsFeed:Feeds:<feed name>`. `EndpointUrl`, `BearerToken`, `FeedItemId`, and `CacheDurationMinutes` keep their names.
1. In your `UIApplication` attribute, change the client template path from `@kentico/xperience-integrations-news-feed-web-admin/NewsFeed` to `@kentico/xperience-labs-news-feed-admin/NewsFeed`. You can keep your application identifier, slug, name, and category.
1. If you use the admin client in `Proxy` mode, rename the `CMSAdminClientModuleSettings` key from `kentico-xperience-integrations-news-feed-web-admin` to `kentico-xperience-labs-news-feed-admin`.
