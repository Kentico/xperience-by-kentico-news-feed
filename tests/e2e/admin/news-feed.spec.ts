import { test } from "@playwright/test";
import { NewsFeedPage } from "./newsFeedPage";

// Covers the admin page end to end: the site's UIApplication + NewsFeedTemplatePage + the React
// template calling the LoadFeed and RefreshFeed page commands. Feed content needs a headless API key
// (KenticoLabsNewsFeed:BearerToken), which a restored database does not have, so the tests check
// the page and its commands, not the feed items.
test.describe("news feed page", () => {
  test("surfaces the application in the shell navigation", async ({ page }) => {
    const newsFeed = new NewsFeedPage(page);

    await newsFeed.gotoViaNavigation();
    await newsFeed.expectLoaded();
  });

  test("refreshes the feed with the page command", async ({ page }) => {
    const newsFeed = new NewsFeedPage(page);

    await newsFeed.goto();
    await newsFeed.expectRefreshCompletes();
  });
});
