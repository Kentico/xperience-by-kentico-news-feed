import { expect, test } from "@playwright/test";
import { NewsFeedPage } from "../admin/newsFeedPage";
import { capture } from "../shared/screenshot";

// README screenshots of this repository's administration UI, starting signed in. The headless feeds show
// items only when the KenticoLabsNewsFeed:Feeds keys are valid; admin-setup makes them so
// (docs/Contributing-Setup.md). The RSS feeds come from the internet.
test("news feed page with the feed picker open", async ({ page }) => {
  const newsFeed = new NewsFeedPage(page);

  await newsFeed.goto();
  await newsFeed.expectAllFeedsLoaded();
  await newsFeed.selectFeed("Product news");
  await expect(newsFeed.cards.first()).toBeVisible();
  await newsFeed.openFeedPicker();

  await capture(page, "admin-news-feed");
});

test("all feeds view", async ({ page }) => {
  const newsFeed = new NewsFeedPage(page);

  // The page opens on All feeds; wait for every feed, then close the picker
  await newsFeed.goto();
  await newsFeed.expectAllFeedsLoaded();
  await newsFeed.selectFeed("All feeds");
  await expect(newsFeed.cards.first()).toBeVisible();

  await capture(page, "admin-news-feed-all");
});
