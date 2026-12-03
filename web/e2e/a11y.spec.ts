import AxeBuilder from "@axe-core/playwright";
import type { Page } from "@playwright/test";
import { EXAMPLE_CODES, expect, open, PAGES, test } from "./fixtures";

// axe-core scans of every page and the states that show more of it, in both projects (desktop 1280x800 and mobile
// 375x812). WCAG 2.2 AA, as far as axe can check it.
const TAGS = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"];

const [CODE_A, CODE_B] = EXAMPLE_CODES;

interface State {
  name: string;
  path: string;
  setup?: (page: Page) => Promise<void>;
}

const STATES: State[] = [
  ...PAGES.map((path) => ({ name: path, path })),
  { name: "index.html with a code", path: `index.html#code=${CODE_A}` },
  { name: "compare.html with two codes", path: `compare.html#a=${CODE_A}&b=${CODE_B}` },
  {
    name: "index.html with What's new open",
    path: "index.html",
    setup: async (page) => {
      await page.click("#whats-new");
      await expect(page.locator("dialog#whats-new-dialog")).toBeVisible();
    },
  },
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
 * Problems the audit of 2026-12-03 found that are not fixed yet: left out of the scans above, so those still guard
 * every other rule, and checked on their own below with test.fail. When one is fixed, its test.fail test fails: then
 * remove the entry. Branch fix/web-a11y-mobile fixes all of them: empty this list when it is merged.
 */
const KNOWN: { page: string; rule: string; project: string; why: string }[] = [
  { page: "stats.html", rule: "scrollable-region-focusable", project: "mobile", why: "the .table-scroll boxes scroll but can't be reached with the keyboard" },
  { page: "past-events.html", rule: "target-size", project: "mobile", why: "the .past-event-source links are 22 px high" },
];

const known = (path: string, project: string) =>
  KNOWN.filter((k) => path.startsWith(k.page) && k.project === project).map((k) => k.rule);

function summary(violations: Awaited<ReturnType<AxeBuilder["analyze"]>>["violations"]): string[] {
  return violations.map((v) => `${v.id} (${v.impact}): ${v.help} at ${v.nodes.slice(0, 5).map((n) => n.target.join(" ")).join(", ")}`);
}

for (const state of STATES) {
  test(`axe: ${state.name}`, async ({ page }, testInfo) => {
    // past-events.html lists every boss event, which takes axe a while
    test.setTimeout(120_000);
    await open(page, state.path);
    await state.setup?.(page);
    const builder = new AxeBuilder({ page }).withTags(TAGS);
    const skip = known(state.path, testInfo.project.name);
    if (skip.length) builder.disableRules(skip);
    const { violations } = await builder.analyze();
    expect(summary(violations)).toEqual([]);
  });
}

for (const k of KNOWN) {
  // On the other project the same rule must pass
  test(`axe, known ${k.project} problem: ${k.page} ${k.rule}`, async ({ page }, testInfo) => {
    // Known failure from the 2026-12-03 audit, see KNOWN; fixed on branch fix/web-a11y-mobile
    test.fail(testInfo.project.name === k.project, k.why);
    test.setTimeout(120_000);
    await open(page, k.page);
    const { violations } = await new AxeBuilder({ page }).withRules([k.rule]).analyze();
    expect(summary(violations)).toEqual([]);
  });
}

// Headings that skip a level (h2 then h4): axe only has this as a best practice, not a WCAG rule, so it's checked here
for (const path of PAGES) {
  test(`headings don't skip a level: ${path}`, async ({ page }) => {
    // Known failure from the 2026-12-03 audit: the Studio's Tier Preview heading is an h4 right under an h2. Branch
    // fix/web-a11y-mobile makes it an h3: remove this line when it is merged.
    test.fail(path === "studio.html", "studio.html: h4 Tier Preview heading under an h2");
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
