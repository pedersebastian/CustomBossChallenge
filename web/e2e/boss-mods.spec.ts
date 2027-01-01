import { bossModsFromGitHub, expect, open, test } from "./fixtures";

// The Boss mods page (#509) with GitHub's answers made up: what only a real browser shows, such as icons that load or don't

test("shows a card per mod, with its icon or its first letter", async ({ page }) => {
  await bossModsFromGitHub(page, "list");
  await open(page, "boss-mods.html");
  await expect(page.locator(".boss-mod")).toHaveCount(3);

  const first = page.locator(".boss-mod", { has: page.getByRole("heading", { name: "First Boss" }) });
  await expect(first.getByText("Verified by Mod Helper")).toBeVisible();
  await expect.poll(() => first.locator("img").evaluate((img: HTMLImageElement) => img.naturalWidth)).toBeGreaterThan(0);
  await expect(first.getByRole("link", { name: "Download First Boss" })).toHaveAttribute(
    "href",
    "https://github.com/someone/FirstBoss/releases/latest",
  );

  const third = page.locator(".boss-mod", { has: page.getByRole("heading", { name: "Third" }) });
  await third.scrollIntoViewIfNeeded();
  await expect(third.locator(".boss-mod-icon.none")).toHaveText("T");
});

test("Try again asks GitHub again after its limit, and the list is kept for the next visit", async ({ page }) => {
  await bossModsFromGitHub(page, "limit");
  await open(page, "boss-mods.html");
  await expect(page.locator("#boss-mods .error")).toContainText("Try again in a few minutes");

  // The newest route answers. Taking the old ones away (unrouteAll) while an icon is on its way fails the test now and
  // then: "Route is already handled"
  await bossModsFromGitHub(page, "list");
  await page.getByRole("button", { name: "Try again" }).click();
  await expect(page.locator(".boss-mod")).toHaveCount(3);

  // GitHub is blocked again: the list comes from the browser
  await page.route(/^https:\/\/[^/]*github/, (route) => route.abort("blockedbyclient"));
  await open(page, "boss-mods.html");
  await expect(page.locator(".boss-mod")).toHaveCount(3);
});
