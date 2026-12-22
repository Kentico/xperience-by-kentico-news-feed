import { expect, test } from "@playwright/test";
import { AdminShellPage } from "../admin/adminShellPage";
import { NewsFeedPage } from "../admin/newsFeedPage";
import { capture } from "../shared/screenshot";

// README screenshots of this repository's administration UI, starting signed in. The headless feeds show
// items only when the KenticoLabsNewsFeed:Feeds keys are valid; admin-setup makes them so
// (docs/Contributing-Setup.md). The RSS feeds come from the internet.
test("dashboard with the headless channels and news feed tiles", async ({
  page,
}) => {
  const shell = new AdminShellPage(page);
  await shell.goto();
  await shell.expectSignedIn();

  // Outline the two tiles the README talks about
  for (const name of ["Headless channels", "Product News"]) {
    const tile = shell.dashboardTile(name);
    await expect(tile).toBeVisible();
    await tile.evaluate((element) => {
      element.style.outline = "3px solid #f05a22";
      element.style.outlineOffset = "4px";
      element.style.borderRadius = "8px";
    });
  }

  await capture(page, "admin-dashboard");
});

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
