import { MenuItem, Select } from "@kentico/xperience-admin-components";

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

// Feed names match [a-z0-9-]+, so this cannot collide with a feed. The Select reports an empty string on
// clear, so All feeds needs a value of its own.
const ALL_FEEDS_VALUE = "__all";

/**
 * Picks the feed to show, or All feeds. A dropdown, so the number of feeds does not change the sidebar layout.
 * Each option shows the feed's status; a failing feed is shown in alert color.
 */
export const NewsFeedSwitch = ({
  entries,
  selected,
  onSelect,
}: NewsFeedSwitchProps) => (
  <div data-testid="news-feed-switch">
    <Select
      aria-label="Feed"
      value={selected ?? ALL_FEEDS_VALUE}
      maxContentHeight="420px"
      onChange={(value) => {
        if (value) {
          onSelect(value === ALL_FEEDS_VALUE ? null : value);
        }
      }}
    >
      {entries.map((entry) => (
        <MenuItem
          key={entry.name ?? ALL_FEEDS_VALUE}
          value={entry.name ?? ALL_FEEDS_VALUE}
          primaryLabel={entry.title}
          secondaryLabel={entry.status}
          destructive={entry.hasError}
          selected={selected === entry.name}
        />
      ))}
    </Select>
  </div>
);
