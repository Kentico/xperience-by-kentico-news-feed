// Seen and read state for one feed and one user, kept in the browser's local storage. The page sends a user
// key (an HMAC of the user GUID), so another user in the same browser has their own state and the GUID is
// never stored.
//
// - Seen: the card has been in view. Unseen items show the New badge.
// - Read: the item's call to action was opened. An item without a call to action is read once seen.
//
// Size: item IDs are stored as short hashes (RSS IDs are often long URLs), lists keep at most MAX_IDS, IDs
// of items that left the feed are dropped (pruneReadState), and keys of feeds that are no longer registered
// are removed (see useReadState).

export interface FeedReadState {
  /** Items published at or before this time (ms since epoch) are seen and read. */
  lastSeenUtc: number;
  /** Hashes of items seen one by one, oldest first. */
  seenIds: string[];
  /** Hashes of items whose call to action was opened, oldest first. */
  readIds: string[];
}

export interface ReadableItem {
  id: string;
  publishedAtUtc?: string;
  ctaLabel?: string | null;
  ctaUrl?: string | null;
}

interface StoredReadState {
  version: 3;
  lastSeenUtc: string;
  seenIds: string[];
  readIds: string[];
}

const KEY_PREFIX = "kentico-labs-news-feed";
// Matches the largest MaxItems, so a full feed never pushes out its own IDs
const MAX_IDS = 1000;
const DAY_MS = 24 * 60 * 60 * 1000;

/** The card shows a call to action only with both a label and a URL. */
export const hasCta = (item: ReadableItem): boolean =>
  Boolean(item.ctaLabel && item.ctaUrl);

const hashCache = new Map<string, string>();

/**
 * 53-bit hash of an item ID (cyrb53), in base 36: at most 11 characters. Collisions within one feed's few
 * hundred IDs are negligible, and one would only mark an item seen early.
 */
export const hashId = (id: string): string => {
  const cached = hashCache.get(id);
  if (cached !== undefined) {
    return cached;
  }

  let h1 = 0xdeadbeef;
  let h2 = 0x41c6ce57;
  for (let i = 0; i < id.length; i++) {
    const char = id.charCodeAt(i);
    h1 = Math.imul(h1 ^ char, 2654435761);
    h2 = Math.imul(h2 ^ char, 1597334677);
  }
  h1 = Math.imul(h1 ^ (h1 >>> 16), 2246822507);
  h1 ^= Math.imul(h2 ^ (h2 >>> 13), 3266489909);
  h2 = Math.imul(h2 ^ (h2 >>> 16), 2246822507);
  h2 ^= Math.imul(h1 ^ (h1 >>> 13), 3266489909);

  const hash = (4294967296 * (2097151 & h2) + (h1 >>> 0)).toString(36);
  hashCache.set(id, hash);
  return hash;
};

export const getStorageKey = (feedName: string, userKey: string): string =>
  `${KEY_PREFIX}:${feedName}:${userKey}`;

/** The feed name in a storage key of this user, or null for any other key. */
export const getFeedNameFromKey = (
  key: string | null,
  userKey: string,
): string | null => {
  if (!key?.startsWith(`${KEY_PREFIX}:`) || !key.endsWith(`:${userKey}`)) {
    return null;
  }

  return key.slice(KEY_PREFIX.length + 1, -(userKey.length + 1)) || null;
};

/**
 * State for a first visit: items from the last `newItemDays` days are new, older ones are seen and read.
 * 0 makes every item new.
 */
export const createReadState = (
  now: number,
  newItemDays: number,
): FeedReadState => ({
  lastSeenUtc: newItemDays > 0 ? now - newItemDays * DAY_MS : 0,
  seenIds: [],
  readIds: [],
});

const toIds = (value: unknown): string[] =>
  Array.isArray(value)
    ? value.filter((id): id is string => typeof id === "string")
    : [];

/**
 * Parses a stored value. Anything unreadable counts as missing. Versions 1 and 2 stored raw IDs (version 1
 * kept seen items as readIds); they are hashed here.
 */
export const parseReadState = (value: string | null): FeedReadState | null => {
  if (!value) {
    return null;
  }

  try {
    const stored = JSON.parse(value) as {
      version?: unknown;
      lastSeenUtc?: unknown;
      seenIds?: unknown;
      readIds?: unknown;
    } | null;
    const lastSeenUtc =
      typeof stored?.lastSeenUtc === "string"
        ? Date.parse(stored.lastSeenUtc)
        : Number.NaN;

    if (!stored || Number.isNaN(lastSeenUtc)) {
      return null;
    }

    switch (stored.version) {
      case 1:
        return {
          lastSeenUtc,
          seenIds: toIds(stored.readIds).map(hashId),
          readIds: [],
        };
      case 2:
        return {
          lastSeenUtc,
          seenIds: toIds(stored.seenIds).map(hashId),
          readIds: toIds(stored.readIds).map(hashId),
        };
      case 3:
        return {
          lastSeenUtc,
          seenIds: toIds(stored.seenIds),
          readIds: toIds(stored.readIds),
        };
      default:
        return null;
    }
  } catch {
    return null;
  }
};

export const serializeReadState = (state: FeedReadState): string =>
  JSON.stringify({
    version: 3,
    lastSeenUtc: new Date(state.lastSeenUtc).toISOString(),
    seenIds: state.seenIds,
    readIds: state.readIds,
  } satisfies StoredReadState);

// A future date (scheduled post, event date, wrong pubDate) counts as no date: it must not move the cutoff
// past items that arrive later, so the item is tracked by its ID like an undated one
const getTimestamp = (item: ReadableItem): number | null => {
  const timestamp = Date.parse(item.publishedAtUtc ?? "");
  return Number.isNaN(timestamp) || timestamp > Date.now() ? null : timestamp;
};

// Published after lastSeenUtc, or without a date
const isAfterCutoff = (item: ReadableItem, state: FeedReadState): boolean => {
  const timestamp = getTimestamp(item);
  return timestamp === null || timestamp > state.lastSeenUtc;
};

/** Not seen yet: shows the New badge. Opening the call to action also counts as seen. */
export const isNew = (item: ReadableItem, state: FeedReadState): boolean => {
  if (!isAfterCutoff(item, state)) {
    return false;
  }

  const hash = hashId(item.id);
  return !state.seenIds.includes(hash) && !state.readIds.includes(hash);
};

/**
 * Read: the call to action was opened, or the item was seen and has no call to action or no date
 * (lastSeenUtc cannot cover an undated item, so Mark all as read could not mark it read otherwise).
 */
export const isRead = (item: ReadableItem, state: FeedReadState): boolean => {
  if (!isAfterCutoff(item, state)) {
    return true;
  }

  const hash = hashId(item.id);
  return (
    state.readIds.includes(hash) ||
    ((!hasCta(item) || getTimestamp(item) === null) &&
      state.seenIds.includes(hash))
  );
};

/**
 * The call to action was opened in this browser. Unlike isRead, items covered by lastSeenUtc (first visit,
 * Mark all as read) do not count: only a click does.
 */
export const isOpened = (item: ReadableItem, state: FeedReadState): boolean =>
  state.readIds.includes(hashId(item.id));

// Adds IDs, keeping the newest MAX_IDS
const addIds = (hashes: string[], ids: readonly string[]): string[] => {
  const fresh = ids.map(hashId).filter((hash) => !hashes.includes(hash));
  return fresh.length === 0 ? hashes : [...hashes, ...fresh].slice(-MAX_IDS);
};

export const markSeen = (
  state: FeedReadState,
  ids: readonly string[],
): FeedReadState => {
  const seenIds = addIds(state.seenIds, ids);
  return seenIds === state.seenIds ? state : { ...state, seenIds };
};

export const markRead = (
  state: FeedReadState,
  ids: readonly string[],
): FeedReadState => {
  const readIds = addIds(state.readIds, ids);
  return readIds === state.readIds ? state : { ...state, readIds };
};

/**
 * Drops IDs of items no longer in the feed, and of items lastSeenUtc already covers. Call it only with a
 * feed that loaded successfully: an empty or failed feed would drop everything.
 */
export const pruneReadState = (
  state: FeedReadState,
  items: readonly ReadableItem[],
): FeedReadState => {
  const inFeed = new Set(items.map((item) => hashId(item.id)));
  const notCovered = new Set(
    items
      .filter((item) => isAfterCutoff(item, state))
      .map((item) => hashId(item.id)),
  );
  // Seen IDs are not needed once lastSeenUtc covers the item; opened IDs stay for the Opened mark
  const seenIds = state.seenIds.filter((hash) => notCovered.has(hash));
  const readIds = state.readIds.filter((hash) => inFeed.has(hash));

  return seenIds.length === state.seenIds.length &&
    readIds.length === state.readIds.length
    ? state
    : { ...state, seenIds, readIds };
};

/**
 * Sees and reads everything up to the newest item's date (now, if no item has one), keeping which calls to
 * action were opened. Items that arrive later with a newer date are new again.
 */
export const markAllRead = (
  state: FeedReadState,
  items: readonly ReadableItem[],
  now: number,
): FeedReadState => {
  const timestamps = items
    .map(getTimestamp)
    .filter((timestamp): timestamp is number => timestamp !== null);
  // Items without a date stay seen through their IDs, and so read (see isRead)
  const undated = items
    .filter((item) => getTimestamp(item) === null)
    .map((item) => hashId(item.id))
    .slice(-MAX_IDS);

  return {
    // Never moves back: items already covered by the cutoff stay read
    lastSeenUtc: Math.max(
      state.lastSeenUtc,
      timestamps.length > 0 ? Math.max(...timestamps) : now,
    ),
    seenIds: undated,
    // Kept: they show which calls to action were opened
    readIds: state.readIds,
  };
};
