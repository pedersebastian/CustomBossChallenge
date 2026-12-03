import { EXAMPLE_CODES, expect, open, PAGES, test } from "./fixtures";

// Keyboard use on desktop: every tab stop shows where focus is, and the What's new dialog behaves like a dialog

const paths = [...PAGES, `index.html#code=${EXAMPLE_CODES[0]}`];

for (const path of paths) {
  test(`every tab stop has a visible focus style: ${path.split("#")[0]}${path.includes("#") ? " with a code" : ""}`, async ({ page, browserName }) => {
    // Past events' stops are the same few buttons and links over and over, with the focus styles the other pages
    // already show in WebKit; walking 200 of them takes over a minute, so in Chromium only
    test.skip(browserName === "webkit" && path === "past-events.html", "the same styles as the other pages; Chromium covers it");
    // past-events.html has hundreds of tab stops, all made the same way: the first 200 are enough there
    test.setTimeout(120_000);
    await open(page, path);
    const problems: string[] = [];
    let first: string | null = null;
    for (let i = 0; i < 200; i++) {
      await page.keyboard.press("Tab");
      const info = await page.evaluate(() => {
        const el = document.activeElement as HTMLElement | null;
        if (!el || el === document.body) return null;
        const cs = getComputedStyle(el);
        const r = el.getBoundingClientRect();
        const label = (el.getAttribute("aria-label") || el.textContent || (el as HTMLInputElement).value || "").trim().replace(/\s+/g, " ").slice(0, 40);
        const desc = `${el.tagName.toLowerCase()}${el.id ? "#" + el.id : ""} "${label}"`;
        // A path in the document, so the walk knows when it is back at the start
        const path: number[] = [];
        for (let n: Element | null = el; n && n.parentElement; n = n.parentElement) path.unshift([...n.parentElement.children].indexOf(n));
        return {
          key: path.join("."),
          desc,
          styled: (cs.outlineStyle !== "none" && parseFloat(cs.outlineWidth) > 0) || cs.boxShadow !== "none",
          shown: r.width > 0 && r.height > 0 && cs.visibility !== "hidden",
        };
      });
      if (!info) {
        if (i > 0) break;
        continue;
      }
      if (info.key === first) break;
      first ??= info.key;
      if (!info.styled) problems.push(`no focus style: ${info.desc}`);
      if (!info.shown) problems.push(`focus on something not shown: ${info.desc}`);
    }
    expect([...new Set(problems)]).toEqual([]);
  });
}

test("What's new opens on Close, and Esc closes it and gives focus back", async ({ page }) => {
  await open(page, "index.html");
  const button = page.locator("#whats-new");
  const dialog = page.locator("dialog#whats-new-dialog");
  await button.focus();
  await page.keyboard.press("Enter");
  await expect(dialog).toBeVisible();
  await expect(dialog.locator("button.news-close")).toBeFocused();

  // Modal: Tab never leaves the dialog
  for (let i = 0; i < 10; i++) {
    await page.keyboard.press("Tab");
    expect(await page.evaluate(() => !!document.activeElement?.closest("dialog") || document.activeElement === document.body)).toBe(true);
  }

  await page.keyboard.press("Escape");
  await expect(dialog).toBeHidden();
  await expect(button).toBeFocused();
});
