import { expect, test } from "@playwright/test";
import { NewsFeedPage } from "../admin/newsFeedPage";
import { capture } from "../shared/screenshot";

// README screenshots of this repository's administration UI, starting signed in. The headless feeds show
// items only when the KenticoLabsNewsFeed:Feeds keys are valid; admin-setup makes them so
// (docs/Contributing-Setup.md). The RSS feeds come from the internet.
test("news feed page", async ({ page }) => {
  const newsFeed = new NewsFeedPage(page);

  await newsFeed.goto();
  await expect(newsFeed.cards.first()).toBeVisible();

  await capture(page, "admin-news-feed");
});

test("all feeds view", async ({ page }) => {
  const newsFeed = new NewsFeedPage(page);

  await newsFeed.goto();
  await newsFeed.selectFeed("All feeds");
  // Every switch entry has finished loading
  await expect(newsFeed.feedSwitch.getByText("Loading…")).toHaveCount(0, {
    timeout: 60_000,
  });

  await capture(page, "admin-news-feed-all");
});
