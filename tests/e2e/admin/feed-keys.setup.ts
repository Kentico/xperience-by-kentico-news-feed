import { expect, test } from "@playwright/test";

// Runs in the `admin-setup` project: a database restored from the CI repository has no headless
// API keys, so DancingGoat's dev-only endpoint stores the hashes of the keys in its appsettings.json.
test("make the news feed API keys valid", async ({ request }) => {
  const response = await request.post("/dev/news-feed/keys", {
    headers: { "X-News-Feed-Dev-Setup": "1" },
  });

  expect(response.ok()).toBe(true);
});
