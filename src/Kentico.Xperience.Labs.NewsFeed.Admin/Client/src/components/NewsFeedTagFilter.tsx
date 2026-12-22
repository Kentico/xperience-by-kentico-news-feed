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
      className="space-y-2 border-t border-[var(--pnf-border)] pt-3"
      data-testid="news-feed-tag-filter"
    >
      <div className="flex items-center justify-between">
        <legend className="text-xs font-semibold uppercase tracking-[0.12em] text-[var(--color-text-low-emphasis)]">
          Filter by tag
        </legend>
        {selectedTags.size > 0 ? (
          <button
            type="button"
            className="cursor-pointer text-xs text-[var(--pnf-accent)] hover:underline"
            onClick={onClear}
          >
            Clear
          </button>
        ) : null}
      </div>

      <div className="max-h-40 space-y-1 overflow-y-auto pr-1">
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
