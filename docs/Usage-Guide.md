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

## How the feed is displayed

The admin page renders two commands:

- **Load feed** — called automatically on first render. Returns cached data when available.
- **Refresh feed** — forces a cache bypass and fetches live data from the source.

The React layout (`NewsFeedTemplate`) displays:

- A header with the feed title and short description.
- A table-of-contents sidebar grouping items by month.
- A scrollable list of news cards, each showing the heading, description (rich text), optional call-to-action link, tags, and published date.
- A status bar showing when data was last retrieved and whether it came from cache.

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
1. Replace your `INewsFeedService` implementation with a feed registration: `AddNewsFeed(configuration, feeds => …)` with `AddGraphQL()` and a mapping of your content type, `AddRss()`, or your own `INewsFeedSource` with `AddSource<T>()`. See [Feeds](#feeds).
1. Move your settings from the `Kentico:NewsFeed` section to `KenticoLabsNewsFeed:Feeds:<feed name>`. `EndpointUrl`, `BearerToken`, `FeedItemId`, and `CacheDurationMinutes` keep their names.
1. In your `UIApplication` attribute, change the client template path from `@kentico/xperience-integrations-news-feed-web-admin/NewsFeed` to `@kentico/xperience-labs-news-feed-admin/NewsFeed`. You can keep your application identifier, slug, name, and category.
1. If you use the admin client in `Proxy` mode, rename the `CMSAdminClientModuleSettings` key from `kentico-xperience-integrations-news-feed-web-admin` to `kentico-xperience-labs-news-feed-admin`.
