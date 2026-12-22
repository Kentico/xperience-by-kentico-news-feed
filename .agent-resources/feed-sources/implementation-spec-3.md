# Slice 3: multi-feed UI

Scope: decision 5 and "Multiple feeds" in `PLAN.md`. Unread counts are slice 4.

## Core package

- `NewsFeedSettings.MaxItemsInAll` (`int?`, 1–1000): the most items of this feed that **All feeds** shows. Empty means all of them (up to `MaxItems`).

## Admin page (`NewsFeedTemplatePage`)

- Template properties: `Feeds: [{ name, title }]` in registration order. `title` is `DisplayName` from configuration, otherwise the feed name; the loaded feed's title replaces it. The client draws the switch before any feed loads.
- `LoadFeed({ feedName })` returns one feed (`NewsFeedClientProperties`). The client calls it for every feed in parallel, so a slow feed does not hold up the others. Load adds no notifications: a failure shows in the feed's own view and as a mark on its switch entry.
- `RefreshFeed({ feedName })` (UPDATE permission): forced refresh of one feed, or of every feed when `feedName` is empty. Returns `{ feeds: [...] }` and adds one notification: success, a warning for a stale copy, or an error.
- An unknown feed name returns an error notification, not an exception.
- `NewsFeedClientProperties`: `name`, `title`, `description`, `items`, `lastRetrievedUtc`, `isFromCache`, `hasError`, `isStale`, `statusMessage`, `maxItemsInAll`.
- Items gain `id`, `feedName`, and `imageUrl`.

## Client

- With two or more feeds, a feed dropdown (admin `Select`) replaces the title: an **All feeds** option, then one option per feed with its title and item count. A loading feed shows "Loading…"; a failed feed shows "Could not load" or "Showing saved copy".
- The page opens on All feeds (on the feed itself when there is only one).
- **All feeds**: items of every loaded feed merged by date, each feed limited to `maxItemsInAll`. Each card shows its feed's title before its date, in the row with its tags. The header shows "All feeds"; warnings list each failing feed.
- The tag filter and table of contents work on the selected view. Switching views resets the table of contents selection; tag selections that the new view lacks stop filtering (as after a refresh).
- **Refresh feed** refreshes the selected feed, or every feed in **All feeds**.
- Cards show the item image (`imageUrl`) when present.
- React keys use item IDs.

## Tests

- e2e: switch between feeds and **All feeds**; refresh the selected feed. Sample feeds: the 3 headless feeds need the keys from `admin-setup`; RSS feeds fetch the internet, so tests do not depend on their content.
- README screenshot: retake with the switch.

## Docs

- `README.md` and `docs/Usage-Guide.md`: feed switch, **All feeds**, `MaxItemsInAll`.
- STATUS.md: slice 3, and fix the stale slice 1 lines.
