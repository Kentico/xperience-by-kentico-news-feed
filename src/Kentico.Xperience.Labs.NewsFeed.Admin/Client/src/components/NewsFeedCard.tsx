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
  /** The feed's title, shown as a badge in the All feeds view. */
  feedTitle?: string;
}

export const NewsFeedCard = ({ item, feedTitle }: NewsFeedCardProps) => {
  const { uiLocale } = useGlobalization();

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
      {publishedDate || feedTitle ? (
        <div className="mb-3 flex flex-wrap items-center gap-2">
          {feedTitle ? (
            <Tag label={feedTitle} mode={TagMode.Dark} readOnly />
          ) : null}
          {publishedDate ? (
            <p className="text-xs font-medium uppercase tracking-[0.08em] text-[var(--color-text-low-emphasis)]">
              {publishedDate}
            </p>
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

      {item.tags.length > 0 ? (
        <div className="flex flex-wrap gap-2 mb-3">
          {item.tags.map((tag) => (
            <Tag key={tag} label={tag} mode={TagMode.Blue} readOnly />
          ))}
        </div>
      ) : null}

      <div
        className="pnf-richtext"
        dangerouslySetInnerHTML={{ __html: item.descriptionHtml || "" }}
      />

      {item.ctaLabel && item.ctaUrl ? (
        <div className="mt-5">
          <LinkButton
            label={item.ctaLabel}
            href={item.ctaUrl}
            target="_blank"
          />
        </div>
      ) : null}
    </Card>
  );
};
