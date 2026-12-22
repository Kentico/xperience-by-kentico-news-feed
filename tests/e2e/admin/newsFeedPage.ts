import { expect, type Locator, type Page } from "@playwright/test";
import { adminBaseUrl } from "../shared/config";
import { AdminShellPage } from "./adminShellPage";

// The News Feed application that examples/DancingGoat/Program.cs registers ([UIApplication] slug,
// name, and category) with NewsFeedTemplatePage from src/Kentico.Xperience.Labs.NewsFeed.Admin and
// its React template (Client/src/layouts/NewsFeedTemplate.tsx).
const applicationSlug = "product-news";
const applicationName = "Product News";
const categoryName = "Dancing Goat";

export class NewsFeedPage {
  constructor(private readonly page: Page) {}

  // "Refresh feed" for one feed, "Refresh all feeds" in the All feeds view
  get refreshButton(): Locator {
    return this.page.getByRole("button", {
      name: /^Refresh (feed|all feeds)$/,
    });
  }

  // The feed picker is the admin Select (combobox "Feed"); its open list is an action menu of menu items
  get feedPicker(): Locator {
    return this.page.getByRole("combobox", { name: "Feed" });
  }

  get feedOptions(): Locator {
    return this.page.getByTestId("action-menu").getByTestId("menu-item");
  }

  // Clicking the open picker closes it, so open it only when closed
  async openFeedPicker(): Promise<void> {
    if (await this.feedOptions.first().isVisible()) {
      return;
    }
    await this.feedPicker.click();
    await expect(this.feedOptions.first()).toBeVisible();
  }

  // Each feed loads on its own; the picker shows "Loading…" for a feed until it has loaded.
  // Leaves the picker open.
  async expectAllFeedsLoaded(): Promise<void> {
    await this.openFeedPicker();
    await expect(this.feedOptions.getByText("Loading…")).toHaveCount(0, {
      timeout: 60_000,
    });
  }

  get title(): Locator {
    return this.page.getByTestId("news-feed-title");
  }

  get tagFilter(): Locator {
    return this.page.getByTestId("news-feed-tag-filter");
  }

  get cards(): Locator {
    return this.page.locator("[data-news-feed-item]");
  }

  // Cards not seen yet (New badge)
  get newCards(): Locator {
    return this.page.locator('[data-news-feed-item][data-new="true"]');
  }

  get markAllReadButton(): Locator {
    return this.page.getByRole("button", { name: "Mark all as read" });
  }

  // Seen and read state is in local storage, one key per feed and user. Resets every feed to "nothing seen",
  // whatever the seeded items' dates, then reloads.
  async resetReadState(): Promise<void> {
    await this.page.evaluate(() => {
      Object.keys(window.localStorage)
        .filter((key) => key.startsWith("kentico-labs-news-feed:"))
        .forEach((key) => {
          window.localStorage.setItem(
            key,
            JSON.stringify({
              version: 3,
              lastSeenUtc: "2000-01-01T00:00:00.000Z",
              seenIds: [],
              readIds: [],
            }),
          );
        });
    });
    await this.page.reload();
    await this.expectLoaded();
  }

  async goto(): Promise<void> {
    await this.page.goto(`${adminBaseUrl}/${applicationSlug}`);
    await this.expectLoaded();
  }

  // Navigates the way a user would, proving the site's UICategory and
  // UIApplication render in the shell, not only that the route resolves.
  async gotoViaNavigation(): Promise<void> {
    const shell = new AdminShellPage(this.page);
    await shell.goto();
    await shell.openCategory(categoryName);

    await this.page
      .locator(`a[href$="/admin/${applicationSlug}"]`)
      .filter({ hasText: applicationName })
      .first()
      .click();

    await expect(this.page).toHaveURL(
      new RegExp(`/admin/${applicationSlug}$`, "i"),
    );
    await this.expectLoaded();
  }

  // The button is enabled once the selected view's LoadFeed page command returns
  async expectLoaded(): Promise<void> {
    await expect(this.refreshButton).toBeEnabled({ timeout: 30_000 });
  }

  async selectFeed(title: string): Promise<void> {
    await this.openFeedPicker();
    await this.feedOptions
      .filter({ has: this.page.getByText(title, { exact: true }) })
      .click();
    await expect(this.title).toHaveText(title);
    await this.expectLoaded();
  }

  // Close notifications that can cover the Refresh button
  async closeNotifications(): Promise<void> {
    const close = this.page.getByRole("button", { name: "Close notification" });
    for (let i = 0; i < 5 && (await close.count()) > 0; i++) {
      await close.first().click();
    }
    await expect(close).toHaveCount(0, { timeout: 10_000 });
  }

  // Runs the RefreshFeed page command; the button is disabled while it runs
  async expectRefreshCompletes(): Promise<void> {
    await this.closeNotifications();
    await this.refreshButton.click();
    await expect(this.refreshButton).toBeEnabled({ timeout: 60_000 });
  }
}
