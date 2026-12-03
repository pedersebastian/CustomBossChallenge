import { EXAMPLE_CODES, expect, open, PAGES, test } from "./fixtures";

// Layout on small screens, which only a real browser can measure

test.describe("320 px wide (WCAG 1.4.10 reflow)", () => {
  test.use({ viewport: { width: 320, height: 640 }, isMobile: true, hasTouch: true });

  const paths = [...PAGES, `index.html#code=${EXAMPLE_CODES[0]}`, `compare.html#a=${EXAMPLE_CODES[0]}&b=${EXAMPLE_CODES[1]}`];
  for (const path of paths) {
    test(`no sideways page scroll: ${path.split("#")[0]}${path.includes("#") ? " with codes" : ""}`, async ({ page }) => {
      await open(page, path);
      const { scrollWidth, width, wide } = await page.evaluate(() => {
        const vw = document.documentElement.clientWidth;
        // What sticks out, to say what to fix: visible elements past the right edge that no scroll box clips
        const wide: string[] = [];
        for (const el of document.querySelectorAll<HTMLElement>("body *")) {
          const r = el.getBoundingClientRect();
          if (r.width === 0 || r.right <= vw + 1 || el.classList.contains("skip-link")) continue;
          let clipped = false;
          for (let p = el.parentElement; p && p !== document.body; p = p.parentElement) {
            if (/(auto|scroll|hidden|clip)/.test(getComputedStyle(p).overflowX)) clipped = true;
          }
          if (!clipped) wide.push(`${el.tagName.toLowerCase()}${el.id ? "#" + el.id : ""}.${[...el.classList].join(".")} right=${Math.round(r.right)}`);
        }
        return { scrollWidth: document.documentElement.scrollWidth, width: vw, wide: wide.slice(0, 10) };
      });
      expect(scrollWidth, `wider than ${width} px: ${wide.join(", ")}`).toBeLessThanOrEqual(width);
    });
  }
});

test.describe("phone, in-page links", () => {
  test.use({ viewport: { width: 375, height: 812 }, isMobile: true, hasTouch: true });

  for (const target of ["codes", "examples", "features", "install"]) {
    test(`#${target} lands with its heading below the sticky header`, async ({ page }) => {
      // Known failure from the 2026-12-03 audit: on a phone the header is taller than scroll-padding-top, so the jump
      // puts the section heading under it. Branch fix/web-a11y-mobile fixes it: remove this line when it is merged.
      test.fail(true, "mobile anchor jumps land under header.top");
      await open(page, "index.html");
      await page.locator(`header.top a[href="#${target}"]`).click();
      const heading = page.locator(`#${target} h2`).first();
      // The jump may scroll smoothly: wait until the page has stopped moving
      await expect
        .poll(async () => {
          const before = await page.evaluate(() => scrollY);
          await page.waitForTimeout(100);
          return before === (await page.evaluate(() => scrollY));
        })
        .toBe(true);
      const headerBottom = await page.locator("header.top").evaluate((h) => h.getBoundingClientRect().bottom);
      const headingTop = await heading.evaluate((h) => h.getBoundingClientRect().top);
      expect(headingTop).toBeGreaterThanOrEqual(headerBottom);
    });
  }
});
