import { cn } from "../lib/cn";
import { MenuItem } from "./design-system/MenuItem";

export interface FeedSwitchEntry {
  /** Feed name, or `null` for the All feeds view. */
  name: string | null;
  title: string;
  status: string;
  hasError: boolean;
}

interface NewsFeedSwitchProps {
  entries: FeedSwitchEntry[];
  selected: string | null;
  onSelect: (name: string | null) => void;
}

/**
 * Switches between feeds and the All feeds view. A failing feed shows its status in alert color.
 */
export const NewsFeedSwitch = ({
  entries,
  selected,
  onSelect,
}: NewsFeedSwitchProps) => (
  <nav
    aria-label="Feeds"
    className="space-y-2 border-t border-[var(--pnf-border)] pt-3"
    data-testid="news-feed-switch"
  >
    <h3 className="text-xs font-semibold uppercase tracking-[0.12em] text-[var(--color-text-low-emphasis)]">
      Feeds
    </h3>
    <div className="pnf-toc-entries">
      {entries.map((entry) => (
        <MenuItem
          key={entry.name ?? "all"}
          primaryLabel={entry.title}
          secondaryLabel={entry.status}
          selected={selected === entry.name}
          className={cn(entry.hasError && "pnf-switch-error")}
          onClick={() => {
            onSelect(entry.name);
          }}
        />
      ))}
    </div>
  </nav>
);
