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
    await newsFeed.selectFeed("Product news");
    await newsFeed.expectRefreshCompletes();
  });

  test("opens on All feeds and switches between feeds", async ({ page }) => {
    const newsFeed = new NewsFeedPage(page);

    await newsFeed.goto();
    await expect(newsFeed.title).toHaveText("All feeds");
    await expect(newsFeed.refreshButton).toHaveText("Refresh all feeds");

    await newsFeed.selectFeed("Events");
    await expect(newsFeed.refreshButton).toHaveText("Refresh feed");

    await newsFeed.selectFeed("All feeds");
    await expect(newsFeed.refreshButton).toHaveText("Refresh all feeds");
    await newsFeed.expectRefreshCompletes();
  });

  test("marks cards seen once they have been in view", async ({ page }) => {
    const newsFeed = new NewsFeedPage(page);

    await newsFeed.goto();
    await newsFeed.resetReadState();
    await newsFeed.selectFeed("Product news");
    expect(await newsFeed.cards.count()).toBeGreaterThan(1);

    // The first card is in view, so it turns seen after a second; the last card is out of view
    await expect(newsFeed.cards.first()).toHaveAttribute("data-new", "false");
    await expect(newsFeed.cards.last()).toHaveAttribute("data-new", "true");

    // The state is kept across a reload
    await page.reload();
    await newsFeed.expectLoaded();
    await newsFeed.selectFeed("Product news");
    await expect(newsFeed.cards.first()).toHaveAttribute("data-new", "false");
  });

  test("marks an item read when its call to action is opened", async ({
    page,
  }) => {
    const newsFeed = new NewsFeedPage(page);

    await newsFeed.goto();
    await newsFeed.resetReadState();
    await newsFeed.selectFeed("Product news");

    // Seen is not read: an item with a call to action stays unread until it is opened
    const card = newsFeed.cards.filter({ has: page.getByRole("link") }).first();
    await expect(card).toHaveAttribute("data-new", "false");
    await expect(card).toHaveAttribute("data-read", "false");

    const popup = page.waitForEvent("popup");
    await card.getByRole("link").click();
    await (await popup).close();

    await expect(card).toHaveAttribute("data-read", "true");
    await expect(card.getByTestId("news-feed-item-opened")).toBeVisible();
  });

  test("marks all items read", async ({ page }) => {
    const newsFeed = new NewsFeedPage(page);

    await newsFeed.goto();
    await newsFeed.resetReadState();
    await expect(newsFeed.newCards.first()).toBeVisible();

    await newsFeed.markAllReadButton.click();
    await expect(newsFeed.newCards).toHaveCount(0);
    await expect(
      page.locator('[data-news-feed-item][data-read="false"]'),
    ).toHaveCount(0);
    await expect(newsFeed.markAllReadButton).toBeDisabled();
    // Read, but not opened: "Opened" marks only calls to action that were clicked
    await expect(page.getByTestId("news-feed-item-opened")).toHaveCount(0);

    await page.reload();
    await newsFeed.expectLoaded();
    await expect(newsFeed.cards.first()).toBeVisible();
    await expect(newsFeed.newCards).toHaveCount(0);
  });

  test("filters the feed by tag", async ({ page }) => {
    const newsFeed = new NewsFeedPage(page);

    await newsFeed.goto();
    // One feed, so the counts do not change while other feeds load
    await newsFeed.selectFeed("Product news");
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
