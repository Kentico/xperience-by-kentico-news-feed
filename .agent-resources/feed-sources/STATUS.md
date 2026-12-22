# Feed sources: status

## Done (slice 1, `feat/feed-hardening`)

- Server-side sanitization of item HTML and CTA URLs (`NewsFeedContentSanitizer`; slice 2 moved it into the pipeline)
- Preview settings moved from `NewsFeedOptions` to the sample (`DancingGoatNewsFeedPreview`)
- Last good copy on disk with a warning bar when the data is stale (slice 2 folded `LastGoodCopyNewsFeedService` into the pipeline, one copy per feed)
- Sample: a forced refresh no longer drops the memory cache before it fetches
- Admin UI: tag filter (any selected tag)

## Done (sample data)

- Channels `EventsFeed`, `ProductUpdatesFeed`; `NewsFeed` reused. Type `DancingGoat.FeedItem` assigned to all three. Taxonomy `FeedTopics` with six tags.
- 12 seeded feed items plus the user's example item, in the CI repository.
- Preview API keys per channel in DancingGoat `appsettings.json` (`KenticoLabsNewsFeed:Feeds`).
- `NewsFeedDevSetup.cs` (Development and CI, loopback only): `POST /dev/news-feed/keys` stores the hash of each configured key (Xperience keeps `Base64(SHA256(key))`), so the committed keys work in any database; `POST /dev/news-feed/seed[?replace=true]` creates the sample items with the internal `IHeadlessItemManagerFactory`.
- Schemas exported to `examples/DancingGoat/NewsFeed/{feed}.graphql` with `scripts/Export-GraphQLSchema.cs` (HotChocolate introspection client). The three are identical: each channel allows only `DancingGoat.FeedItem`. They include unions and reusable field schema interfaces (through `DancingGoat.ProductCoffee`).
- Playwright `admin-setup` project calls `POST /dev/news-feed/keys` (`tests/e2e/admin/feed-keys.setup.ts`), so CI e2e runs get valid keys.

## Done (slice 2)

- Builder API: `AddNewsFeed(configuration, feeds => feeds.AddGraphQL(name, …).AddRss(name, …).AddSource<T>(name))`. Feed names `[a-z0-9-]+`, duplicates rejected.
- GraphQL source: SDL read with HotChocolate.Language into an internal `SchemaModel`; mapping compiled once per feed on first fetch. Collection roots, single-item roots with `Feed().Items(path)`, union members, interface fragments, union branches in value paths, `_Tag`, `_ContentItemAsset` (resolved against the endpoint origin), `_WebPage`. Arguments sent as typed variables; literal sort/where checked against input types and enums. Errors name feed, type, field, and up to 3 closest names (Levenshtein).
- RSS 2.0 and Atom source (`System.Xml.Linq`, DTD prohibited, tolerant RFC 822 dates).
- Pipeline `NewsFeedService`: memory cache, fetch, sanitize (now also `ImageUrl`), derived IDs, newest first, `MaxItems`, `DisplayName`/`Description` overrides, last good copy per feed (`App_Data/NewsFeed/{feed}/feed.json`, file version 2); `GetFeedsAsync` runs feeds in parallel. One named `HttpClient` per feed with `AddStandardResilienceHandler` (Microsoft.Extensions.Http.Resilience 10.11.1).
- Options validation (`IValidateOptions`, on start): unknown config feeds fail; GraphQL needs absolute `EndpointUrl` and `BearerToken`; RSS needs `EndpointUrl` only without `Url()`; custom sources need nothing (spec deviation: settings optional for non-GraphQL feeds).
- DancingGoat: `NewsFeedServiceCollectionExtensions.cs` registers 3 headless feeds, 3 RSS feeds, `preview` (`PreviewFeedSource`); schemas embedded; `NewsFeedGraphqlService.cs` and the old top-level settings removed.
- Tests: 68 unit tests (schema reader, mapping validation, query snapshot `Fixtures/dancinggoat.query.graphql`, response mapping, RSS/Atom, pipeline, validation). The test project embeds the sample's `product-news.graphql` by link, not a copy. RSS fixtures are trimmed copies of the real feeds' shapes (docs security, docs releases, community blog with BOM and `Z` dates).

## Done (slice 3)

- Admin page: template properties list the feeds (name, `DisplayName` or name); `LoadFeed({ feedName })` per feed, called in parallel by the client, no notifications; `RefreshFeed({ feedName })` refreshes one feed or all (empty name) with one notification. Unknown feed names return an error notification.
- Client: feed dropdown (admin `Select`; All feeds + one option per feed with item count or failure status, destructive styling on failure; replaced a first-try list that pushed the items below the fold), **All feeds** merged by date with the feed name beside each card's date (feed name and date left, tags right, one row; up to 3 tags, filter tags first, then a +N tag with the rest in its tooltip), `MaxItemsInAll` per feed, per-view warning bars, **Refresh all feeds** in All feeds, card images, item IDs as React keys. Sidebar header (dropdown) and Refresh stay fixed; tags and contents scroll together. The description sits at the top of the content pane (no sidebar shift on switch); a feed or tag change scrolls both panes to the top.
- `NewsFeedSettings.MaxItemsInAll` (DancingGoat: 10 for `xbyk-releases`).
- e2e: switch between feeds and All feeds, refresh all, tag filter (7 pass). README screenshots now come from `npm run screenshots` (`admin-news-feed`, `admin-news-feed-all`); the old hand-made page and headless item images were removed.
- Usage guide: restored the slice 2 sections (Quick Start, Feeds, Configuration reference), which the slice 2 commit had dropped, and added the display section and `MaxItemsInAll`.
- Checked in the running admin: all 7 feeds load (RSS live), refresh one and all, `MaxItemsInAll` caps releases at 10, a broken key shows "Showing saved copy" with the warning bar only in that feed's view.

## Done (slice 4)

- Admin page sends `userKey` (HMAC-SHA256 of the user GUID with `CMSHashStringSalt`).
- Client state per feed and user in local storage (`kentico-labs-news-feed:{feed}:{userKey}`, version 3): `lastSeenUtc`, hashed `seenIds` and `readIds` (1,000 max each), pruned to the feed's items after a good load; keys of unregistered feeds removed; `storage` events sync tabs. First visit: `FirstVisitNewItemDays` back (setting, default 30, 0 = all new).
- Seen after 1 s in view (`useSeenOnView`); read when the call to action is opened (or seen, without one). New badge (fades out), "✓ Opened", "N new" in the dropdown, dot and ring in the table of contents, **Mark all as read** (waits for every feed in All feeds).
- Sample: `PreviewFeedSource` dates from the start of the UTC day.
- e2e: seen in view, read on call to action, Mark all as read (10 pass, twice).

## Done (3.0.0-prerelease-1)

- Slices 1 to 4 merged (PR 8, `a78bb61`).
- Kentico's RSS feeds registered by default (`KenticoFeeds.cs`), after the site's feeds; default settings applied before the configuration is bound, so a site overrides single values. `NewsFeedSettings.Enabled` turns any feed off. At least one feed must be enabled.
- DancingGoat no longer registers or configures the three RSS feeds.
- README uses absolute links and images, because nuget.org shows it.

## Open checks

- Date fields: Xperience stores `DateTime` values without their `Kind` and the GraphQL API returns them with the server's offset (a seeded `09:00Z` comes back `09:00-05:00`). The mapper parses offsets and stores UTC.
- CI is off for Management API changes by design (avoids deadlocks and contention): after each set of MCP changes, run `--kxp-ci-store`. `--kxp-ci-store` rewrites every file with CRLF line endings; restore files whose only change is line endings.
- Keys in `appsettings.json` are preview ("DEVELOPMENT") keys: they return drafts too. Add a published key per channel later.
- e2e runs fetch the RSS feeds from the internet; the tests do not depend on their content, but an offline CI run shows those feeds as failed.
- No unit tests for `NewsFeedTemplatePage` (no admin test project); covered by e2e.
- `OnSigningOut` not needed: state is scoped by user key
- Not checked: the red (destructive) style of a failed feed in the dropdown; the "Opened" mark and table of contents ring were checked only by e2e attributes and one screenshot

## Next

- Publish `3.0.0-prerelease-1`, test it in a separate project, then clear `VersionSuffix` and publish 3.0.0.
- Later: published API keys per channel; version targeting (see PLAN.md)

## Pending decisions

- None
