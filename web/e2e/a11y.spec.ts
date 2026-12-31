import AxeBuilder from "@axe-core/playwright";
import type { Page } from "@playwright/test";
import { bossModsFromGitHub, EXAMPLE_CODES, expect, open, PAGES, test } from "./fixtures";

// axe-core scans of every page and the states that show more of it, in both projects (desktop 1280x800 and mobile
// 375x812). WCAG 2.2 AA, as far as axe can check it.
const TAGS = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"];

const [CODE_A, CODE_B] = EXAMPLE_CODES;

interface State {
  name: string;
  path: string;
  /** Before the page is opened */
  prepare?: (page: Page) => Promise<void>;
  setup?: (page: Page) => Promise<void>;
}

const STATES: State[] = [
  ...PAGES.map((path) => ({ name: path, path })),
  { name: "index.html with a code", path: `index.html#code=${CODE_A}` },
  // Its note links to the mod it needs (#517)
  { name: "index.html with a boss mod's code", path: "index.html#code=CBC8:q1bKV7KqVnLKLy5WslJyz8xJSU3Kyc_PU6rVUUpWsqqurQUA" },
  { name: "compare.html with two codes", path: `compare.html#a=${CODE_A}&b=${CODE_B}` },
  {
    name: "index.html with What's new open",
    path: "index.html",
    setup: async (page) => {
      await page.click("#whats-new");
      await expect(page.locator("dialog#whats-new-dialog")).toBeVisible();
    },
  },
  // PAGES has it with GitHub blocked, which shows that it didn't answer
  { name: "boss-mods.html with mods", path: "boss-mods.html", prepare: (page) => bossModsFromGitHub(page, "list") },
  { name: "boss-mods.html without mods", path: "boss-mods.html", prepare: (page) => bossModsFromGitHub(page, "none") },
  {
    name: "studio.html after Start from a share code",
    path: "studio.html",
    setup: async (page) => {
      await page.click("#start-from summary");
      await page.fill("#start-code", CODE_A);
      await page.click("#start-load");
      await expect(page.locator("#studio-code")).toHaveValue(/^CBC\d+:/);
    },
  },
];

/**
 * past-events.html draws each event only once it is near the screen (content-visibility: auto on .past-event). axe then
 * takes the buttons of events off the screen for covered by each other and reports them under target-size, so the
 * scan draws them all first.
 */
const DRAW_EVERYTHING = ".past-event { content-visibility: visible !important; }";

function summary(violations: Awaited<ReturnType<AxeBuilder["analyze"]>>["violations"]): string[] {
  return violations.map((v) => `${v.id} (${v.impact}): ${v.help} at ${v.nodes.slice(0, 5).map((n) => n.target.join(" ")).join(", ")}`);
}

for (const state of STATES) {
  test(`axe: ${state.name}`, async ({ page }) => {
    // past-events.html lists every boss event, which takes axe a while
    test.setTimeout(120_000);
    await state.prepare?.(page);
    await open(page, state.path);
    await state.setup?.(page);
    if (state.path.startsWith("past-events.html")) await page.addStyleTag({ content: DRAW_EVERYTHING });
    const { violations } = await new AxeBuilder({ page }).withTags(TAGS).analyze();
    expect(summary(violations)).toEqual([]);
  });
}

// Headings that skip a level (h2 then h4): axe only has this as a best practice, not a WCAG rule, so it's checked here
for (const path of PAGES) {
  test(`headings don't skip a level: ${path}`, async ({ page }) => {
    await open(page, path);
    const skips = await page.evaluate(() => {
      const shown = [...document.querySelectorAll<HTMLElement>("h1, h2, h3, h4, h5, h6")].filter(
        (h) => !h.closest("[hidden], dialog:not([open])") && h.getClientRects().length > 0,
      );
      const out: string[] = [];
      let last = 0;
      for (const h of shown) {
        const level = Number(h.tagName[1]);
        if (last && level > last + 1) out.push(`${h.tagName} "${h.textContent!.trim().slice(0, 40)}" after an H${last}`);
        last = level;
      }
      return out;
    });
    expect(skips).toEqual([]);
  });
}
