import { expect, test } from "@playwright/test";
import { NewsFeedPage } from "./newsFeedPage";

// Covers the admin page end to end: the site's UIApplication + NewsFeedTemplatePage + the React
// template calling the LoadFeed and RefreshFeed page commands. DancingGoat registers several feeds
// (examples/DancingGoat/NewsFeedServiceCollectionExtensions.cs). Its RSS feeds come from the internet,
// so the tests check the page's behavior, not feed content.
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

  test("switches between feeds and All feeds", async ({ page }) => {
    const newsFeed = new NewsFeedPage(page);

    await newsFeed.goto();
    await expect(newsFeed.title).toHaveText("Product news");

    await newsFeed.selectFeed("Events");
    await expect(newsFeed.refreshButton).toHaveText("Refresh feed");

    await newsFeed.selectFeed("All feeds");
    await expect(newsFeed.refreshButton).toHaveText("Refresh all feeds");
    await newsFeed.expectRefreshCompletes();
  });

  test("filters the feed by tag", async ({ page }) => {
    const newsFeed = new NewsFeedPage(page);

    await newsFeed.goto();
    await expect(newsFeed.cards.first()).toBeVisible();
    const total = await newsFeed.cards.count();

    // The first tag's label holds its item count: "Coffee (3)". The checkbox input sits under a styled
    // frame, so the test clicks the label.
    const label = newsFeed.tagFilter.getByText(/\(\d+\)$/).first();
    const count = Number(/\((\d+)\)$/.exec(await label.innerText())?.[1]);
    expect(count).toBeGreaterThan(0);

    await label.click();
    await expect(
      newsFeed.tagFilter.getByRole("checkbox").first(),
    ).toBeChecked();
    await expect(newsFeed.cards).toHaveCount(count);

    await newsFeed.tagFilter.getByRole("button", { name: "Clear" }).click();
    await expect(newsFeed.cards).toHaveCount(total);
  });
});
