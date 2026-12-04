import { EXAMPLE_CODES, expect, open, readCode, seeded, test } from "./fixtures";

// The main page's code reader with input nobody should type: broken example codes, huge text and HTML. Whatever it
// is, the page shows a setup, an error or nothing, and never throws or puts the input into the page as HTML.
// (The fixture fails the test on any uncaught error.)

const random = seeded(20261203);
const pick = <T>(list: readonly T[]): T => list[Math.floor(random() * list.length)];

function mutate(code: string): string {
  let s = [...code];
  const edits = 1 + Math.floor(random() * 4);
  for (let n = 0; n < edits; n++) {
    const i = Math.floor(random() * s.length);
    const op = random();
    if (op < 0.3) s[i] = pick([..."ABCxyz019_-+/=!%#&?é😀‮\u0000 "]);
    else if (op < 0.55) s.splice(i, 1);
    else if (op < 0.75) s.splice(i, 0, pick([..."AZaz09_-#&=%"]));
    else if (op < 0.9) s = s.slice(0, 1 + i);
    else s = [...s, ...s.slice(5)];
  }
  return s.join("");
}

const INJECTIONS = [
  "<img src=x onerror=\"window.__injected=1\">",
  "CBC2:<script>window.__injected=1</script>",
  "\"><svg onload=\"window.__injected=1\">",
  "CBC2:</textarea><img src=x onerror=window.__injected=1>",
  "javascript:window.__injected=1",
  `${EXAMPLE_CODES[0]}<img src=x onerror=window.__injected=1>`,
];

const ODD = [
  "", " ", "\n\n\n", "CBC", "CBC:", "CBC2:", "CBC99:AAAA", "CBC0:", "cbc2:abc", "CBC-1:AAA", "CBC1e9:AA",
  "‮CBC2:abc", "\u0000".repeat(100), "😀".repeat(10_000),
  `Check this: ${EXAMPLE_CODES[1]} good luck!`, EXAMPLE_CODES[0] + EXAMPLE_CODES[1], `${EXAMPLE_CODES[0]}\n${EXAMPLE_CODES[1]}`,
  EXAMPLE_CODES[0].toLowerCase(), EXAMPLE_CODES[0].slice(0, 20), `${EXAMPLE_CODES[0]}AAAA`,
];

const HUGE = ["CBC2:" + "A".repeat(100_000), "CBC4:" + "_-".repeat(50_000), "x".repeat(1_000_000)];

async function expectNothingInjected(page: import("@playwright/test").Page) {
  const found = await page.evaluate(() => ({
    nodes: document.querySelectorAll("#code-result img[src='x'], #code-result script, #code-result svg[onload], #code-result [onerror]").length,
    ran: (window as unknown as { __injected?: number }).__injected ?? 0,
  }));
  expect(found).toEqual({ nodes: 0, ran: 0 });
}

test("every example code reads as a setup", async ({ page }) => {
  await open(page, "index.html");
  for (const code of EXAMPLE_CODES) {
    await readCode(page, code);
    await expect(page.locator("#code-result .setup"), code).toHaveCount(1);
  }
});

test("200 broken example codes and odd text", async ({ page, browserName }) => {
  // What it tests is the site's own JavaScript, the same in every engine; in Chromium only, as it takes over a minute
  test.skip(browserName === "webkit", "the same code in every engine; Chromium covers it");
  // About 0.2 s a code: the page waits 150 ms after the last key press
  test.setTimeout(120_000);
  await open(page, "index.html");
  const inputs = [...ODD, ...Array.from({ length: 200 }, () => mutate(pick(EXAMPLE_CODES)))];
  for (const text of inputs) {
    await readCode(page, text);
    // One outcome, never a half-drawn one: a setup, an error or warning, a joke, or nothing
    const shown = await page.locator("#code-result > *").count();
    const known = await page.locator("#code-result > .setup, #code-result > .error, #code-result > .warning, #code-result > .actions, #code-result > .joke").count();
    expect(known, `what ${JSON.stringify(text.slice(0, 80))} showed`).toBe(shown);
  }
  await expectNothingInjected(page);
});

test("huge input", async ({ page }) => {
  test.setTimeout(60_000);
  await open(page, "index.html");
  for (const text of HUGE) {
    await readCode(page, text);
    await expect(page.locator("#code-result .setup")).toHaveCount(0);
  }
});

test("HTML in the code box stays text", async ({ page }) => {
  await open(page, "index.html");
  for (const text of INJECTIONS) {
    await readCode(page, text);
    await expectNothingInjected(page);
  }
});

test("HTML in the address stays text", async ({ page }) => {
  for (const text of INJECTIONS) {
    await open(page, `index.html#code=${encodeURIComponent(text)}`);
    await expectNothingInjected(page);
    await open(page, `compare.html#a=${encodeURIComponent(text)}&b=${EXAMPLE_CODES[0]}`);
    expect(await page.evaluate(() => (window as unknown as { __injected?: number }).__injected ?? 0)).toBe(0);
  }
});
