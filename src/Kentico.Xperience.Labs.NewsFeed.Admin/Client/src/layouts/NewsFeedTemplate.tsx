import * as React from "react";

import {
  useGlobalization,
  usePageCommand,
} from "@kentico/xperience-admin-base";

import {
  Button,
  ButtonColor,
  ButtonSize,
} from "../components/design-system/Button/Button";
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
import { NewsFeedLoadingSkeleton } from "../components/NewsFeedLoadingSkeleton";
import {
  NewsFeedTagFilter,
  type TagCount,
} from "../components/NewsFeedTagFilter";

interface NewsFeedLayoutProps {
  feedTitle: string;
  feedShortDescription: string;
  feedItems: NewsFeedItem[];
  lastRetrievedUtc: string;
  isEmpty: boolean;
  isFromCache: boolean;
  hasError: boolean;
  isStale: boolean;
  statusMessage: string;
}

type RefreshFeedResult = NewsFeedLayoutProps;

export const NewsFeedTemplate = (props: NewsFeedLayoutProps) => {
  const { uiLocale } = useGlobalization();
  const [layoutProps, setLayoutProps] =
    React.useState<NewsFeedLayoutProps>(props);
  const [isLoading, setIsLoading] = React.useState(true);
  const [isRefreshing, setIsRefreshing] = React.useState(false);
  const [activeTocIndex, setActiveTocIndex] = React.useState<number | null>(
    null,
  );
  const [selectedTags, setSelectedTags] = React.useState<ReadonlySet<string>>(
    () => new Set(),
  );
  const scrollPaneRef = React.useRef<HTMLDivElement | null>(null);

  const getPublishedTimestamp = React.useCallback(
    (item: NewsFeedItem): number | null => {
      if (!item.publishedAtUtc) {
        return null;
      }

      const timestamp = Date.parse(item.publishedAtUtc);
      return Number.isNaN(timestamp) ? null : timestamp;
    },
    [],
  );

  const loadFeed = usePageCommand<RefreshFeedResult>("LoadFeed", {
    after: (result) => {
      if (result) {
        setLayoutProps(result);
      }

      setIsLoading(false);
    },
  });

  const refreshFeed = usePageCommand<RefreshFeedResult>("RefreshFeed", {
    after: (result) => {
      if (result) {
        setLayoutProps(result);
      }

      setIsRefreshing(false);
    },
  });

  const handleRefreshClick = React.useCallback(async () => {
    setIsRefreshing(true);

    await refreshFeed.execute();
  }, [refreshFeed]);

  const handleTocItemClick = React.useCallback((index: number) => {
    setActiveTocIndex(index);

    // Found by data attribute, not a ref: the React Compiler lint rules forbid reading refs
    // from a handler created during render
    const target = document.querySelector<HTMLElement>(
      `[data-news-feed-item="${index}"]`,
    );
    if (!target) {
      return;
    }

    target.scrollIntoView({ behavior: "smooth", block: "start" });
  }, []);

  React.useEffect(() => {
    void loadFeed.execute();
    // eslint-disable-next-line react-hooks/exhaustive-deps -- load the feed once, on first render; usePageCommand returns a new object on every render
  }, []);

  const sortedItems = React.useMemo(
    () =>
      [...layoutProps.feedItems].sort((a, b) => {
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
      }),
    [layoutProps.feedItems, getPublishedTimestamp],
  );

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

  // Tags a refresh removed stay selected but stop filtering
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
  }, [visibleItems, getPublishedTimestamp, uiLocale]);

  React.useEffect(() => {
    if (isLoading || typeof window === "undefined") {
      return;
    }

    // Nudge host/container layout observers after async content changes.
    const frameId = window.requestAnimationFrame(() => {
      window.dispatchEvent(new Event("resize"));
    });

    return () => {
      window.cancelAnimationFrame(frameId);
    };
  }, [isLoading, visibleItems.length]);

  return (
    <main className="pnf-stage flex h-full flex-col overflow-hidden p-4 md:p-8">
      <div className="mx-auto flex h-full w-full max-w-7xl flex-col gap-6">
        {isLoading ? (
          <NewsFeedLoadingSkeleton />
        ) : (
          <>
            {layoutProps.hasError && layoutProps.isStale ? (
              <NotificationBarWarning noBoldWeight>
                {layoutProps.statusMessage}
              </NotificationBarWarning>
            ) : null}
            {layoutProps.hasError && !layoutProps.isStale ? (
              <NotificationBarAlert noBoldWeight>
                {layoutProps.statusMessage || "Feed loading failed."}
              </NotificationBarAlert>
            ) : null}

            <section className="grid min-h-0 flex-1 grid-cols-1 gap-4 lg:grid-cols-[390px_minmax(0,1fr)]">
              {/* Sidebar — table of contents + refresh */}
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
                  <h2 className="font-[var(--pnf-heading-font)] text-2xl font-bold leading-tight text-[var(--color-text-default-on-light)]">
                    {layoutProps.feedTitle}
                  </h2>
                  {layoutProps.feedShortDescription ? (
                    <p className="text-sm leading-7 text-[var(--color-text-low-emphasis)]">
                      {layoutProps.feedShortDescription}
                    </p>
                  ) : null}
                </div>

                <NewsFeedTagFilter
                  tags={tagCounts}
                  selectedTags={activeTags}
                  onToggle={handleTagToggle}
                  onClear={handleTagClear}
                />

                <div className="mt-3 min-h-0 flex-1 space-y-2 overflow-y-auto pr-1">
                  {tocGroups.length > 0 ? (
                    tocGroups.map((group) => (
                      <div key={group.label} className="space-y-3">
                        <h3 className="border-b border-[var(--pnf-border)] pb-1 text-xs font-semibold uppercase tracking-[0.12em] text-[var(--color-text-low-emphasis)]">
                          {group.label}
                        </h3>

                        <div className="pnf-toc-entries">
                          {group.entries.map(({ item, index }) => (
                            <MenuItem
                              key={`toc-${item.heading}-${index}`}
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
                              onClick={() => {
                                handleTocItemClick(index);
                              }}
                            />
                          ))}
                        </div>
                      </div>
                    ))
                  ) : (
                    <p className="rounded-md border border-dashed border-[var(--pnf-border)] px-3 py-4 text-sm text-[var(--color-text-low-emphasis)]">
                      No items available.
                    </p>
                  )}
                </div>

                <div className="mt-auto space-y-3 border-t border-[var(--pnf-border)] pt-3">
                  <Button
                    color={ButtonColor.Secondary}
                    size={ButtonSize.XS}
                    fillContainer
                    inProgress={isRefreshing}
                    disabled={isRefreshing}
                    onClick={() => void handleRefreshClick()}
                  >
                    Refresh feed
                  </Button>

                  <p className="mt-2 text-xs text-[var(--color-text-low-emphasis)]">
                    Last updated:{" "}
                    {layoutProps.lastRetrievedUtc
                      ? new Date(layoutProps.lastRetrievedUtc).toLocaleString(
                          uiLocale,
                          {
                            dateStyle: "medium",
                            timeStyle: "short",
                          },
                        )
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
                <div
                  ref={scrollPaneRef}
                  className="h-full space-y-5 overflow-y-auto pr-1 md:pr-2"
                >
                  {tocGroups.length > 0 ? (
                    tocGroups.map((group) => (
                      <div key={`pane-${group.label}`} className="space-y-3">
                        <h3 className="sticky top-0 z-10 border-b border-[var(--pnf-border)] bg-[var(--color-paper-background)] pb-1 text-xs font-semibold uppercase tracking-[0.12em] text-[var(--color-text-low-emphasis)] backdrop-blur-sm">
                          {group.label}
                        </h3>

                        <div className="space-y-4">
                          {group.entries.map(({ item, index }) => (
                            <div
                              key={`${item.heading}-${index}`}
                              data-news-feed-item={index}
                              className="pnf-stagger-item scroll-mt-6"
                            >
                              <NewsFeedCard item={item} />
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
                          Trigger a refresh to try loading new content from the
                          community feed.
                        </p>
                      </div>
                    </section>
                  )}
                </div>
              </Paper>
            </section>
          </>
        )}
      </div>
    </main>
  );
};

export default NewsFeedTemplate;
