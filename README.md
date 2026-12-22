# Xperience by Kentico Labs: News Feed

[![Kentico Labs](https://img.shields.io/badge/Kentico_Labs-grey?labelColor=orange&logo=data:image/svg+xml;base64,PHN2ZyBjbGFzcz0ic3ZnLWljb24iIHN0eWxlPSJ3aWR0aDogMWVtOyBoZWlnaHQ6IDFlbTt2ZXJ0aWNhbC1hbGlnbjogbWlkZGxlO2ZpbGw6IGN1cnJlbnRDb2xvcjtvdmVyZmxvdzogaGlkZGVuOyIgdmlld0JveD0iMCAwIDEwMjQgMTAyNCIgdmVyc2lvbj0iMS4xIiB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciPjxwYXRoIGQ9Ik05NTYuMjg4IDgwNC40OEw2NDAgMjc3LjQ0VjY0aDMyYzE3LjYgMCAzMi0xNC40IDMyLTMycy0xNC40LTMyLTMyLTMyaC0zMjBjLTE3LjYgMC0zMiAxNC40LTMyIDMyczE0LjQgMzIgMzIgMzJIMzg0djIxMy40NEw2Ny43MTIgODA0LjQ4Qy00LjczNiA5MjUuMTg0IDUxLjIgMTAyNCAxOTIgMTAyNGg2NDBjMTQwLjggMCAxOTYuNzM2LTk4Ljc1MiAxMjQuMjg4LTIxOS41MnpNMjQxLjAyNCA2NDBMNDQ4IDI5NS4wNFY2NGgxMjh2MjMxLjA0TDc4Mi45NzYgNjQwSDI0MS4wMjR6IiAgLz48L3N2Zz4=)](https://github.com/Kentico/.github/blob/main/SUPPORT.md#labs-limited-support)
[![CI: Build and Test](https://github.com/Kentico/xperience-by-kentico-news-feed/actions/workflows/ci.yml/badge.svg)](https://github.com/Kentico/xperience-by-kentico-news-feed/actions/workflows/ci.yml)

| Package                                     | NuGet                                                                                                                                                                                                         |
| ------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Kentico.Xperience.Labs.NewsFeed             | [![Kentico.Xperience.Labs.NewsFeed - NuGet Package](https://img.shields.io/nuget/v/Kentico.Xperience.Labs.NewsFeed.svg)](https://www.nuget.org/packages/Kentico.Xperience.Labs.NewsFeed)                         |
| Kentico.Xperience.Labs.NewsFeed.Admin       | [![Kentico.Xperience.Labs.NewsFeed.Admin - NuGet Package](https://img.shields.io/nuget/v/Kentico.Xperience.Labs.NewsFeed.Admin.svg)](https://www.nuget.org/packages/Kentico.Xperience.Labs.NewsFeed.Admin)       |

## Description

An administration page for Xperience by Kentico that shows news from one or more feeds, so users see it where they work.

Example uses:

- Kentico security advisories, Xperience releases, and community blog posts, for customers and partners. These feeds are included.
- News and insights from a digital agency, delivered into its clients' Xperience projects.
- Internal company news and updates.

Feeds:

- **Kentico feeds**: on by default, and you can turn each one off in settings.
- **[Headless channels](https://docs.kentico.com/x/xIWOD)**: marketers manage the news as content in Xperience. You map your content type's fields; the library builds the GraphQL query and checks the mapping against the channel's exported schema.
- **RSS and Atom feeds**: any public feed URL.
- **Custom sources**: implement `INewsFeedSource` to read from anything else.

On the page, users can:

- show one feed, or all feeds in one list by date
- filter items by tag, and jump to an item from a list grouped by month
- see which items are new and which they have opened, and mark all as read (kept per user, in the browser only)
- refresh the feeds, if their role has the `Update` permission

The library also caches feeds, sanitizes their HTML and links, and keeps a copy of each feed on disk to show when a source is down.

Limitations:

- Each site registers the page once, with its own name, category, and icon.
- New and opened marks do not follow a user to another browser.

## Screenshots

![Administration dashboard with the Headless channels and Product News (news feed) tiles outlined](https://raw.githubusercontent.com/Kentico/xperience-by-kentico-news-feed/main/images/screenshots/admin-dashboard.png)

![News Feed page with the feed dropdown open, showing new item counts](https://raw.githubusercontent.com/Kentico/xperience-by-kentico-news-feed/main/images/screenshots/admin-news-feed.png)

![All feeds view, with New badges and each card labelled by its feed](https://raw.githubusercontent.com/Kentico/xperience-by-kentico-news-feed/main/images/screenshots/admin-news-feed-all.png)

## Requirements

### Library Version Matrix

| Xperience Version | Library Version                                                      |
| ----------------- | -------------------------------------------------------------------- |
| >= 32.0.0         | 3.0.0 (`Kentico.Xperience.Labs.NewsFeed*` packages)                  |
| >= 31.2.1         | 1.0.0 - 2.0.0 (`Kentico.Xperience.NewsFeed*` packages, deprecated)   |

### Dependencies

- [ASP.NET Core 10.0](https://dotnet.microsoft.com/en-us/download)
- [Xperience by Kentico](https://docs.kentico.com)

### Other requirements

The server needs outbound internet access to load Kentico's feeds and other external feeds. To publish your own news from Xperience, you need a [headless channel](https://docs.kentico.com/x/nYWOD). The DancingGoat example in this repository reads three headless channels, Kentico's three RSS feeds, and a custom source.

## Package Installation

Add the package to your application using the .NET CLI

```powershell
dotnet add package Kentico.Xperience.Labs.NewsFeed.Admin
```

The `.Admin` package depends on the core package, `Kentico.Xperience.Labs.NewsFeed`, which has the service contracts and registration.

## Quick Start

To show only Kentico's feeds, call `builder.Services.AddNewsFeed(builder.Configuration);` in `Program.cs` and register the admin application (step 4). To add your own feed from a headless channel, follow all the steps.

1. Export your headless channel's GraphQL schema and embed it in your project ([Export the schema](https://github.com/Kentico/xperience-by-kentico-news-feed/blob/main/docs/Usage-Guide.md#export-the-schema)).

1. Register your feeds in `Program.cs`:

   ```csharp
   using Kentico.Xperience.Labs.NewsFeed;

   builder.Services.AddNewsFeed(builder.Configuration, feeds => feeds
       .AddGraphQL("news", source => source
           .Schema(typeof(Program).Assembly, "NewsFeed.news.graphql")
           .Root("acmeNewsItemCollection", args => args.Take(50).Sort("newsItemPublishedDate", descending: true))
           .Item("AcmeNewsItem", item => item
               .Heading("newsItemTitle")
               .DescriptionHtml("newsItemSummary")
               .PublishedAt("newsItemPublishedDate")
               .Tags("newsItemTags")))
       .AddRss("blog", rss => rss.Url("https://www.example.com/blog/rss")));
   ```

1. Add the settings of each headless channel feed to `appsettings.json`:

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

   Kentico's feeds need no settings. To turn one off, add it to `Feeds` with `"Enabled": false` ([Kentico feeds](https://github.com/Kentico/xperience-by-kentico-news-feed/blob/main/docs/Usage-Guide.md#kentico-feeds)).

1. Register the admin application (for example in `Program.cs`):

   ```csharp
   using Kentico.Xperience.Admin.Base;
   using Kentico.Xperience.Labs.NewsFeed.Admin;

   [assembly: UICategory("MyApp.Admin.NewsFeed.Category", "My Application", Icons.Cup, 100)]
   [assembly: UIApplication(
       "MyApp.Admin.NewsFeed.Application",
       typeof(NewsFeedTemplatePage),
       "news",
       "News Feed",
       "MyApp.Admin.NewsFeed.Category",
       Icons.Cup,
       "@kentico/xperience-labs-news-feed-admin/NewsFeed")]
   ```

1. Run the application, sign in to the administration, and open the **News Feed** application.

## Upgrading from Kentico.Xperience.NewsFeed

Version 3.0.0 moves the library to Kentico Labs names. It is a breaking change:

| What                        | Before (1.x, 2.0.0)                                            | Now (3.0.0)                                         |
| --------------------------- | -------------------------------------------------------------- | --------------------------------------------------- |
| NuGet packages              | `Kentico.Xperience.NewsFeed`, `Kentico.Xperience.NewsFeed.Admin` | `Kentico.Xperience.Labs.NewsFeed`, `Kentico.Xperience.Labs.NewsFeed.Admin` |
| Namespaces                  | `Kentico.Xperience.NewsFeed.*`                                 | `Kentico.Xperience.Labs.NewsFeed.*`                 |
| Feed data                   | your `INewsFeedService` implementation                         | `AddNewsFeed(configuration, feeds => …)`: headless channel mapping, RSS, or `INewsFeedSource` |
| Configuration section       | `Kentico:NewsFeed`                                             | `KenticoLabsNewsFeed:Feeds:<feed name>`             |
| Admin client template path  | `@kentico/xperience-integrations-news-feed-web-admin/NewsFeed` | `@kentico/xperience-labs-news-feed-admin/NewsFeed`  |
| Minimum Xperience version   | 31.2.1                                                         | 32.0.0                                              |

See [Upgrading from Kentico.Xperience.NewsFeed](https://github.com/Kentico/xperience-by-kentico-news-feed/blob/main/docs/Usage-Guide.md#upgrading-from-kenticoxperiencenewsfeed) for the steps.

## Full Instructions

View the [Usage Guide](https://github.com/Kentico/xperience-by-kentico-news-feed/blob/main/docs/Usage-Guide.md) for more detailed instructions.

## Contributing

To see the guidelines for Contributing to Kentico open source software, please see [Kentico's `CONTRIBUTING.md`](https://github.com/Kentico/.github/blob/main/CONTRIBUTING.md) for more information and follow the [Kentico's `CODE_OF_CONDUCT`](https://github.com/Kentico/.github/blob/main/CODE_OF_CONDUCT.md).

Instructions and technical details for contributing to **this** project can be found in [Contributing Setup](https://github.com/Kentico/xperience-by-kentico-news-feed/blob/main/docs/Contributing-Setup.md).

## License

Distributed under the MIT License. See [`LICENSE.md`](https://github.com/Kentico/xperience-by-kentico-news-feed/blob/main/LICENSE.md) for more information.

## Support

[![Kentico Labs](https://img.shields.io/badge/Kentico_Labs-grey?labelColor=orange&logo=data:image/svg+xml;base64,PHN2ZyBjbGFzcz0ic3ZnLWljb24iIHN0eWxlPSJ3aWR0aDogMWVtOyBoZWlnaHQ6IDFlbTt2ZXJ0aWNhbC1hbGlnbjogbWlkZGxlO2ZpbGw6IGN1cnJlbnRDb2xvcjtvdmVyZmxvdzogaGlkZGVuOyIgdmlld0JveD0iMCAwIDEwMjQgMTAyNCIgdmVyc2lvbj0iMS4xIiB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciPjxwYXRoIGQ9Ik05NTYuMjg4IDgwNC40OEw2NDAgMjc3LjQ0VjY0aDMyYzE3LjYgMCAzMi0xNC40IDMyLTMycy0xNC40LTMyLTMyLTMyaC0zMjBjLTE3LjYgMC0zMiAxNC40LTMyIDMyczE0LjQgMzIgMzIgMzJIMzg0djIxMy40NEw2Ny43MTIgODA0LjQ4Qy00LjczNiA5MjUuMTg0IDUxLjIgMTAyNCAxOTIgMTAyNGg2NDBjMTQwLjggMCAxOTYuNzM2LTk4Ljc1MiAxMjQuMjg4LTIxOS41MnpNMjQxLjAyNCA2NDBMNDQ4IDI5NS4wNFY2NGgxMjh2MjMxLjA0TDc4Mi45NzYgNjQwSDI0MS4wMjR6IiAgLz48L3N2Zz4=)](https://github.com/Kentico/.github/blob/main/SUPPORT.md#labs-limited-support)

This project has **Kentico Labs limited support**.

See [`SUPPORT.md`](https://github.com/Kentico/.github/blob/main/SUPPORT.md#labs-limited-support) for more information.

For any security issues see [`SECURITY.md`](https://github.com/Kentico/.github/blob/main/SECURITY.md).
