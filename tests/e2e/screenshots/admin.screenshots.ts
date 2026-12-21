import { test } from "@playwright/test";
import { NewsFeedPage } from "../admin/newsFeedPage";
import { capture } from "../shared/screenshot";

// README screenshots of this repository's administration UI, starting signed in. The feed shows
// headless items only when the KenticoLabsNewsFeed:Feeds keys are valid; admin-setup makes them so (docs/Contributing-Setup.md).
test("news feed page", async ({ page }) => {
  const newsFeed = new NewsFeedPage(page);

  await newsFeed.goto();
  await newsFeed.expectLoaded();

  await capture(page, "admin-news-feed");
});
