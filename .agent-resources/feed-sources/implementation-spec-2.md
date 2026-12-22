# Slice 2: schema-driven GraphQL source and feed pipeline

Scope: decisions 1–3, 6, and 7 in `PLAN.md`, for any number of feeds. The UI stays single-feed: the page shows the first feed until slice 3. Unread state is slice 4.

## Core package

1. **Schema model** (`Schema/`, internal)
   - `GraphQLSchemaReader`: parses SDL with `HotChocolate.Language` into `SchemaModel` (object types → fields → type ref with list/non-null, arguments; root query fields). Nothing else from HotChocolate leaks past this class.
   - `SchemaModel` is cached per feed (`Lazy<T>`) and read from an embedded resource on first use.
   - Reads object types, interfaces (and their implementers), unions, input types (for `sort`/`where`), enums, scalars, and root query fields with arguments.
   - Test schemas: real exports of the DancingGoat channels in "DancingGoat sample feeds" (`PLAN.md`), copied into the test project. No hand-written fixtures. Until a channel exists, its shape is not covered.
2. **Mapping builder** (public): `GraphQLFeedSourceBuilder` with `Schema`, `Root`, `Feed`, `Item`, as in `PLAN.md`.
   - On first use it validates names against the schema. A failure throws `NewsFeedMappingException` naming the feed, type, field, and up to three closest names (Levenshtein).
   - Supports every shape in "Supported schema shapes" in `PLAN.md`: single-item and collection roots, `Items` paths through objects and collections (with arguments per step), one `Item(typeName, …)` per union or interface member, interface-only mapping, and dotted paths into nested objects and lists (first element).
   - Arguments (`Variable`, `Take`, `Skip`, `Sort`, `Where`, `Language`) are checked against the field's arguments and input types: a wrong filter field fails like a wrong field name.
   - Collection types (`items: [T]`) are unwrapped automatically. `_Tag` selects `title` and `name`; `_ContentItemAsset` and `_Asset` select `path`; `_WebPage` selects `url`.
   - Item ID always comes from `_system.id`. Published date falls back to `_system.firstPublished` when not mapped.
   - New optional item field `Image` (`NewsFeedItemData.ImageUrl`): asset `path` is resolved against the endpoint origin when relative and kept when absolute.
3. **Query generator** (internal): builds one query from the validated mapping. Every argument value is sent as a typed variable (`$v0: UUID`, `$v1: _AcmeReleaseNoteFilter`), never inlined. Inline fragments are added for union and interface members. The query is built once per feed and kept. Snapshot tests per sample channel.
4. **Response mapper** (internal): `JsonElement` walk driven by the same mapping. Union members are matched by `__typename`, which the generator adds. A missing or null value maps to empty, and items of unmapped types are skipped. A GraphQL `errors` array or a non-2xx status throws `NewsFeedSourceException`.
5. **Sources**: `INewsFeedSource`, `NewsFeedSourceContext` (feed name, settings, `HttpClient`), and the built-in `GraphQLFeedSource`.
   - Built-in RSS source, `AddRss("xbyk-security", rss => rss.Url("https://docs.kentico.com/feeds/xbyk-security.xml"))`: RSS 2.0, plus Atom since it costs little. Read with `System.Xml.Linq`, so no new package.
     - Mapping: `title` → heading (trimmed; CDATA in the docs feeds is padded with whitespace), `description` or `content:encoded` → `DescriptionHtml`, `link` → CTA URL with a configurable label (default "Read more"), `pubDate` → published date, `category` → tags.
     - ID: `guid` when present, otherwise `link`, otherwise a hash of title and date. The releases feed has no `guid`, and its `link` values are unique.
     - Dates: RFC 822 with tolerant parsing. The community blog writes `Wed, 02 Dec 2026 07:00:00 Z`, which needs a fallback. An unparseable date maps to null and never fails the feed.
     - Feed title and description come from `channel` unless configuration sets `DisplayName`.
     - Option `MaxItems` (default 50), since the releases feed has about 165 items. Applies to every source, not only RSS.
     - Tests use trimmed copies of the three real feeds (a few items each, saved 2026-12-20).
6. **Pipeline**: the library's `NewsFeedService : INewsFeedService` runs memory cache → source → last good copy (`App_Data/NewsFeed/{feed}/feed.json`) → sets `Id` and `FeedName`.
   - It returns `NewsFeedFetchResult` per feed. The new `IReadOnlyList<NewsFeedFetchResult> GetFeedsAsync(bool forceRefresh, ct)` loads feeds in parallel.
   - `LastGoodCopyNewsFeedService` is folded into the pipeline. A forced refresh skips the memory cache but keeps it.
   - Sanitization moves from the page into the pipeline, so every caller gets clean data.
7. **Options**: `NewsFeedOptions` → `Feeds: Dictionary<string, NewsFeedSettings>` + `LastGoodCopyEnabled`. Validated on start:
   - every registered feed has settings
   - feed names are `[a-z0-9-]+`, since they are used in paths
   - GraphQL feeds have an absolute `EndpointUrl` and a `BearerToken`
8. **HTTP**: one named client per feed, plus `Microsoft.Extensions.Http.Resilience` (standard handler: timeout, retry). This adds a package; check that its version works with Xperience's `Microsoft.Extensions.*` versions.

## Removed

- `AddNewsFeed<T>()`, and `INewsFeedService` as a site extension point
- `NewsFeedOptions.EndpointUrl`, `FeedItemId`, `BearerToken`, `CacheDurationMinutes` (moved per feed)

## Admin package

- `NewsFeedTemplatePage` calls `GetFeedsAsync` and shows the first feed. Sanitization is removed from here (moved to the pipeline). The page and client contract otherwise stay the same until slice 3.

## DancingGoat

- Content model and channels as in "DancingGoat sample feeds" (`PLAN.md`). The user creates the first headless channel and headless item type in the CI repository to set the pattern. The rest copy it, and reusable types are created through the management MCP. Commit `App_Data/CIRepository` changes with the code.
- Export each channel's schema into `examples/DancingGoat/NewsFeed/{feed}.graphql` (embedded resource) and copy it into the test project.
- Delete `NewsFeedGraphqlService.cs`. Its synthetic items become `PreviewFeedSource : INewsFeedSource`, registered as the `preview` feed.
- `Program.cs` registers all seven feeds; settings go in `appsettings.json`, API keys in user secrets (one per channel).
- Update `dancinggoat-overlay.md`.

## Tests

- Schema reader against the DancingGoat schema
- Mapping validation: good mappings for every shape pass; a misspelled field, type, argument, or filter field fails with suggestions
- Query generator snapshots: one per sample channel (`product-news`, `articles`, `events`, `product-updates`)
- RSS: the three saved feeds, an Atom file, missing `guid`, padded CDATA, `Z` dates, bad XML
- Response mapper: full response, missing fields, `errors`, non-2xx
- Pipeline: cache hit, forced refresh, failure with and without a last good copy, parallel feeds where one fails
- Options validation
- e2e: the existing `news-feed.spec.ts` still passes

## Docs

- `README.md` quick start and `docs/Usage-Guide.md`: export the schema, embed it, map it, configure feeds, and write a custom source. Replace the "Implementing `INewsFeedService`" section.

## Out of scope

- Showing `ImageUrl` in cards (slice 3 decides)
- A **Check source** action (`PLAN.md`, "Schema import at runtime")
