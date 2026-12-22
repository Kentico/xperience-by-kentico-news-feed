# Slice 4: new and read items

Scope: decision 4 and "Unread state" in `PLAN.md`. The page keeps opening on All feeds (changed 2026-12-21). Seen and read are tracked apart (user request, 2026-12-21).

## Admin page (`NewsFeedTemplatePage`)

- Template properties gain `userKey`: lowercase hex HMAC-SHA256 of the user GUID (`AdminApplicationUser.UserGUID`, format `N`), keyed with `ValidationHelper.HashStringSalt` (`CMSHashStringSalt`). From `IAuthenticatedUserAccessor`. The raw GUID never reaches the client.
- No user: empty `userKey`; the client then keeps the state in memory only.

## State (client, `lib/readState.ts`)

- Storage key: `kentico-labs-news-feed:{feedName}:{userKey}` in `localStorage`. Value (version 3): `{ "version": 3, "lastSeenUtc": "<ISO>", "seenIds": ["…"], "readIds": ["…"] }`. Versions 1 (`readIds` = seen) and 2 (raw IDs) are migrated on read. Bad values count as missing. Storage errors leave the state in memory.
- **Seen** (card was in view) and **read** (call to action opened) are separate. An item without a call to action (label and URL) or without a date is read once seen. "Opened" shows only for IDs in `readIds` (a click), not for items read through `lastSeenUtc`. Opening the call to action also counts as seen.
- `lastSeenUtc`: items published at or before it are seen and read. An item without a date is new until seen.
- First visit to a feed (no value): `lastSeenUtc` starts `FirstVisitNewItemDays` back (`KenticoLabsNewsFeed:FirstVisitNewItemDays`, default 30, range 0–3650, validated on start; `0`: every item is new, `lastSeenUtc` = epoch). The page sends it as `firstVisitNewItemDays`.
- Size: IDs are stored as 53-bit hashes (cyrb53, base 36, at most 11 characters); each list keeps the newest 1000 (largest `MaxItems`); after a feed loads without error, IDs no longer in it are dropped, and seen IDs that `lastSeenUtc` covers; on page load, this user's keys for feeds that are no longer registered are removed. Other users' keys stay (their key is unknown).
- Other tabs: a `storage` event for one of this user's keys reloads that feed's state.

## UI

- Seen detection (`useSeenOnView`): an `IntersectionObserver` on the content pane. A card is seen once it has been in view for one second without a break: at least half the card, or, for a card taller than the pane, at least half the pane. Not while the browser tab is hidden. The observer restarts only when the rendered cards change.
- **New** badge on unseen cards, before the feed name and date. It fades out and collapses when the card is seen (no motion with reduced motion).
- "✓ Opened" beside the call to action once it was opened (click or middle click).
- Dropdown: each feed shows "3 new · 12 items" (or "12 items" with nothing new); **All feeds** shows "5 new · 7 feeds". Failures still show their status.
- Table of contents: a filled dot before new entries, a ring before seen entries whose call to action is not opened.
- **Mark all as read** (next to Refresh): for every feed in the view, `lastSeenUtc` becomes the newest item's date (now, if no item has a date) and `seenIds` is cleared (undated items stay listed) and `readIds` is kept. Disabled with nothing new or unread, and in All feeds until every feed has loaded (a feed still loading would keep its new items).

## Sample

- `PreviewFeedSource` dates its items from the start of the UTC day, not now: dates that moved on every refresh made seen items new again.

## Tests

- e2e (Product news, state reset to `lastSeenUtc` 2000 so seeded dates do not matter): a card in view turns seen and the last card stays new, kept across a reload; opening a call to action marks the item read and shows "Opened"; **Mark all as read** leaves no new or unread cards, kept across a reload.

## Docs

- `docs/Usage-Guide.md`: "New and read items" (rules, storage, user key, size limits), dropdown counts, table of contents marks, Mark all as read.
- README: one sentence.
- STATUS.md and PLAN.md slice log.
