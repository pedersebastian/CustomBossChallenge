import { test as base, expect, type Page } from "@playwright/test";
import examples from "../src/data/examples.json" with { type: "json" };

/** The example share codes the main page offers, as test input that is known to be good */
export const EXAMPLE_CODES: string[] = examples.map((e) => e.code);

/** Every page of the site; 404.html is what GitHub Pages serves for an unknown path */
export const PAGES = ["index.html", "compare.html", "studio.html", "past-events.html", "stats.html", "boss-mods.html", "404.html"] as const;

/**
 * The test with two additions for every test:
 * - nothing leaves the preview server: GoatCounter (and any other outside host) is blocked, so a test run counts no
 *   visits and doesn't depend on the network;
 * - an uncaught error in any page of the test fails it.
 */
export const test = base.extend<{ pageErrors: string[] }>({
  context: async ({ context, baseURL }, use) => {
    const origin = new URL(baseURL!).origin;
    await context.route("**/*", (route) =>
      route.request().url().startsWith(origin) ? route.continue() : route.abort("blockedbyclient"),
    );
    await use(context);
  },
  pageErrors: [
    async ({ context }, use) => {
      const errors: string[] = [];
      const watch = (page: Page) => page.on("pageerror", (error) => errors.push(`${page.url()}: ${error.stack ?? error.message}`));
      context.pages().forEach(watch);
      context.on("page", watch);
      await use(errors);
      expect(errors, "uncaught errors in the page").toEqual([]);
    },
    { auto: true },
  ],
});

export { expect };

const LONG = "Averyveryverylongnamewithoutanyspacesinit".repeat(2);

/** Repositories for bossModsFromGitHub: an ordinary one, one with the longest texts and no icon, and one without stars */
const REPOSITORIES = [
  { owner: "someone", name: "FirstBoss", stars: 12, data: { Name: "First Boss", Description: "A boss for the tests.", Version: "1.2.0", WorksOnVersion: "58.2" } },
  { owner: "a-maker-with-a-long-name-of-39-letters", name: LONG, stars: 1, data: { Name: LONG, Author: LONG, Description: `${LONG} `.repeat(6), Version: `1.0-${LONG}` } },
  { owner: "third", name: "Third", stars: 0, data: { Version: "0.1.0" } },
];

/**
 * Answers boss-mods.html's requests to GitHub in this page, which the test otherwise blocks: "list" gives three mods,
 * "none" no repositories, and "limit" says the search limit is reached. Before open().
 */
export async function bossModsFromGitHub(page: Page, answer: "list" | "none" | "limit"): Promise<void> {
  const headers = { "access-control-allow-origin": "*" };
  await page.route("https://api.github.com/search/repositories?*", (route) => {
    if (answer === "limit") return route.fulfill({ status: 403, headers, json: { message: "API rate limit exceeded" } });
    const items = answer === "none" ? [] : REPOSITORIES.map(({ owner, name, stars }) => ({
      name, owner: { login: owner }, default_branch: "main", fork: false, stargazers_count: stars, pushed_at: "2026-12-30T12:00:00Z",
    }));
    return route.fulfill({ headers, json: { total_count: items.length, incomplete_results: false, items } });
  });
  await page.route("https://raw.githubusercontent.com/**", (route) => {
    const path = new URL(route.request().url()).pathname;
    if (path.endsWith("/modders.json")) return route.fulfill({ headers, json: { verified: ["someone"], banned: [], bannedMods: [] } });
    const found = REPOSITORIES.find(({ owner, name }) => path === `/${owner}/${name}/main/ModHelperData.json`);
    if (found) return route.fulfill({ headers, json: found.data });
    if (path === "/someone/FirstBoss/main/Icon.png") return route.fulfill({ headers, path: "public/icon.png" });
    return route.fulfill({ status: 404, headers, body: "404: Not Found" });
  });
}

/** How long the page must stay unchanged to count as done */
const QUIET_MS = 300;

/**
 * Opens a page and waits until it has loaded what it fetches (boss-events.json) and drawn it. Not networkidle: in
 * WebKit it sometimes never comes on stats.html, although every request has finished. Instead: the fonts are in,
 * the pages that fetch the events no longer say they are loading, nothing is aria-busy, and then nothing on the page
 * has changed for a moment. That covers a code read from the address and the Past events list, which is made in
 * batches.
 */
export async function open(page: Page, path: string): Promise<void> {
  await page.goto(path);
  await page.evaluate(() => document.fonts.ready.then(() => undefined));
  await expect(page.getByText("Loading the events…")).toHaveCount(0);
  // A part still being made says so with aria-busy, like Stats' difficulty while the events are rated: the page
  // doesn't change while it waits, so the quiet moment below could come before it is done
  await expect(page.locator('[aria-busy="true"]')).toHaveCount(0);
  await page.evaluate(
    (quiet) =>
      new Promise<void>((resolve) => {
        const done = () => {
          observer.disconnect();
          resolve();
        };
        let timer = setTimeout(done, quiet);
        const observer = new MutationObserver(() => {
          clearTimeout(timer);
          timer = setTimeout(done, quiet);
        });
        observer.observe(document, { subtree: true, childList: true, attributes: true, characterData: true });
      }),
    QUIET_MS,
  );
}

/**
 * Puts text in the main page's code box as if typed, and waits until the page has shown what it read: the result is
 * first given a marker that every outcome (setup, error, joke or empty) replaces.
 */
export async function readCode(page: Page, text: string): Promise<void> {
  await page.evaluate((value) => {
    const result = document.querySelector("#code-result")!;
    const marker = document.createElement("i");
    marker.dataset.pending = "";
    result.replaceChildren(marker);
    const input = document.querySelector<HTMLTextAreaElement>("#code-input")!;
    input.value = value;
    input.dispatchEvent(new Event("input", { bubbles: true }));
  }, text);
  await expect(page.locator("#code-result [data-pending]"), `reading ${JSON.stringify(text.slice(0, 80))}`).toHaveCount(0);
}

/** A small seeded random number generator (mulberry32), so a failing fuzz run can be repeated */
export function seeded(seed: number): () => number {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
