import { expect, open, readCode, seeded, test } from "./fixtures";

// The Studio makes share codes from its controls: whatever they are set to, the code it shows must read back as a setup
// on the main page.

const SEEDS = [1, 2, 3];

for (const seed of SEEDS) {
  test(`random Studio changes give codes the main page reads (seed ${seed})`, async ({ page, context, browserName }) => {
    // The codes come from the site's own JavaScript, the same in every engine: WebKit runs one seed, for its clicks
    // and controls, and Chromium all three. A seed takes up to a minute in WebKit when other tests run beside it.
    test.skip(browserName === "webkit" && seed !== SEEDS[0], "one seed is enough in WebKit; Chromium runs them all");
    test.setTimeout(90_000);
    const random = seeded(seed);
    await open(page, "studio.html");
    const controls = page.locator("#studio-controls");
    const codes = new Set<string>();

    for (let step = 0; step < 120; step++) {
      const roll = random();
      if (roll < 0.4) {
        const ranges = controls.locator("input[type=range]:visible");
        const n = await ranges.count();
        if (n) {
          await ranges.nth(Math.floor(random() * n)).evaluate((input: HTMLInputElement, f) => {
            const min = Number(input.min), max = Number(input.max), stepSize = Number(input.step) || 1;
            input.value = String(min + Math.round(((max - min) * f) / stepSize) * stepSize);
            input.dispatchEvent(new Event("input", { bubbles: true }));
            input.dispatchEvent(new Event("change", { bubbles: true }));
          }, random());
        }
      } else if (roll < 0.6) {
        const selects = controls.locator("select:visible");
        const n = await selects.count();
        if (n) {
          const select = selects.nth(Math.floor(random() * n));
          const values = await select.locator("option:not([disabled])").evaluateAll((options: HTMLOptionElement[]) => options.map((o) => o.value));
          if (values.length) await select.selectOption(values[Math.floor(random() * values.length)], { timeout: 5_000 });
        }
      } else {
        const clickable = controls.locator("input[type=checkbox]:visible:enabled, input[type=radio]:visible:enabled, button:visible:enabled, summary:visible");
        const n = await clickable.count();
        if (n) await clickable.nth(Math.floor(random() * n)).click({ timeout: 5_000 });
      }
      // A button may open a dialog: close it and go on
      if (await page.locator("dialog[open]").count()) await page.keyboard.press("Escape");
      if (step % 10 === 9) codes.add(await page.inputValue("#studio-code"));
    }
    codes.add(await page.inputValue("#studio-code"));

    const index = await context.newPage();
    await open(index, "index.html");
    for (const code of codes) {
      expect(code).toMatch(/^CBC\d+:/);
      await readCode(index, code);
      await expect(index.locator("#code-result .setup"), `the Studio's code ${code}`).toHaveCount(1);
    }
  });
}
