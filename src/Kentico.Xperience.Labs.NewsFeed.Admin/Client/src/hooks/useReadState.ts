import * as React from "react";

import {
  createReadState,
  getFeedNameFromKey,
  getStorageKey,
  isNew,
  isOpened,
  isRead,
  markAllRead,
  markRead,
  markSeen,
  parseReadState,
  pruneReadState,
  serializeReadState,
  type FeedReadState,
  type ReadableItem,
} from "../lib/readState";

interface ReadableFeedItem extends ReadableItem {
  feedName: string;
}

type ReadStates = ReadonlyMap<string, FeedReadState>;

// Storage can throw (disabled, private mode, quota); the state then lives in memory only
const readStorage = (key: string): string | null => {
  try {
    return window.localStorage.getItem(key);
  } catch {
    return null;
  }
};

const writeStorage = (key: string, value: string): void => {
  try {
    window.localStorage.setItem(key, value);
  } catch {
    // Kept in memory
  }
};

const loadStates = (
  feedNames: readonly string[],
  userKey: string,
  newItemDays: number,
) => {
  const now = Date.now();
  const states = new Map<string, FeedReadState>();

  feedNames.forEach((name) => {
    const stored = userKey
      ? parseReadState(readStorage(getStorageKey(name, userKey)))
      : null;
    states.set(name, stored ?? createReadState(now, newItemDays));
  });

  return states;
};

/**
 * Seen and read state of every feed for one user. Without a user key the state is not saved.
 */
export const useReadState = (
  feedNames: readonly string[],
  userKey: string,
  /** On a first visit, items from this many past days are new; 0: every item. */
  newItemDays: number,
) => {
  const [states, setStates] = React.useState<ReadStates>(() =>
    loadStates(feedNames, userKey, newItemDays),
  );
  // What each feed's key last held, so only changed states are written
  const savedRef = React.useRef(new Map<string, string>());

  React.useEffect(() => {
    if (!userKey) {
      return;
    }

    states.forEach((state, name) => {
      const value = serializeReadState(state);
      if (savedRef.current.get(name) !== value) {
        writeStorage(getStorageKey(name, userKey), value);
        savedRef.current.set(name, value);
      }
    });
  }, [states, userKey]);

  // Remove this user's keys for feeds that are no longer registered. Other users' keys stay: their key is
  // unknown here.
  React.useEffect(() => {
    if (!userKey) {
      return;
    }

    try {
      const storage = window.localStorage;
      const stale: string[] = [];

      for (let i = 0; i < storage.length; i++) {
        const key = storage.key(i);
        const name = getFeedNameFromKey(key, userKey);
        if (key && name && !feedNames.includes(name)) {
          stale.push(key);
        }
      }

      stale.forEach((key) => {
        storage.removeItem(key);
      });
    } catch {
      // Storage unavailable: nothing to clean
    }
  }, [feedNames, userKey]);

  // Another tab read items: take its state
  React.useEffect(() => {
    if (!userKey) {
      return;
    }

    const handleStorage = (event: StorageEvent) => {
      const name = getFeedNameFromKey(event.key, userKey);
      const state = parseReadState(event.newValue);

      if (!name || !state) {
        return;
      }

      // Already in storage: the write effect must not echo it back to the other tab
      savedRef.current.set(name, serializeReadState(state));
      setStates((current) => {
        if (!current.has(name)) {
          return current;
        }
        const next = new Map(current);
        next.set(name, state);
        return next;
      });
    };

    window.addEventListener("storage", handleStorage);
    return () => {
      window.removeEventListener("storage", handleStorage);
    };
  }, [userKey]);

  const isItemNew = React.useCallback(
    (item: ReadableFeedItem) => {
      const state = states.get(item.feedName);
      return state ? isNew(item, state) : false;
    },
    [states],
  );

  const isItemOpened = React.useCallback(
    (item: ReadableFeedItem) => {
      const state = states.get(item.feedName);
      return state ? isOpened(item, state) : false;
    },
    [states],
  );

  const isItemRead = React.useCallback(
    (item: ReadableFeedItem) => {
      const state = states.get(item.feedName);
      return state ? isRead(item, state) : true;
    },
    [states],
  );

  const change = React.useCallback(
    (
      items: readonly { feedName: string; id: string }[],
      apply: (state: FeedReadState, ids: string[]) => FeedReadState,
    ) => {
      setStates((current) => {
        const next = new Map(current);
        let changed = false;

        for (const { feedName, id } of items) {
          const state = next.get(feedName);
          const updated = state ? apply(state, [id]) : state;

          if (updated && updated !== state) {
            next.set(feedName, updated);
            changed = true;
          }
        }

        // The same map when nothing changed, so React skips the render
        return changed ? next : current;
      });
    },
    [],
  );

  /** Marks cards seen, by feed name and ID. */
  const markItemsSeen = React.useCallback(
    (items: readonly { feedName: string; id: string }[]) => {
      change(items, markSeen);
    },
    [change],
  );

  /** Marks an item read: its call to action was opened. */
  const markItemRead = React.useCallback(
    (item: { feedName: string; id: string }) => {
      change([item], markRead);
    },
    [change],
  );

  /**
   * Drops stored IDs of items that left these feeds. Pass only feeds that loaded successfully: a failed feed
   * would drop everything.
   */
  const pruneFeeds = React.useCallback(
    (feeds: readonly { name: string; items: readonly ReadableItem[] }[]) => {
      setStates((current) => {
        const next = new Map(current);
        let changed = false;

        for (const { name, items } of feeds) {
          const state = next.get(name);
          const pruned = state ? pruneReadState(state, items) : state;

          if (pruned && pruned !== state) {
            next.set(name, pruned);
            changed = true;
          }
        }

        return changed ? next : current;
      });
    },
    [],
  );

  /** Sees and reads every item of the given feeds. */
  const markFeedsRead = React.useCallback(
    (
      feeds: readonly { name: string; items: readonly ReadableFeedItem[] }[],
    ) => {
      const now = Date.now();

      setStates((current) => {
        const next = new Map(current);

        feeds.forEach(({ name, items }) => {
          const state = next.get(name);
          if (state) {
            next.set(name, markAllRead(state, items, now));
          }
        });
        return next;
      });
    },
    [],
  );

  return {
    isItemNew,
    isItemRead,
    isItemOpened,
    markItemsSeen,
    markItemRead,
    markFeedsRead,
    pruneFeeds,
  };
};
