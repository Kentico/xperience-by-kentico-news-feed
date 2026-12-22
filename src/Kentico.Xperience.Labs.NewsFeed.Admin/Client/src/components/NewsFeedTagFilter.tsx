import { Checkbox, CheckboxSize } from "@kentico/xperience-admin-components";

export interface TagCount {
  tag: string;
  count: number;
}

interface NewsFeedTagFilterProps {
  tags: TagCount[];
  selectedTags: ReadonlySet<string>;
  onToggle: (tag: string, checked: boolean) => void;
  onClear: () => void;
}

/**
 * Filters the feed by the tags its items carry. An item shows when it has any selected tag.
 */
export const NewsFeedTagFilter = ({
  tags,
  selectedTags,
  onToggle,
  onClear,
}: NewsFeedTagFilterProps) => {
  if (tags.length === 0) {
    return null;
  }

  return (
    <fieldset
      className="relative space-y-2 border-t border-[var(--pnf-border)] pt-3"
      data-testid="news-feed-tag-filter"
    >
      {/* The legend is the fieldset's first child so it names the group; Clear is positioned beside it */}
      <legend className="float-left w-full text-xs font-semibold uppercase tracking-[0.12em] text-[var(--color-text-low-emphasis)]">
        Filter by tag
      </legend>
      {selectedTags.size > 0 ? (
        <button
          type="button"
          className="absolute right-0 top-3 cursor-pointer text-xs text-[var(--pnf-accent)] hover:underline"
          onClick={onClear}
        >
          Clear
        </button>
      ) : null}

      <div className="clear-left max-h-40 space-y-1 overflow-y-auto pr-1">
        {tags.map(({ tag, count }) => (
          <Checkbox
            key={tag}
            size={CheckboxSize.S}
            label={`${tag} (${count.toString()})`}
            checked={selectedTags.has(tag)}
            onChange={(_, checked) => {
              onToggle(tag, checked);
            }}
          />
        ))}
      </div>
    </fieldset>
  );
};
