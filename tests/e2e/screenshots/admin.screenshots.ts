import { test } from "@playwright/test";
import { NewsFeedPage } from "../admin/newsFeedPage";
import { capture } from "../shared/screenshot";

// README screenshots of this repository's administration UI, starting signed in. The feed shows
// items only when KenticoLabsNewsFeed:BearerToken holds a valid headless API key (docs/Contributing-Setup.md).
test("news feed page", async ({ page }) => {
  const newsFeed = new NewsFeedPage(page);

  await newsFeed.goto();
  await newsFeed.expectLoaded();

  await capture(page, "admin-news-feed");
});
