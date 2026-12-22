import * as React from "react";

import {
  useGlobalization,
  usePageCommandProvider,
} from "@kentico/xperience-admin-base";

import {
  Button,
  ButtonColor,
  ButtonSize,
} from "../components/design-system/Button/Button";
import { cn } from "../lib/cn";
import { useSeenOnView } from "../hooks/useSeenOnView";
import { useReadState } from "../hooks/useReadState";
import { MenuItem } from "../components/design-system/MenuItem";
import {
  NotificationBarAlert,
  NotificationBarWarning,
} from "../components/design-system/NotificationBar/NotificationBar";
import {
  BorderRadius,
  Paper,
  PaperElevation,
} from "../components/design-system/Paper/Paper";
import { NewsFeedCard, type NewsFeedItem } from "../components/NewsFeedCard";
import { NewsFeedItemsSkeleton } from "../components/NewsFeedLoadingSkeleton";
import {
  NewsFeedSwitch,
  type FeedSwitchEntry,
} from "../components/NewsFeedSwitch";
import {
  NewsFeedTagFilter,
  type TagCount,
} from "../components/NewsFeedTagFilter";

interface FeedSummary {
  name: string;
  title: string;
}

interface NewsFeed {
  name: string;
  title: string;
  description: string;
  items: NewsFeedItem[];
  lastRetrievedUtc: string;
  isFromCache: boolean;
  hasError: boolean;
  isStale: boolean;
  statusMessage: string;
  maxItemsInAll?: number | null;
}

interface NewsFeedTemplateProps {
  feeds: FeedSummary[];
  /** Keys the seen and read state in local storage. Empty: the state is not saved. */
  userKey: string;
  /** On a first visit, items from this many past days are new; 0: every item. */
  firstVisitNewItemDays: number;
}

interface FeedCommandArguments {
  feedName: string | null;
}

interface RefreshFeedResult {
  feeds: NewsFeed[];
}

// Feed names match [a-z0-9-]+, so null cannot collide with a feed
const ALL_FEEDS = null;
const NEW_ITEM_TOOLTIP = "New: not seen yet";
const UNOPENED_ITEM_TOOLTIP = "Not opened yet";

/** Dot (new) or ring (not opened) before a table of contents entry; the entry's title explains it on hover. */
const TocMarker = ({ label, filled }: { label: string; filled?: boolean }) => (
  <span
    className="pnf-toc-marker"
    data-filled={filled ? "true" : undefined}
    data-testid="news-feed-toc-marker"
  >
    <span className="sr-only">{label}</span>
  </span>
);

const getPublishedTimestamp = (item: NewsFeedItem): number | null => {
  if (!item.publishedAtUtc) {
    return null;
  }

  const timestamp = Date.parse(item.publishedAtUtc);
  return Number.isNaN(timestamp) ? null : timestamp;
};

// Newest first; items without a date last
const compareByDate = (a: NewsFeedItem, b: NewsFeedItem): number => {
  const aTime = getPublishedTimestamp(a);
  const bTime = getPublishedTimestamp(b);

  if (aTime === null && bTime === null) {
    return 0;
  }

  if (aTime === null) {
    return 1;
  }

  if (bTime === null) {
    return -1;
  }

  return bTime - aTime;
};

const countLabel = (count: number, one: string, many: string): string =>
  count === 1 ? `1 ${one}` : `${count.toString()} ${many}`;

// "3 new · 12 items", or "12 items" with nothing new
const withNew = (count: number, label: string): string =>
  count > 0 ? `${count.toString()} new · ${label}` : label;

const getFeedStatus = (
  feed: NewsFeed | undefined,
  newCount: number,
): string => {
  if (!feed) {
    return "Loading…";
  }

  if (feed.hasError) {
    return feed.isStale ? "Showing saved copy" : "Could not load";
  }

  return withNew(newCount, countLabel(feed.items.length, "item", "items"));
};

export const NewsFeedTemplate = ({
  feeds: summaries,
  userKey,
  firstVisitNewItemDays,
}: NewsFeedTemplateProps) => {
  const { uiLocale } = useGlobalization();
  const { executeCommand } = usePageCommandProvider();
  const [feeds, setFeeds] = React.useState<ReadonlyMap<string, NewsFeed>>(
    () => new Map(),
  );
  const [selected, setSelected] = React.useState<string | null>(
    // Open on All feeds; a single feed has no All feeds view.
    summaries.length === 1 ? summaries[0].name : ALL_FEEDS,
  );
  const [isRefreshing, setIsRefreshing] = React.useState(false);
  const contentPaneRef = React.useRef<HTMLDivElement | null>(null);
  const tocPaneRef = React.useRef<HTMLDivElement | null>(null);
  const [activeTocIndex, setActiveTocIndex] = React.useState<number | null>(
    null,
  );
  const [selectedTags, setSelectedTags] = React.useState<ReadonlySet<string>>(
    () => new Set(),
  );

  const showAllFeeds = summaries.length > 1;
  const feedNames = React.useMemo(
    () => summaries.map(({ name }) => name),
    [summaries],
  );
  const {
    isItemNew,
    isItemRead,
    isItemOpened,
    markItemsSeen,
    markItemRead,
    markFeedsRead,
    pruneFeeds,
  } = useReadState(feedNames, userKey, firstVisitNewItemDays);

  const storeFeeds = React.useCallback(
    (loaded: NewsFeed[]) => {
      setFeeds((current) => {
        const next = new Map(current);
        loaded.forEach((feed) => next.set(feed.name, feed));
        return next;
      });
      // Keep stored IDs to items still in the feed. A failed feed has no reliable item list.
      pruneFeeds(loaded.filter((feed) => !feed.hasError));
    },
    [pruneFeeds],
  );

  // Every feed loads on its own, so a slow feed does not hold up the others
  React.useEffect(() => {
    summaries.forEach(({ name }) => {
      void executeCommand<NewsFeed, FeedCommandArguments>("LoadFeed", {
        feedName: name,
      })
        .then((feed) => {
          storeFeeds([feed?.name ? feed : emptyFeed(name)]);
        })
        .catch(() => {
          storeFeeds([emptyFeed(name)]);
        });
    });
    // eslint-disable-next-line react-hooks/exhaustive-deps -- load the feeds once, on first render
  }, []);

  const titleOf = React.useCallback(
    (name: string) =>
      feeds.get(name)?.title ??
      summaries.find((summary) => summary.name === name)?.title ??
      name,
    [feeds, summaries],
  );

  const selectedFeed = selected === ALL_FEEDS ? undefined : feeds.get(selected);
  const isViewLoading =
    selected === ALL_FEEDS ? feeds.size === 0 : selectedFeed === undefined;

  // Every loaded feed merged by date, each limited to its maxItemsInAll
  const allFeedsItems = React.useMemo(
    () =>
      [...feeds.values()]
        .flatMap((feed) =>
          [...feed.items]
            .sort(compareByDate)
            .slice(0, feed.maxItemsInAll ?? undefined),
        )
        .sort(compareByDate),
    [feeds],
  );

  // The selected feed's items, or the All feeds items
  const sortedItems = React.useMemo(
    () =>
      selected === ALL_FEEDS
        ? allFeedsItems
        : [...(feeds.get(selected)?.items ?? [])].sort(compareByDate),
    [feeds, selected, allFeedsItems],
  );

  // The feeds Mark all as read covers: every item of the feeds in view, not only those All feeds shows.
  // A feed that failed without a saved copy has no items to mark, and marking it would hide items it
  // has not shown yet.
  const markableFeeds = React.useMemo(
    () =>
      (selected === ALL_FEEDS
        ? [...feeds.values()]
        : selectedFeed
          ? [selectedFeed]
          : []
      ).filter((feed) => !feed.hasError || feed.isStale),
    [feeds, selected, selectedFeed],
  );

  // New or not yet read: what Mark all as read would change
  const viewPendingCount = React.useMemo(
    () =>
      markableFeeds
        .flatMap((feed) => feed.items)
        .filter((item) => isItemNew(item) || !isItemRead(item)).length,
    [markableFeeds, isItemNew, isItemRead],
  );

  const failedFeeds = React.useMemo(
    () =>
      selected === ALL_FEEDS
        ? [...feeds.values()].filter((feed) => feed.hasError)
        : selectedFeed?.hasError
          ? [selectedFeed]
          : [],
    [feeds, selected, selectedFeed],
  );

  const lastRetrievedUtc = React.useMemo(() => {
    const dates = (
      selected === ALL_FEEDS
        ? [...feeds.values()]
        : selectedFeed
          ? [selectedFeed]
          : []
    )
      .map((feed) => feed.lastRetrievedUtc)
      .filter((value) => value !== "")
      .sort();

    // In All feeds, the oldest copy is the one that matters
    return dates[0] ?? "";
  }, [feeds, selected, selectedFeed]);

  const switchEntries = React.useMemo<FeedSwitchEntry[]>(() => {
    const entries: FeedSwitchEntry[] = summaries.map(({ name }) => {
      const feed = feeds.get(name);

      return {
        name,
        title: titleOf(name),
        status: getFeedStatus(feed, feed?.items.filter(isItemNew).length ?? 0),
        hasError: feed?.hasError ?? false,
      };
    });

    const failedCount = [...feeds.values()].filter(
      (feed) => feed.hasError,
    ).length;

    return [
      {
        name: ALL_FEEDS,
        title: "All feeds",
        status:
          failedCount > 0
            ? `${failedCount.toString()} of ${summaries.length.toString()} feeds failed`
            : withNew(
                allFeedsItems.filter(isItemNew).length,
                `${summaries.length.toString()} feeds`,
              ),
        hasError: failedCount > 0,
      },
      ...entries,
    ];
  }, [summaries, feeds, titleOf, allFeedsItems, isItemNew]);

  // A new feed or tag selection shows a different list: start both panes at the top
  React.useEffect(() => {
    contentPaneRef.current?.scrollTo({ top: 0 });
    tocPaneRef.current?.scrollTo({ top: 0 });
  }, [selected, selectedTags]);

  const handleSelect = React.useCallback((name: string | null) => {
    setActiveTocIndex(null);
    setSelected(name);
  }, []);

  const handleRefreshClick = React.useCallback(async () => {
    setIsRefreshing(true);

    try {
      const result = await executeCommand<
        RefreshFeedResult,
        FeedCommandArguments
      >("RefreshFeed", { feedName: selected });

      if (result) {
        storeFeeds(result.feeds);
      }
    } finally {
      setIsRefreshing(false);
    }
  }, [executeCommand, selected, storeFeeds]);

  const handleMarkAllRead = React.useCallback(() => {
    markFeedsRead(markableFeeds.map(({ name, items }) => ({ name, items })));
  }, [markableFeeds, markFeedsRead]);

  const handleItemSeen = React.useCallback(
    (target: { feedName: string; id: string }) => {
      markItemsSeen([target]);
    },
    [markItemsSeen],
  );

  const handleTocItemClick = React.useCallback((index: number) => {
    setActiveTocIndex(index);

    // Found by data attribute, not a ref: the React Compiler lint rules forbid reading refs
    // from a handler created during render
    const target = document.querySelector<HTMLElement>(
      `[data-news-feed-item="${index.toString()}"]`,
    );
    if (!target) {
      return;
    }

    target.scrollIntoView({ behavior: "smooth", block: "start" });
  }, []);

  const tagCounts = React.useMemo<TagCount[]>(() => {
    const counts = new Map<string, number>();

    sortedItems.forEach((item) => {
      new Set(item.tags).forEach((tag) => {
        counts.set(tag, (counts.get(tag) ?? 0) + 1);
      });
    });

    return [...counts.entries()]
      .map(([tag, count]) => ({ tag, count }))
      .sort((a, b) => a.tag.localeCompare(b.tag, uiLocale));
  }, [sortedItems, uiLocale]);

  // Tags the current view lacks (after a refresh or a feed switch) stay selected but stop filtering
  const activeTags = React.useMemo(
    () =>
      new Set(
        tagCounts.map(({ tag }) => tag).filter((tag) => selectedTags.has(tag)),
      ),
    [tagCounts, selectedTags],
  );

  const visibleItems = React.useMemo(
    () =>
      activeTags.size === 0
        ? sortedItems
        : sortedItems.filter((item) =>
            item.tags.some((tag) => activeTags.has(tag)),
          ),
    [sortedItems, activeTags],
  );

  const handleTagToggle = React.useCallback((tag: string, checked: boolean) => {
    setActiveTocIndex(null);
    setSelectedTags((current) => {
      const next = new Set(current);

      if (checked) {
        next.add(tag);
      } else {
        next.delete(tag);
      }

      return next;
    });
  }, []);

  const handleTagClear = React.useCallback(() => {
    setActiveTocIndex(null);
    setSelectedTags(new Set());
  }, []);

  const tocGroups = React.useMemo(() => {
    const groups: {
      label: string;
      entries: { item: NewsFeedItem; index: number }[];
    }[] = [];

    visibleItems.forEach((item, index) => {
      const publishedTimestamp = getPublishedTimestamp(item);
      const label = publishedTimestamp
        ? new Date(publishedTimestamp).toLocaleDateString(uiLocale, {
            year: "numeric",
            month: "long",
          })
        : "Older";

      const existingGroup = groups.find((group) => group.label === label);

      if (existingGroup) {
        existingGroup.entries.push({ item, index });
      } else {
        groups.push({
          label,
          entries: [{ item, index }],
        });
      }
    });

    return groups;
  }, [visibleItems, uiLocale]);

  React.useEffect(() => {
    if (isViewLoading || typeof window === "undefined") {
      return;
    }

    // Nudge host/container layout observers after async content changes.
    const frameId = window.requestAnimationFrame(() => {
      window.dispatchEvent(new Event("resize"));
    });

    return () => {
      window.cancelAnimationFrame(frameId);
    };
  }, [isViewLoading, visibleItems.length]);

  // Changes when other cards render, so the read observer picks them up
  const renderedCardsKey = isViewLoading
    ? ""
    : `${selected ?? ""}|${visibleItems.map((item) => `${item.feedName}/${item.id}`).join(",")}`;
  useSeenOnView(contentPaneRef, renderedCardsKey, handleItemSeen);

  const viewTitle = selected === ALL_FEEDS ? "All feeds" : titleOf(selected);
  const viewDescription =
    selected === ALL_FEEDS ? "" : (selectedFeed?.description ?? "");

  return (
    <main className="pnf-stage flex h-full flex-col overflow-hidden p-4 md:p-8">
      <div className="mx-auto flex h-full w-full max-w-7xl flex-col gap-6">
        {failedFeeds.map((feed) => {
          const message =
            selected === ALL_FEEDS
              ? `${feed.title}: ${feed.statusMessage}`
              : feed.statusMessage || "Feed loading failed.";

          return feed.isStale ? (
            <NotificationBarWarning key={feed.name} noBoldWeight>
              {message}
            </NotificationBarWarning>
          ) : (
            <NotificationBarAlert key={feed.name} noBoldWeight>
              {message}
            </NotificationBarAlert>
          );
        })}

        <section className="grid min-h-0 flex-1 grid-cols-1 gap-4 lg:grid-cols-[390px_minmax(0,1fr)]">
          {/* Sidebar — feed switch, tag filter, table of contents, refresh */}
          <Paper
            bordered
            borderRadius={BorderRadius.Large}
            elevation={PaperElevation.None}
            className="flex min-h-0 flex-col gap-4 p-4"
          >
            <div className="space-y-2 pb-3">
              <p className="text-[11px] font-semibold uppercase tracking-[0.14em] text-[var(--pnf-accent)]">
                News Feed
              </p>
              {/* With several feeds the picker shows the title; the heading stays for screen readers */}
              <h2
                className={cn(
                  "font-[var(--pnf-heading-font)] text-2xl font-bold leading-tight text-[var(--color-text-default-on-light)]",
                  showAllFeeds && "sr-only",
                )}
                data-testid="news-feed-title"
              >
                {viewTitle}
              </h2>
              {showAllFeeds ? (
                <NewsFeedSwitch
                  entries={switchEntries}
                  selected={selected}
                  onSelect={handleSelect}
                />
              ) : null}
            </div>

            {/* One scroll area, so the header and Refresh stay in view on short screens */}
            <div
              ref={tocPaneRef}
              className="min-h-0 flex-1 space-y-4 overflow-y-auto pr-1"
            >
              <NewsFeedTagFilter
                tags={tagCounts}
                selectedTags={activeTags}
                onToggle={handleTagToggle}
                onClear={handleTagClear}
              />

              <div className="space-y-2" data-testid="news-feed-toc">
                {tocGroups.length > 0 ? (
                  tocGroups.map((group) => (
                    <div key={group.label} className="space-y-3">
                      <h3 className="border-b border-[var(--pnf-border)] pb-1 text-xs font-semibold uppercase tracking-[0.12em] text-[var(--color-text-low-emphasis)]">
                        {group.label}
                      </h3>

                      <div className="pnf-toc-entries">
                        {group.entries.map(({ item, index }) => (
                          <MenuItem
                            key={`toc-${item.feedName}-${item.id}`}
                            primaryLabel={item.heading || "Untitled update"}
                            secondaryLabel={
                              item.publishedAtUtc
                                ? new Date(
                                    item.publishedAtUtc,
                                  ).toLocaleDateString(uiLocale, {
                                    dateStyle: "medium",
                                  })
                                : undefined
                            }
                            selected={activeTocIndex === index}
                            title={
                              isItemNew(item)
                                ? NEW_ITEM_TOOLTIP
                                : isItemRead(item)
                                  ? undefined
                                  : UNOPENED_ITEM_TOOLTIP
                            }
                            leading={
                              isItemNew(item) ? (
                                <TocMarker label={NEW_ITEM_TOOLTIP} filled />
                              ) : isItemRead(item) ? undefined : (
                                <TocMarker label={UNOPENED_ITEM_TOOLTIP} />
                              )
                            }
                            onClick={() => {
                              handleTocItemClick(index);
                            }}
                          />
                        ))}
                      </div>
                    </div>
                  ))
                ) : isViewLoading ? null : (
                  <p className="rounded-md border border-dashed border-[var(--pnf-border)] px-3 py-4 text-sm text-[var(--color-text-low-emphasis)]">
                    No items available.
                  </p>
                )}
              </div>
            </div>

            <div className="mt-auto space-y-3 border-t border-[var(--pnf-border)] pt-3">
              <div className="grid grid-cols-2 gap-2">
                <Button
                  color={ButtonColor.Secondary}
                  size={ButtonSize.XS}
                  fillContainer
                  inProgress={isRefreshing}
                  disabled={isRefreshing || isViewLoading}
                  onClick={() => void handleRefreshClick()}
                >
                  {selected === ALL_FEEDS
                    ? "Refresh all feeds"
                    : "Refresh feed"}
                </Button>
                <Button
                  color={ButtonColor.Tertiary}
                  size={ButtonSize.XS}
                  fillContainer
                  // In All feeds, wait for every feed: a feed still loading would keep its new items
                  disabled={
                    isViewLoading ||
                    (selected === ALL_FEEDS && feeds.size < summaries.length) ||
                    viewPendingCount === 0
                  }
                  onClick={handleMarkAllRead}
                >
                  Mark all as read
                </Button>
              </div>

              <p className="mt-2 text-xs text-[var(--color-text-low-emphasis)]">
                Last updated:{" "}
                {lastRetrievedUtc
                  ? new Date(lastRetrievedUtc).toLocaleString(uiLocale, {
                      dateStyle: "medium",
                      timeStyle: "short",
                    })
                  : "Not available"}
              </p>
            </div>
          </Paper>

          {/* Main scroll pane — grouped feed items */}
          <Paper
            bordered
            borderRadius={BorderRadius.Large}
            elevation={PaperElevation.None}
            className="flex min-h-0 flex-col p-3 md:p-4"
          >
            {isViewLoading ? (
              <NewsFeedItemsSkeleton />
            ) : (
              <div
                ref={contentPaneRef}
                className="h-full space-y-5 overflow-y-auto pr-1 md:pr-2"
              >
                {/* In the content pane, not the sidebar: descriptions differ in length, and here they scroll
                    away with the items instead of moving the sidebar on every switch */}
                {viewDescription ? (
                  <p
                    className="text-sm leading-6 text-[var(--color-text-low-emphasis)]"
                    data-testid="news-feed-description"
                  >
                    {viewDescription}
                  </p>
                ) : null}
                {tocGroups.length > 0 ? (
                  tocGroups.map((group) => (
                    <div key={`pane-${group.label}`} className="space-y-3">
                      <h3 className="sticky top-0 z-10 border-b border-[var(--pnf-border)] bg-[var(--color-paper-background)] pb-1 text-xs font-semibold uppercase tracking-[0.12em] text-[var(--color-text-low-emphasis)] backdrop-blur-sm">
                        {group.label}
                      </h3>

                      <div className="space-y-4">
                        {group.entries.map(({ item, index }) => (
                          <div
                            key={`${item.feedName}-${item.id}`}
                            data-news-feed-item={index}
                            data-item-id={item.id}
                            data-feed-name={item.feedName}
                            data-new={isItemNew(item)}
                            data-read={isItemRead(item)}
                            className="pnf-stagger-item scroll-mt-6"
                          >
                            <NewsFeedCard
                              item={item}
                              feedTitle={
                                selected === ALL_FEEDS
                                  ? titleOf(item.feedName)
                                  : undefined
                              }
                              filterTags={activeTags}
                              isNew={isItemNew(item)}
                              isOpened={isItemOpened(item)}
                              onCtaOpen={() => {
                                markItemRead(item);
                              }}
                            />
                          </div>
                        ))}
                      </div>
                    </div>
                  ))
                ) : (
                  <section className="flex h-full items-center justify-center rounded-xl border border-dashed border-[var(--pnf-border)] bg-[var(--color-paper-background)] px-5 py-12 text-center">
                    <div>
                      <h2 className="font-[var(--pnf-heading-font)] text-2xl text-[var(--color-text-default-on-light)]">
                        No feed items yet
                      </h2>
                      <p className="mt-2 text-sm text-[var(--color-text-low-emphasis)]">
                        Refresh the feed to try loading new content.
                      </p>
                    </div>
                  </section>
                )}
              </div>
            )}
          </Paper>
        </section>
      </div>
    </main>
  );
};

// Shown when LoadFeed returns nothing, for example after an unknown feed name
const emptyFeed = (name: string): NewsFeed => ({
  name,
  title: name,
  description: "",
  items: [],
  lastRetrievedUtc: "",
  isFromCache: false,
  hasError: true,
  isStale: false,
  statusMessage: "The news feed could not be loaded.",
});

export default NewsFeedTemplate;
