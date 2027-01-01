// Text colours against the backgrounds they are shown on: at least 4.5:1, WCAG AA (#113)

import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";
import css from "../src/style.css?raw";
import { TIER_LOOK } from "../src/data/types";

/** A colour token from :root, e.g. --panel-inner */
function token(name: string): string {
  const match = new RegExp(`${name}:\\s*(#[0-9a-fA-F]{6})`).exec(css);
  if (!match) throw new Error(`${name} not found in style.css`);
  return match[1];
}

function luminance(hex: string): number {
  const [r, g, b] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255).map((c) => (c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

export function contrast(a: string, b: string): number {
  const [light, dark] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (light + 0.05) / (dark + 0.05);
}

describe("contrast", () => {
  it.each([
    // Text on the panels and on a setup
    ["--text", "--panel"],
    ["--text", "--panel-inner"],
    ["--muted", "--panel-inner"],
    // The health limit note on a setup
    ["--harder-text", "--panel-inner"],
    // The tier cards' arrows
    ["--harder", "--card"],
    ["--easier", "--card"],
    // The Studio's lists, open (#97): the choices, the picked one and the group names
    ["--text", "--card"],
    ["--outline", "--gold"],
    ["--gold", "--card"],
    ["--muted", "--card"],
    // The Past Events rows (#213): their Source links and the search and filters
    ["--gold", "--panel-inner"],
    // The Studio's i buttons: dark on blue, white on the darker blue under the mouse
    ["--outline", "--blue"],
    ["--text", "--sea-end"],
    // What's new (#264): the versions' dates and the note under "Coming in the next version"
    ["--muted", "--panel"],
  ])("%s on %s is at least 4.5:1", (text, background) => {
    expect(contrast(token(text), token(background))).toBeGreaterThanOrEqual(4.5);
  });

  // The Studio like the Boss Creator (#133): the group headers' text, the tick and the slider knob
  it.each([
    ["--text", "--sea"],
    ["--outline", "--green"],
  ])("%s on %s is at least 4.5:1", (text, background) => {
    expect(contrast(token(text), token(background))).toBeGreaterThanOrEqual(4.5);
  });

  // Parts of controls need 3:1 (WCAG 1.4.11): the slider knob against its track, and the checked box against the card
  it.each([
    ["--gold", "--sea"],
    ["--green", "--card"],
    // The dot on What's new (#264) in its dark ring
    ["--orange", "--outline"],
    // The edges of the Studio's fields and boxes, on a row, in a tower and in a tier's panel, and against their own fill
    ["--field-edge", "--panel-inner"],
    ["--field-edge", "--card"],
    ["--field-edge", "--sea-end"],
  ])("%s against %s is at least 3:1", (part, background) => {
    expect(contrast(token(part), token(background))).toBeGreaterThanOrEqual(3);
  });

  // Each boss button's letter is dark on the boss's own colour
  it.each(Object.entries(TIER_LOOK.themes).map(([boss, colours]) => [boss, colours[0]]))("%s's badge letter is readable", (_, colour) => {
    expect(contrast(token("--outline"), colour)).toBeGreaterThanOrEqual(4.5);
  });

  it("the Past Events search's placeholder is readable on the card", () => {
    const match = /\.past-events-search::placeholder\s*\{\s*color:\s*(#[0-9a-fA-F]{6})/.exec(css);
    expect(match).not.toBeNull();
    expect(contrast(match![1], token("--card"))).toBeGreaterThanOrEqual(4.5);
  });

  it("the hints in the code boxes and the Studio's fields are readable on the card", () => {
    expect(css).toMatch(/\.code-input::placeholder,\s*\.studio-text::placeholder \{\s*color:\s*var\(--field-edge\);[^}]*opacity:\s*1/);
    expect(contrast(token("--field-edge"), token("--card"))).toBeGreaterThanOrEqual(4.5);
  });

  it("the Studio's fields and boxes have the lighter edge", () => {
    expect(css).toMatch(/\.studio-control select,\s*\.studio-text \{[^}]*border:\s*3px solid var\(--field-edge\)/);
    expect(css).toMatch(/\.studio-controls input\[type="checkbox"\] \{[^}]*border:\s*3px solid var\(--field-edge\)/);
  });

  it("404.html's button has the dark outline around its white text", () => {
    const page = readFileSync(join(__dirname, "..", "public", "404.html"), "utf8");
    const shadow = /\n {6}a \{[^}]*text-shadow:([^;]*);/.exec(page)?.[1] ?? "";
    expect(shadow.match(/#0b1d38/g)?.length).toBeGreaterThanOrEqual(8);
  });

  it("the Past Events filters' lists use the Studio's colours (#97)", () => {
    expect(css).toMatch(/\.past-events-filter option \{/);
    expect(css).toMatch(/\.past-events-filter option:checked \{/);
  });

  it("the Studio's i button is dark text on blue", () => expect(css).toMatch(/\.studio-info \{[^}]*color:\s*var\(--outline\)/));

  it("the health note uses the lighter colour", () => expect(css).toMatch(/\.note\.harder\s*\{\s*color:\s*var\(--harder-text\)/));
});
