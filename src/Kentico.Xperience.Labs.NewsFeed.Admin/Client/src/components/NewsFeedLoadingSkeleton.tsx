/** Placeholder cards for the items pane while the selected view loads. */
export const NewsFeedItemsSkeleton = () => (
  <div
    className="h-full space-y-5 overflow-hidden pr-1 md:pr-2"
    data-testid="news-feed-items-loading"
  >
    {Array.from({ length: 5 }, (_, index) => (
      <div
        key={`feed-skeleton-${index.toString()}`}
        className="space-y-3 rounded-lg border border-[var(--pnf-border)] p-4"
      >
        <div className="h-3 w-32 animate-pulse rounded bg-[var(--pnf-border)]" />
        <div className="h-6 w-11/12 animate-pulse rounded bg-[var(--pnf-border)]" />
        <div className="h-4 w-full animate-pulse rounded bg-[var(--pnf-border)]" />
        <div className="h-4 w-10/12 animate-pulse rounded bg-[var(--pnf-border)]" />
      </div>
    ))}
  </div>
);
