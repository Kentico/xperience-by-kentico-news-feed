# Feed sources: status

## Done (slice 1, `feat/feed-hardening`)

- Server-side sanitization of item HTML and CTA URLs (`NewsFeedContentSanitizer`, applied in `NewsFeedTemplatePage`)
- Preview settings moved from `NewsFeedOptions` to the sample (`DancingGoatNewsFeedPreview`)
- Last good copy: `LastGoodCopyNewsFeedService` wraps the site's service and saves to `App_Data/NewsFeed/default/feed.json`; the page shows a warning bar when the data is stale
- Sample: a forced refresh no longer drops the memory cache before it fetches
- Admin UI: tag filter (any selected tag)

## Done (sample data)

- Channels `EventsFeed`, `ProductUpdatesFeed`; `NewsFeed` reused. Type `DancingGoat.FeedItem` assigned to all three. Taxonomy `FeedTopics` with six tags.
- 12 seeded feed items plus the user's example item, in the CI repository.
- Preview API keys per channel in DancingGoat `appsettings.json` (`KenticoLabsNewsFeed:Feeds`).
- `NewsFeedDevSetup.cs` (Development and CI, loopback only): `POST /dev/news-feed/keys` stores the hash of each configured key (Xperience keeps `Base64(SHA256(key))`), so the committed keys work in any database; `POST /dev/news-feed/seed[?replace=true]` creates the sample items with the internal `IHeadlessItemManagerFactory`.
- Schemas exported to `examples/DancingGoat/NewsFeed/{feed}.graphql` with `scripts/Export-GraphQLSchema.cs` (HotChocolate introspection client). The three are identical: each channel allows only `DancingGoat.FeedItem`. They include unions and reusable field schema interfaces (through `DancingGoat.ProductCoffee`). Not yet embedded or copied into the test project (slice 2).
- Playwright `admin-setup` project calls `POST /dev/news-feed/keys` (`tests/e2e/admin/feed-keys.setup.ts`), so CI e2e runs get valid keys.

## Done (slice 2)

- Builder API: `AddNewsFeed(configuration, feeds => feeds.AddGraphQL(name, …).AddRss(name, …).AddSource<T>(name))`. Feed names `[a-z0-9-]+`, duplicates rejected.
- GraphQL source: SDL read with HotChocolate.Language into an internal `SchemaModel`; mapping compiled once per feed on first fetch. Collection roots, single-item roots with `Feed().Items(path)`, union members, interface fragments, union branches in value paths, `_Tag`, `_ContentItemAsset` (resolved against the endpoint origin), `_WebPage`. Arguments sent as typed variables; literal sort/where checked against input types and enums. Errors name feed, type, field, and up to 3 closest names (Levenshtein).
- RSS 2.0 and Atom source (`System.Xml.Linq`, DTD prohibited, tolerant RFC 822 dates).
- Pipeline `NewsFeedService`: memory cache, fetch, sanitize (now also `ImageUrl`), derived IDs, newest first, `MaxItems`, `DisplayName`/`Description` overrides, last good copy per feed (`App_Data/NewsFeed/{feed}/feed.json`, file version 2); `GetFeedsAsync` runs feeds in parallel. One named `HttpClient` per feed with `AddStandardResilienceHandler` (Microsoft.Extensions.Http.Resilience 10.11.1).
- Options validation (`IValidateOptions`, on start): unknown config feeds fail; GraphQL needs absolute `EndpointUrl` and `BearerToken`; RSS needs `EndpointUrl` only without `Url()`; custom sources need nothing (spec deviation: settings optional for non-GraphQL feeds).
- Admin page shows the first registered feed (`product-news`); slice 3 adds the switch.
- DancingGoat: `NewsFeedServiceCollectionExtensions.cs` registers 3 headless feeds, 3 RSS feeds, `preview` (`PreviewFeedSource`); schemas embedded; `NewsFeedGraphqlService.cs` and the old top-level settings removed.
- Tests: 68 unit tests (schema reader, mapping validation, query snapshot `Fixtures/dancinggoat.query.graphql`, response mapping, RSS/Atom, pipeline, validation). The test project embeds the sample's `product-news.graphql` by link, not a copy. RSS fixtures are trimmed copies of the real feeds' shapes (docs security, docs releases, community blog with BOM and `Z` dates).
- Checked: generated query runs without errors on all 3 channels; e2e admin-setup + admin-tests pass (5); the page saved `product-news` with mapped CTA page URLs, tags, and image URLs.

## Open checks

- Date fields: Xperience stores `DateTime` values without their `Kind` and the GraphQL API returns them with the server's offset (a seeded `09:00Z` comes back `09:00-05:00`).  The mapper parses offsets and stores UTC.
- CI is off for Management API changes by design (avoids deadlocks and contention): after each set of MCP changes, run `--kxp-ci-store`. `--kxp-ci-store` rewrites every file with CRLF line endings; restore files whose only change is line endings.
- Keys in `appsettings.json` are preview ("DEVELOPMENT") keys: they return drafts too. Add a published key per channel later.
- Tag filter and stale warning not yet checked in a running admin
- RSS feeds and `preview` not fetched live yet: the page shows only the first feed until slice 3
- `.gitignore` pattern fixed to `**/App_Data/NewsFeed/` (slice 1's root-anchored pattern did not match `examples/DancingGoat`)
- `OnSigningOut` on the `Xperience.Application` cookie scheme not tried (not needed if unread state is scoped by user key)

## Next

- Slice 3: multi-feed UI (feed switch, **All feeds**)
- Slice 4: unread state (hashed user key)

## Pending decisions

- None
