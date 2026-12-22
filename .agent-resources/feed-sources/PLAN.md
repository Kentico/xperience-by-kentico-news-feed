# Feed sources: schema-driven mapping, multiple feeds, unread state

Design for enhancements 5, 6, and 7 from the December 2026 review. The library owns everything except the shape of the source's content model, which the developer supplies as an exported schema plus a short mapping.

## Problem

- The GraphQL query depends on how the source headless channel models its content. No reliable way exists to ship content type definitions in a NuGet package, so the content model stays the source's choice.
- Today each site copies `NewsFeedGraphqlService` (about 300 lines): HTTP, auth, memory cache, error handling, response classes, query, and mapping. Only the mapping is specific to the site.
- Items have no ID, so unread state and de-duplication have nothing stable to key on.

## Decisions

| # | Decision | Date |
| --- | --- | --- |
| 1 | No backwards compatibility: the next release can break the API. Sites stop implementing `INewsFeedService`. | 2026-12-20 |
| 2 | The GraphQL source ships in the core package. Other sources plug in through `INewsFeedSource`; RSS is built in (decision 9). | 2026-12-20 |
| 3 | Mapping is driven by a schema file the developer exports, not by runtime introspection (see below). | 2026-12-20 |
| 4 | Unread state lives in browser local storage, keyed by a salted hash of the user GUID. Nothing is cleared on sign-out. | 2026-12-20 |
| 5 | Multi-feed UI: one feed at a time with a feed switch; optional **All feeds** view (see "Multiple feeds"). | 2026-12-20 |
| 6 | Use HotChocolate's parser with no fallback: Xperience builds the headless endpoint with the same libraries, so they stay consistent across versions. Fix this library if the API changes. | 2026-12-20 |
| 7 | Support every shape an Xperience headless channel schema can generate; do not force a content model (see "Supported schema shapes"). | 2026-12-20 |
| 8 | No schema import in the admin UI (see "Schema import at runtime"). | 2026-12-20 |
| 9 | Built-in RSS source in the core package, needed for the DancingGoat sample (Xperience security advisories, Xperience releases, community blog). | 2026-12-20 |
| 10 | Sample: one headless channel per feed (permissions are per channel). Each channel's root headless items are the feed items, through one shared headless content type, `DancingGoat.FeedItem`. Shape variety comes from its linked-content fields. The existing `NewsFeed` channel keeps the single-item root shape. | 2026-12-20 |
| 11 | Kentico's three RSS feeds (`xbyk-security`, `xbyk-releases`, `community-blog`) are registered by default, after the site's feeds. `Enabled: false` in a feed's settings turns it off; it works for every feed. A site feed with the same name replaces the default. | 2026-12-22 |

## Schema file (mapping, 6)

The developer exports the headless channel's schema (SDL) from an environment where introspection is on (local, dev, UAT) and adds it to the .NET project as an embedded resource. It is compiled into the assembly, parsed once on first use, and cached as an in-memory model. No production source needs introspection on.

```xml
<EmbeddedResource Include="NewsFeed\product-news.graphql" LogicalName="NewsFeed.product-news.graphql" />
```

The repository already has an exported schema (`.agent-resources/admin-ui/dancing-goat-schema.graphql`). The DancingGoat sample moves it into the project.

**Parser:** `HotChocolate.Language` (`Utf8GraphQLParser`), already a dependency of `Kentico.Xperience.WebApp`. Xperience generates the headless endpoint's schema with the same HotChocolate libraries, so the parser always matches. The code that uses it sits behind one internal class.

What the schema gives the library:

1. **Query generation.** The developer maps fields by name and never writes the query. The library builds it from the mapping and the schema. It knows that a collection field such as `newsFeedHeadlessItemNewsItemContents` needs `{ items { … } }`, that a taxonomy field such as `newsItemContentTags` returns `TaxonomyTag { name title }`, and that the root field takes `id: UUID!`.
2. **Validation on first use.** Each mapped name is checked against the schema. A wrong name fails with a message that names the type, the bad field, and the closest valid fields. This happens once, when the schema is parsed, not on every fetch.
3. **Typed values.** Each field's GraphQL type (`DateTime`, `String`, list) decides how its value is read, so the mapping needs no type hints.

Schema drift: the generated query selects only mapped fields, so changes to unmapped fields (added fields, new content types) never break it. Only a removed or renamed mapped field breaks it: then GraphQL returns an error naming that field, the fetch fails, the last good copy shows, and the log names the field and says to export the schema again and update the mapping.

### Schema import at runtime

Considered: a page in the admin app that imports a schema and stores it on the file system. Not planned, because it would not fix drift. Drift only matters when a mapped field changes, and then the C# mapping must change too, which needs a deploy anyway. A runtime import only pays off together with a runtime mapping editor (no-code feeds). That would need durable shared storage: the file system is per instance in web farms and is lost in ephemeral containers, and the database is ruled out.

Possible later, with no storage: a **Check source** action for administrators. It runs introspection on the live endpoint, where allowed, and lists mapped fields missing from it.

### Supported schema shapes

From "Retrieve headless content" in the Xperience docs and the exported DancingGoat schema. The mapping and query generator must handle all of these:

| Shape | In the schema | Generated query |
| --- | --- | --- |
| Single headless item root | `acmeFeed(id, languageVariantId, languageName, useLanguageFallbacks): AcmeFeed` | root field with arguments |
| Collection root (no container item) | `acmeNewsCollection(skip, take, languageName, useLanguageFallbacks, sort, where): _AcmeNewsCollection!` | root field + `items { … }` |
| Linked items, one type | field of a `_…Collection` type with its own `skip`/`take`/`sort`/`where` | `field(args) { items { … } }`, any depth |
| Linked items, several types | union | `... on AcmeA { … } ... on AcmeB { … }`, a separate item mapping per type |
| Reusable field schema | interface | interface fields directly, plus optional per-type fragments |
| Taxonomy | `[_Tag!]` (`name`, `title`) | `{ name title }` |
| Content item asset | `_ContentItemAsset` (`path`, `width`, `height`, …) | `{ path }`; the docs call `path` relative, so a relative value is resolved against the endpoint origin and an absolute one is kept (check against the `articles` export) |
| Media library files | `[_Asset!]` | as above; media libraries are ending, low priority |
| Page selector | `[_WebPage!]` (`url`, absolute) | `{ url }` |
| Pages via combined selector | page type with `_system { url }` | `_system { url }` |
| System fields | `_system` (`id`, `languageVariantId`, `contentType`, `firstPublished`, `lastPublished`, `url` on pages) | as mapped; `id` always for item IDs |
| Rich text | `String`; linked files and pages already absolute | as is, then sanitized |

The feed title and description can come from the schema (container item) or from configuration (`DisplayName`, `Description`) when the root is a collection.

Notes:

- Latest-version asset URLs expire after 10 minutes. This only matters for preview endpoints, so the docs warn to keep `CacheDurationMinutes` under 10 there.
- Custom data types are not in headless schemas, so the reader can ignore unknown scalars and only warn about them.
- A new item mapping, `Image`, for asset or URL fields: cards could show a thumbnail. It is optional; slice 3 decides whether the UI shows it.

Later, not now: a Roslyn source generator over `AdditionalFiles` could turn the schema into typed mapping helpers (`f => f.NewsItemContentTitle`).

## Proposed API

```csharp
builder.Services.AddNewsFeed(builder.Configuration, feeds => feeds
    .AddGraphQL("product-news", source => source
        .Schema(typeof(Program).Assembly, "NewsFeed.product-news.graphql")
        // Single item root: the container item holds the feed title and the linked news items
        .Root("dancingGoatNewsFeedHeadlessItem", args => args.Variable("id", settings => settings.FeedItemId))
        .Feed(feed => feed
            .Title("newsFeedHeadlessItemTitle")
            .Description("newsFeedHeadlessItemDescription")
            .Items("newsFeedHeadlessItemNewsItemContents",
                args => args.Sort("newsItemContentPublishedDate", descending: true)))
        .Item("DancingGoatNewsItemContent", item => item
            .Heading("newsItemContentTitle")
            .DescriptionHtml("newsItemContentDescriptionHTML")
            .PublishedAt("newsItemContentPublishedDate")
            .Cta(label: "newsItemContentCTALabel", url: "newsItemContentCTALinkURL")
            .Tags("newsItemContentTags")))                // title, then name, for taxonomy tags

    // Collection root with a union of two item types; title and description come from configuration
    .AddGraphQL("releases", source => source
        .Schema(typeof(Program).Assembly, "NewsFeed.releases.graphql")
        .Root("acmeReleaseNoteCollection", args => args
            .Take(50)
            .Sort("releaseNoteDate", descending: true)
            .Where(new { releaseNoteIsPublic = new { eq = true } }))  // checked against the Filter input type
        .Item("AcmeReleaseNote", item => item
            .Heading("releaseNoteTitle")
            .DescriptionHtml("releaseNoteBody")
            .PublishedAt("releaseNoteDate")
            .Cta(label: null, url: "releaseNoteLinkedPage.url")   // [_WebPage!]: first page's URL
            .Image("releaseNoteImage")                            // _ContentItemAsset: path, made absolute
            .Tags("releaseNoteProducts")))

    .AddSource<CompanyIntranetFeedSource>("intranet"));
```

Rules:

- `Root` takes any root query field: a single item (`id`/`languageVariantId`) or a `…Collection` (`skip`, `take`, `sort`, `where`, `languageName`, `useLanguageFallbacks`). Arguments are checked against the schema's argument and input types.
- `Items` walks from the root to the items. It accepts a dotted path through single objects and collections (`a.b`), and each collection step can take arguments. A collection root needs no `Items`.
- `Item(typeName, …)` maps one concrete type. When the items are a union or an interface, map each type you want: the query gets one inline fragment per mapped type, and items of other types are skipped. Mapping the interface name instead uses only its fields.
- Field names are checked on the type the schema gives at that point. Dotted paths (`a.b`) reach into nested objects. A list such as `[_WebPage!]` takes its first element.
- The item ID always comes from `_system { id }`, which every headless content type has.

Configuration, one entry per feed name:

```json
"KenticoLabsNewsFeed": {
  "Feeds": {
    "product-news": {
      "DisplayName": "Product news",
      "EndpointUrl": "https://…/graphql/<channel-guid>",
      "BearerToken": "<user secrets>",
      "FeedItemId": "<headless-item-guid>",
      "CacheDurationMinutes": 5
    },
    "intranet": { "DisplayName": "Company news", "CacheDurationMinutes": 30 }
  },
  "LastGoodCopyEnabled": true
}
```

### Contracts

```csharp
// Implemented by a site for a custom source. Throws on failure; the library handles the rest.
public interface INewsFeedSource
{
    Task<NewsFeedData> FetchAsync(NewsFeedSourceContext context, CancellationToken cancellationToken);
}

// NewsFeedItemData gains: string Id (stable per item), string FeedName (set by the library)
// INewsFeedService: implemented by the library only; the page calls it
```

The library runs this pipeline for every feed, whatever the source:

1. memory cache (per feed, `CacheDurationMinutes`)
2. source fetch with timeout and retry (`Microsoft.Extensions.Http.Resilience` for HTTP sources)
3. last good copy on failure: `App_Data/NewsFeed/{feed}/feed.json` (slice 1 built it for one feed named `default`)
4. sanitization (slice 1)
5. per-feed IDs and names, sorted by date

## Multiple feeds (7)

Feeds differ in volume: a busy feed would bury a quiet one in a merged list. So the page shows **one feed at a time by default**.

- The sidebar starts with a feed switch: one entry per feed with its `DisplayName` and unread count. Below that are the tag filter and the table of contents for the selected feed.
- An **All feeds** entry, shown only with two or more feeds, merges them by date and badges each card with its feed. Optional per feed: `MaxItemsInAll` limits how many of a busy feed's items the merged view takes.
- The page opens on All feeds, or on the feed itself when there is only one (changed 2026-12-21 from "the first feed with unread items").
- A failing feed shows its warning only in its own view and as a mark on its switch entry. The other feeds are not affected.
- **Refresh feed** refreshes the selected feed, or every feed in **All feeds**.
- Feeds load in parallel, each bound by its own timeout.

## DancingGoat sample feeds

DancingGoat consumes its own headless channels as feeds, plus external ones. Between them, the channels cover every row of "Supported schema shapes". Their exported schemas become the test schemas, which replaces the hand-written fixture. Each channel is its own feed, so the multi-feed UI has real data with different volumes.

Who creates what:

- Reusable content types and reusable field schemas: through the management MCP.
- Headless content types: in the administration, saved to the CI repository. Headless channels: the administration or the management MCP (`create_channel` accepts `Headless`).

| Feed | Source | Root and shapes it covers | Content model (proposal) |
| --- | --- | --- | --- |
| `product-news` | existing `NewsFeed` channel, now with `DancingGoat.FeedItem` root items (2026-12-20) | collection root, as `events`; the old container item was removed | see "Shared feed item type" |
| `events` | `EventsFeed` headless channel (created 2026-12-20) | collection root (`dancingGoatFeedItemCollection`) with `where`/`sort`/`take`; shared `DancingGoat.FeedItem` | see "Shared feed item type" |
| `product-updates` | `ProductUpdatesFeed` headless channel (created 2026-12-20) | same as `events`, different content and volume | see "Shared feed item type" |
| `xbyk-security` | RSS: `https://docs.kentico.com/feeds/xbyk-security.xml` | built-in RSS source; HTML descriptions in CDATA; permalink `guid` | external, about 20 items |
| `xbyk-releases` | RSS: `https://docs.kentico.com/feeds/xbyk-releases.xml` | RSS with no `guid` (ID from `link`); high volume; generic titles ("Hotfix", "SaaS update") | external, about 165 items |
| `community-blog` | RSS: `https://community.kentico.com/blog/rss` | non-permalink `guid`; `category` as tags; dates ending in `Z` | external, about 25 items |
| `preview` | `PreviewFeedSource` (sample code) | custom `INewsFeedSource`; high volume | synthetic items |

### Shared feed item type

`DancingGoat.FeedItem` (headless, created 2026-12-20). Each feed channel's root items are the feed items.

| Field | Data type | Required | Schema shape |
| --- | --- | --- | --- |
| `FeedItemTitle` | Text (200) | yes | string |
| `FeedItemSummaryHTML` | Rich text | yes | rich text |
| `FeedItemPublishedDate` | Date and time | no | `DateTime`; empty falls back to `_system.firstPublished` |
| `FeedItemTags` | Taxonomy `FeedTopics` | no | `[_Tag!]` |
| `FeedItemImage` | Content items: `DancingGoat.Image` | no | linked reusable item with `_ContentItemAsset` |
| `FeedItemCTALabel` | Text (100) | yes | string |
| `FeedItemCTAPage` | Content items: several page types | no | union of page types with `_system.url` |
| `FeedItemCTAURL` | Text (500) | yes | string |
| `FeedItemRelatedContent` | Content items: `DancingGoat.ArticlePage`, `DancingGoat.Event`, `DancingGoat.ProductCoffee` | no | union of page and reusable types |

Assigned to `NewsFeed`, `EventsFeed`, and `ProductUpdatesFeed`. CTA label and URL made optional (2026-12-20).

Coverage notes:

- Pages are linked with the content items field (combined selector) limited to page types, not the older page selector: it has more features. The page selector (`[_WebPage!]`) is supported only if the content items field turns out not to work.
- Single-item root with a linked collection: no sample data since the `NewsFeed` container item was removed. The schema still has a single-item root field per type (`dancingGoatFeedItem(id: …)`), so the query generator can be tested against the export. The old `DancingGoat.NewsFeedHeadlessItem` and `DancingGoat.NewsItemContent` types stay until slice 2 decides whether to drop them.
- Not covered yet: the interface of a reusable field schema.

Open:

- None. Reusable field schemas are created through the management MCP (confirmed 2026-12-20).

Headless API limits that shape the generated query:

- `take` is at most 100.
- Cost analysis is on by default (`MaxFieldCost` 1000, `MaxTypeCost` 10000; error `HC0047`). Deep union queries can exceed it, so the docs say how to raise those limits on the source.
- `MaxFieldCycleDepth` is 5.

## Unread state (5)

Findings from `@kentico/xperience-admin-base` 32.0.0 (`dist/entry.js`): **Sign out** POSTs `/api/account/signout` and then navigates to `/`, with no hook for client modules. Session expiry runs no code at all. `Clear-Site-Data` would wipe the whole origin's storage.

- Key: `kentico-labs-news-feed:{feedName}:{userKey}`. `userKey` is an HMAC-SHA256 of the user GUID keyed with `CMSHashStringSalt`. The page computes it from `IAuthenticatedUserAccessor` and sends it in the template properties, never the raw GUID.
- Value: `{ lastSeenUtc, readIds[] }`, with `readIds` capped at the newest 500.
- Another user in the same browser gets a different key. What remains after sign-out is item IDs and a date.
- UI: a "New" badge on items published after `lastSeenUtc` and not in `readIds`, an unread count per feed in the switch, and **Mark all as read**. An item counts as read when its card has been in view for one second.
- Changed 2026-12-21 (slice 4): seen and read are separate. Seen = card in view for one second (New badge); read = call to action opened, or seen for items without one. Value `{ lastSeenUtc, seenIds, readIds }` (version 3) with hashed IDs, pruned to the feed's current items; keys of removed feeds are deleted. See `implementation-spec-4.md`.

## Version targeting

Later: an optional item mapping `.AppliesTo("field")` that reads a version range. The library compares it with the running Xperience version locally, so no instance data leaves the site.

## Slice log

- Slice 1 (branch `feat/feed-hardening`): sanitization, preview settings moved to the sample, last good copy (single feed `default`), tag filter.
- Slice 2: see `implementation-spec-2.md`. Done: builder API, schema-driven GraphQL source, RSS/Atom source, feed pipeline, DancingGoat feeds. Deviations: settings optional for RSS (with `Url()`) and custom sources; the admin page shows the first feed; test project links the sample schema instead of copying it.
- Slice 3: see `implementation-spec-3.md`. Done: feed switch, **All feeds** with `MaxItemsInAll`, per-feed load and refresh commands, card images. The switch shows item counts until slice 4 adds unread counts.
- Slice 4: see `implementation-spec-4.md`. Done: user key (HMAC of the user GUID), seen and read state in local storage, New badge, "Opened" mark, new counts in the dropdown, table of contents marks, Mark all as read, storage limits. Deviations: seen and read split (user request); page opens on All feeds, not the first feed with new items; sample preview feed dates fixed to the start of the day.
