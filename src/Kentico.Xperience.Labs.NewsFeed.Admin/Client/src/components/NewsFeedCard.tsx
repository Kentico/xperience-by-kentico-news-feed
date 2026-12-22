import * as React from "react";
import { useGlobalization } from "@kentico/xperience-admin-base";

import { LinkButton } from "./design-system/Button/LinkButton";
import { Card } from "./design-system/Card/Card";
import { Tag } from "./design-system/Tag/Tag";
import { TagMode } from "./design-system/Tag/Tag.types";

export interface NewsFeedItem {
  id: string;
  feedName: string;
  heading: string;
  descriptionHtml: string;
  ctaLabel?: string;
  ctaUrl?: string;
  imageUrl?: string;
  tags: string[];
  publishedAtUtc?: string;
}

interface NewsFeedCardProps {
  item: NewsFeedItem;
  /** The feed's title, shown before the date in the All feeds view. */
  feedTitle?: string;
  /** Tags picked in the tag filter. They show first and are never hidden. */
  filterTags?: ReadonlySet<string>;
  /** Not seen yet: shows the New badge, which fades out once the card has been in view. */
  isNew?: boolean;
  /** The call to action was clicked: shows "Opened" beside it. */
  isOpened?: boolean;
  /** Called when the call to action is opened (click or middle click). */
  onCtaOpen?: () => void;
}

/** Tags shown before the rest collapse into a "+N" tag. */
const VISIBLE_TAGS = 3;

export const NewsFeedCard = ({
  item,
  feedTitle,
  filterTags,
  isNew = false,
  isOpened = false,
  onCtaOpen,
}: NewsFeedCardProps) => {
  const { uiLocale } = useGlobalization();

  const { shownTags, hiddenTags } = React.useMemo(() => {
    const matching = item.tags.filter((tag) => filterTags?.has(tag));
    const others = item.tags.filter((tag) => !filterTags?.has(tag));
    const room = Math.max(VISIBLE_TAGS - matching.length, 0);
    // Hiding a single tag saves no room, so show it instead of "+1".
    const shownOthers =
      others.length - room <= 1 ? others : others.slice(0, room);

    return {
      shownTags: [...matching, ...shownOthers],
      hiddenTags: others.slice(shownOthers.length),
    };
  }, [item.tags, filterTags]);

  const publishedDate = React.useMemo(() => {
    if (!item.publishedAtUtc) {
      return null;
    }

    const timestamp = Date.parse(item.publishedAtUtc);
    if (Number.isNaN(timestamp)) {
      return null;
    }

    return new Date(timestamp).toLocaleDateString(uiLocale, {
      dateStyle: "medium",
    });
  }, [item.publishedAtUtc, uiLocale]);

  return (
    <Card headline={item.heading || "Untitled update"}>
      {item.tags.length > 0 || publishedDate || feedTitle || isNew ? (
        <div className="mb-3 flex flex-wrap items-center gap-x-4 gap-y-2">
          {publishedDate || feedTitle || isNew ? (
            <p className="text-xs font-medium uppercase tracking-[0.08em] text-[var(--color-text-low-emphasis)]">
              {/* Stays in the DOM when read, so it can fade out */}
              <span
                className="pnf-new-badge"
                data-seen={isNew ? undefined : "true"}
                aria-hidden={!isNew}
                data-testid="news-feed-item-new"
              >
                New
              </span>
              {feedTitle ? (
                <span
                  className="font-semibold text-[var(--pnf-accent-strong)]"
                  data-testid="news-feed-item-feed"
                >
                  {feedTitle}
                </span>
              ) : null}
              {feedTitle && publishedDate ? (
                <span aria-hidden="true"> · </span>
              ) : null}
              {publishedDate}
            </p>
          ) : null}
          {item.tags.length > 0 ? (
            <div className="ml-auto flex flex-wrap justify-end gap-2">
              {shownTags.map((tag) => (
                <Tag key={tag} label={tag} mode={TagMode.Blue} readOnly />
              ))}
              {hiddenTags.length > 0 ? (
                <span
                  className="cursor-default"
                  title={hiddenTags.join(", ")}
                  data-testid="news-feed-item-more-tags"
                >
                  {/* aria-label is ignored on a plain span: screen readers get the hidden tags as text */}
                  <span className="sr-only">
                    {`${hiddenTags.length.toString()} more tags: ${hiddenTags.join(", ")}`}
                  </span>
                  <span aria-hidden="true">
                    <Tag
                      label={`+${hiddenTags.length}`}
                      mode={TagMode.Light}
                      readOnly
                    />
                  </span>
                </span>
              ) : null}
            </div>
          ) : null}
        </div>
      ) : null}

      {item.imageUrl ? (
        <img
          className="pnf-card-image"
          src={item.imageUrl}
          alt=""
          loading="lazy"
        />
      ) : null}

      <div
        className="pnf-richtext"
        dangerouslySetInnerHTML={{ __html: item.descriptionHtml || "" }}
      />

      {item.ctaLabel && item.ctaUrl ? (
        <div className="mt-5 flex items-center gap-3">
          <LinkButton
            label={item.ctaLabel}
            href={item.ctaUrl}
            target="_blank"
            onClick={onCtaOpen}
            onAuxClick={(event) => {
              // Middle click opens the link too
              if (event.button === 1) {
                onCtaOpen?.();
              }
            }}
          />
          {isOpened ? (
            <span
              className="text-xs font-medium text-[var(--color-text-low-emphasis)]"
              data-testid="news-feed-item-opened"
            >
              <span aria-hidden="true">✓ </span>Opened
            </span>
          ) : null}
        </div>
      ) : null}
    </Card>
  );
};
