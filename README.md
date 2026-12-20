# Xperience by Kentico Labs: News Feed

[![Kentico Labs](https://img.shields.io/badge/Kentico_Labs-grey?labelColor=orange&logo=data:image/svg+xml;base64,PHN2ZyBjbGFzcz0ic3ZnLWljb24iIHN0eWxlPSJ3aWR0aDogMWVtOyBoZWlnaHQ6IDFlbTt2ZXJ0aWNhbC1hbGlnbjogbWlkZGxlO2ZpbGw6IGN1cnJlbnRDb2xvcjtvdmVyZmxvdzogaGlkZGVuOyIgdmlld0JveD0iMCAwIDEwMjQgMTAyNCIgdmVyc2lvbj0iMS4xIiB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciPjxwYXRoIGQ9Ik05NTYuMjg4IDgwNC40OEw2NDAgMjc3LjQ0VjY0aDMyYzE3LjYgMCAzMi0xNC40IDMyLTMycy0xNC40LTMyLTMyLTMyaC0zMjBjLTE3LjYgMC0zMiAxNC40LTMyIDMyczE0LjQgMzIgMzIgMzJIMzg0djIxMy40NEw2Ny43MTIgODA0LjQ4Qy00LjczNiA5MjUuMTg0IDUxLjIgMTAyNCAxOTIgMTAyNGg2NDBjMTQwLjggMCAxOTYuNzM2LTk4Ljc1MiAxMjQuMjg4LTIxOS41MnpNMjQxLjAyNCA2NDBMNDQ4IDI5NS4wNFY2NGgxMjh2MjMxLjA0TDc4Mi45NzYgNjQwSDI0MS4wMjR6IiAgLz48L3N2Zz4=)](https://github.com/Kentico/.github/blob/main/SUPPORT.md#labs-limited-support)
[![CI: Build and Test](https://github.com/Kentico/xperience-by-kentico-news-feed/actions/workflows/ci.yml/badge.svg)](https://github.com/Kentico/xperience-by-kentico-news-feed/actions/workflows/ci.yml)

| Package                                     | NuGet                                                                                                                                                                                                         |
| ------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Kentico.Xperience.Labs.NewsFeed             | [![Kentico.Xperience.Labs.NewsFeed - NuGet Package](https://img.shields.io/nuget/v/Kentico.Xperience.Labs.NewsFeed.svg)](https://www.nuget.org/packages/Kentico.Xperience.Labs.NewsFeed)                         |
| Kentico.Xperience.Labs.NewsFeed.Admin       | [![Kentico.Xperience.Labs.NewsFeed.Admin - NuGet Package](https://img.shields.io/nuget/v/Kentico.Xperience.Labs.NewsFeed.Admin.svg)](https://www.nuget.org/packages/Kentico.Xperience.Labs.NewsFeed.Admin)       |

## Description

An experimental integration to deliver news directly into the Xperience administration.

This project is an example of using [headless channels and content in Xperience by Kentico](https://docs.kentico.com/x/xIWOD) to drive experiences and messaging into channels that were traditionally difficult to reach, while keeping the marketer in control of what's delivered. Contrast this with technologies like RSS feeds or developer-designed HTTP APIs - both of which are often data dumps or based on business rules that aren't very flexible.

Example uses:

- An always up to date list of news about Xperience by Kentico for customers and partners.
- News and insights from a digital agency, delivered into their client's Xperience projects.
- Internal "intranet"-style company updates and news.

The library adds an administration page that shows a news feed. You supply the feed data by implementing `INewsFeedService`. The DancingGoat example in this repository reads the feed from an Xperience headless channel with GraphQL.

Limitations:

- The library does not fetch feed data itself; you write the `INewsFeedService` implementation (the DancingGoat example is a starting point).
- The page shows one feed. Each site registers the page once, with its own name, category, and icon.

## Screenshots

![News Feed highlighted in the Xperience administration dashboard](./images/administration-dashboard-news-feed-highlight.jpg)

![News Feed administration page](./images/administration-news-feed.jpg)

![News Feed headless item editing](./images/news-feed-headless-item-edit.jpg)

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

This integration can serve news content from any source, but it is designed to work with [Xperience by Kentico headless channels](https://docs.kentico.com/x/nYWOD). The DancingGoat example in this repository includes a headless channel and a headless item for a news feed.

## Package Installation

Add the package to your application using the .NET CLI

```powershell
dotnet add package Kentico.Xperience.Labs.NewsFeed.Admin
```

The `.Admin` package depends on the core package, `Kentico.Xperience.Labs.NewsFeed`, which has the service contracts and registration.

## Quick Start

1. Implement `INewsFeedService`. A working example is [examples/DancingGoat/Services/NewsFeedGraphqlService.cs](./examples/DancingGoat/Services/NewsFeedGraphqlService.cs).

1. Register the services in `Program.cs`:

   ```csharp
   using Kentico.Xperience.Labs.NewsFeed;

   builder.Services.AddNewsFeed<YourNewsFeedService>(builder.Configuration);
   ```

1. Add the `KenticoLabsNewsFeed` section to `appsettings.json`:

   ```json
   "KenticoLabsNewsFeed": {
     "EndpointUrl": "https://<your-headless-endpoint>/graphql/<channel-guid>",
     "FeedItemId": "<headless-item-guid>",
     "BearerToken": "<headless-api-key>",
     "CacheDurationMinutes": 5
   }
   ```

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
| `AddNewsFeed<T>()` namespace | `Microsoft.Extensions.DependencyInjection`                    | `Kentico.Xperience.Labs.NewsFeed`                   |
| Configuration section       | `Kentico:NewsFeed`                                             | `KenticoLabsNewsFeed`                               |
| Admin client template path  | `@kentico/xperience-integrations-news-feed-web-admin/NewsFeed` | `@kentico/xperience-labs-news-feed-admin/NewsFeed`  |
| Minimum Xperience version   | 31.2.1                                                         | 32.0.0                                              |

See [Upgrading from Kentico.Xperience.NewsFeed](./docs/Usage-Guide.md#upgrading-from-kenticoxperiencenewsfeed) for the steps.

## Full Instructions

View the [Usage Guide](./docs/Usage-Guide.md) for more detailed instructions.

## Contributing

To see the guidelines for Contributing to Kentico open source software, please see [Kentico's `CONTRIBUTING.md`](https://github.com/Kentico/.github/blob/main/CONTRIBUTING.md) for more information and follow the [Kentico's `CODE_OF_CONDUCT`](https://github.com/Kentico/.github/blob/main/CODE_OF_CONDUCT.md).

Instructions and technical details for contributing to **this** project can be found in [Contributing Setup](./docs/Contributing-Setup.md).

## License

Distributed under the MIT License. See [`LICENSE.md`](./LICENSE.md) for more information.

## Support

[![Kentico Labs](https://img.shields.io/badge/Kentico_Labs-grey?labelColor=orange&logo=data:image/svg+xml;base64,PHN2ZyBjbGFzcz0ic3ZnLWljb24iIHN0eWxlPSJ3aWR0aDogMWVtOyBoZWlnaHQ6IDFlbTt2ZXJ0aWNhbC1hbGlnbjogbWlkZGxlO2ZpbGw6IGN1cnJlbnRDb2xvcjtvdmVyZmxvdzogaGlkZGVuOyIgdmlld0JveD0iMCAwIDEwMjQgMTAyNCIgdmVyc2lvbj0iMS4xIiB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciPjxwYXRoIGQ9Ik05NTYuMjg4IDgwNC40OEw2NDAgMjc3LjQ0VjY0aDMyYzE3LjYgMCAzMi0xNC40IDMyLTMycy0xNC40LTMyLTMyLTMyaC0zMjBjLTE3LjYgMC0zMiAxNC40LTMyIDMyczE0LjQgMzIgMzIgMzJIMzg0djIxMy40NEw2Ny43MTIgODA0LjQ4Qy00LjczNiA5MjUuMTg0IDUxLjIgMTAyNCAxOTIgMTAyNGg2NDBjMTQwLjggMCAxOTYuNzM2LTk4Ljc1MiAxMjQuMjg4LTIxOS41MnpNMjQxLjAyNCA2NDBMNDQ4IDI5NS4wNFY2NGgxMjh2MjMxLjA0TDc4Mi45NzYgNjQwSDI0MS4wMjR6IiAgLz48L3N2Zz4=)](https://github.com/Kentico/.github/blob/main/SUPPORT.md#labs-limited-support)

This project has **Kentico Labs limited support**.

See [`SUPPORT.md`](https://github.com/Kentico/.github/blob/main/SUPPORT.md#labs-limited-support) for more information.

For any security issues see [`SECURITY.md`](https://github.com/Kentico/.github/blob/main/SECURITY.md).
