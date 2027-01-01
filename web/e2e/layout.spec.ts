import { bossModsFromGitHub, EXAMPLE_CODES, expect, open, PAGES, test } from "./fixtures";

// Layout on small screens, which only a real browser can measure

test.describe("320 px wide (WCAG 1.4.10 reflow)", () => {
  test.use({ viewport: { width: 320, height: 640 }, isMobile: true, hasTouch: true });

  const paths = [...PAGES, `index.html#code=${EXAMPLE_CODES[0]}`, `compare.html#a=${EXAMPLE_CODES[0]}&b=${EXAMPLE_CODES[1]}`];
  const states = [
    ...paths.map((path) => ({ path, name: `${path.split("#")[0]}${path.includes("#") ? " with codes" : ""}`, mods: false })),
    // Names and descriptions as long as they get, without a space to break at
    { path: "boss-mods.html", name: "boss-mods.html with mods", mods: true },
  ];
  for (const { path, name, mods } of states) {
    test(`no sideways page scroll: ${name}`, async ({ page }) => {
      if (mods) await bossModsFromGitHub(page, "list");
      await open(page, path);
      if (mods) await expect(page.locator(".boss-mod")).toHaveCount(3);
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

test.describe("320 px wide with the visitor's own text spacing (WCAG 1.4.12)", () => {
  test.use({ viewport: { width: 320, height: 640 }, isMobile: true, hasTouch: true });

  const SPACING =
    "* { line-height: 1.5 !important; letter-spacing: 0.12em !important; word-spacing: 0.16em !important }" +
    // Every event is drawn, so all of them are measured
    " .past-event { content-visibility: visible !important }";
  for (const path of PAGES) {
    test(`no sideways page scroll: ${path}`, async ({ page }) => {
      await open(page, path);
      await page.addStyleTag({ content: SPACING });
      const { scrollWidth, width } = await page.evaluate(() => ({ scrollWidth: document.documentElement.scrollWidth, width: document.documentElement.clientWidth }));
      expect(scrollWidth).toBeLessThanOrEqual(width);
    });
  }
});

test.describe("the ten difficulty stars stay on one line", () => {
  // How wide the sign ★ is depends on the system's font: a Mac's is wider than Windows'. The spacing stands in for it
  const WIDE_SIGN = ".difficulty-stars .star { letter-spacing: 0.3em }";

  for (const width of [320, 375, 768, 900, 1280]) {
    for (const path of ["index.html", "studio.html", "past-events.html"]) {
      test(`${path} at ${width} px`, async ({ page }) => {
        await page.setViewportSize({ width, height: 800 });
        await open(page, path);
        await page.addStyleTag({ content: WIDE_SIGN });
        const ratings = page.locator(".difficulty-stars");
        await expect(ratings.first()).toBeVisible();
        const wrong = await ratings.evaluateAll((all) =>
          all
            .map((stars) => {
              const box = stars.getBoundingClientRect();
              if (box.width === 0) return null;
              const lines = new Set([...stars.children].map((star) => Math.round(star.getBoundingClientRect().top))).size;
              const rating = stars.closest(".difficulty-rating");
              const info = rating?.querySelector("button")?.getBoundingClientRect();
              const room = (stars.closest(".difficulty") ?? stars.parentElement!).getBoundingClientRect();
              const below = info !== undefined && info.top >= box.bottom;
              const outside = Math.max(box.right, info?.right ?? 0) > room.right + 1;
              return lines === 1 && !below && !outside ? null : { lines, below, outside, room: Math.round(room.width) };
            })
            .filter((found) => found !== null),
        );
        expect(wrong).toEqual([]);
      });
    }
  }
});

test.describe("phone, in-page links", () => {
  test.use({ viewport: { width: 375, height: 812 }, isMobile: true, hasTouch: true });

  for (const target of ["codes", "examples", "features", "install"]) {
    test(`#${target} lands with its heading below the sticky header`, async ({ page }) => {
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
