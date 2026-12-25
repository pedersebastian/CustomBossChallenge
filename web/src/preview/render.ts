// Shows a decoded setup the way the Boss Creator would: the boss, the Tier Preview, the skulls and the rules

import { GAME, towerName } from "../data/types";
import { announce, h } from "../dom";
import { paragonsText } from "../math/paragons";
import { playProblem, type Challenge } from "@cbc/share-code";
import { SKULL_MODE_NAMES, bossOf, effectiveSpawnRounds, hideRandomPicks, isMixed, tierBossName, tierSkullMode, type BossOptions } from "@cbc/share-code";
import { formatDecimals } from "@cbc/share-code/dotnet";
import { formatPercent } from "@cbc/share-code/skulls";
import { clampTiers, endRound, maxModelHealth } from "@cbc/share-code/tiers";
import { normalGame, skulls, tierCards } from "./compute";
import { renderTimeline } from "./timeline";
import { eventRoundsText } from "./eventRounds";
import { type Note, warningText, warningTexts } from "./warnings";
import { renderDifficulty } from "./difficulty";
import { renderCurves } from "../compare/chart";
import { tierPairs } from "../compare/diff";
import { tierGlow, tierGlowStyle } from "./tierLook";
import { towerRuleText, towersWithRules } from "./towerRules";
import { dice, portrait } from "./portrait";

/** Orange where a tier is harder than the normal game, blue where it is easier, like the in-game preview */
const tone = (factor: number): string => (factor > 1.0001 ? "harder" : factor < 0.9999 ? "easier" : "same");

/** The same as tone without colour: an arrow on screen, and words for screen readers */
const ARROW: Record<string, string> = { harder: "▲", easier: "▼", same: "" };
const SPOKEN: Record<string, [string, string]> = {
  harder: ["faster than normal", "tougher than normal"],
  easier: ["slower than normal", "weaker than normal"],
  same: ["normal speed", "normal health"],
};

/** Text only screen readers get */
const spoken = (text: string): HTMLElement => h("span", { class: "sr-only" }, text);

const percent = (multiplier: number): string => `${formatDecimals(multiplier * 100, 0)} %`;

export const bossTitle = (options: BossOptions): string =>
  isMixed(options) ? "Advanced Mode" : `${options.Elite ? "Elite " : ""}${options.Boss}`;


export function renderSetup(options: BossOptions, challenge: Challenge, compact = false): HTMLElement {
  // Bosses a game picked at random stay a secret until they arrive (#270)
  options = hideRandomPicks(options);
  const rounds = effectiveSpawnRounds(options);
  const problem = playProblem(challenge, rounds);
  const root = h("div", { class: "setup" });

  root.append(
    h(
      "div",
      { class: "setup-head" },
      renderBadge(options),
      h(
        "div",
        {},
        h("h3", { class: "setup-name" }, challenge.name || bossTitle(options)),
        h(
          "p",
          { class: "setup-sub" },
          `${bossTitle(options)} · ${options.Tiers} ${options.Tiers === 1 ? "tier" : "tiers"} · ` +
            `${GAME.maps[challenge.map] ?? challenge.map} · ${GAME.difficulties[challenge.difficulty] ?? challenge.difficulty}` +
            (challenge.mode === "Standard" ? "" : ` · ${GAME.modes[challenge.mode] ?? challenge.mode}`),
        ),
      ),
    ),
  );

  if (problem) root.append(h("p", { class: "warning" }, `In the game, Play refuses this setup: ${problem}`));

  // Under the Tier Preview, the warnings the Boss Creator shows there before Play (#186), and the difficulty rating
  // the Boss Creator shows under it (#263)
  root.append(renderTiers(options, challenge, warningTexts(options, challenge)), renderDifficulty(options, challenge));
  if (compact) return root;

  // With a boss per tier the bosses' own skulls differ between tiers, so the skulls follow the card pointed at or
  // focused, like the Boss Creator's Skull Preview
  let skullBlock = renderSkulls(options);
  let shownTier = 1;
  root.append(renderTimeline(options, challenge), skullBlock, renderStrength(options, challenge), renderRules(options, challenge, rounds));
  if (isMixed(options)) {
    root.querySelectorAll<HTMLElement>(".tier").forEach((card, i) => {
      const show = (event: Event): void => {
        if (i + 1 === shownTier) return;
        shownTier = i + 1;
        const next = renderSkulls(options, shownTier);
        skullBlock.querySelectorAll(".skull-bar").forEach((bar) => skullBars.unobserve(bar));
        skullBlock.replaceWith(next);
        skullBlock = next;
        // The block changes away from the focus, so a keyboard user is told what it shows now (#113)
        if (event.type === "focus") announce(skullSummary(next));
      };
      card.addEventListener("mouseenter", show);
      card.addEventListener("focus", show);
    });
  }
  return root;
}

/** How the boss gets stronger tier by tier, next to the normal game (#96); in Advanced Mode by the tier's boss */
function renderStrength(options: BossOptions, challenge: Challenge): HTMLElement {
  const pairs = tierPairs({ options, challenge }, normalGame(options, challenge));
  return renderCurves(pairs, { a: "This setup", b: "The normal game" }, {
    title: "Strength per tier",
    heading: "h4",
    letters: false,
    rowLabel: (tier) => (isMixed(options) ? `T${tier} · ${tierBossName(options, tier)}` : `T${tier}`),
  });
}

/** Long boss names may break where their parts meet on a narrow card, not anywhere: "Blasta-popoulos". Any "...bloon" may, a mod's boss too. */
export const breakable = (name: string): string =>
  name
    .replace("Blastapopoulos", "Blasta­popoulos")
    .replace("Diamondback", "Diamond­back")
    .replace(/([a-z])bloon\b/g, "$1­bloon")
    .replace("Bloonarius", "Bloon­arius");

/** The boss's portrait (Elite when Elite is on, #206), or ★ with a boss per tier; with more than 5 tiers it glows like the last tier */
function renderBadge(options: BossOptions): HTMLElement {
  const last = clampTiers(options.Tiers);
  const glow = tierGlow(bossOf(options, last).boss, last);
  return h(
    "div",
    {
      class: "boss-badge" + (options.Elite && !isMixed(options) ? " elite" : "") + (glow ? " tier-look" : ""),
      style: glow ? tierGlowStyle(glow) : undefined,
      "aria-hidden": "true",
    },
    isMixed(options) ? "★" : portrait(options.Boss, options.Elite, 46),
  );
}

/** A tier's own boss's portrait in Advanced Mode, Elite or not; a die for a Random tier, whose boss isn't known yet */
export function tierPortrait(options: BossOptions, tier: number, name: string): Element {
  // Bosses a game picked at random stay a secret until they arrive (#270)
  options = hideRandomPicks(options);
  if (name.startsWith("Random")) return dice(24);
  const { boss, elite } = bossOf(options, tier);
  return portrait(boss, elite, 24, null);
}

/** The Tier Preview: a card per tier with its round, speed and health, like Menus/TierStrip.cs (the Studio shows it too) */
/**
 * The Tier Preview, with the Boss Creator's warnings under it. Without `notes`, as for the Studio's own preview row,
 * which only knows Boss Speed and Boss Health, it says only when tiers are held to the game's health limit.
 */
export function renderTiers(options: BossOptions, challenge: Challenge, notes?: Note[], heading: Heading = "h4"): HTMLElement {
  // Bosses a game picked at random stay a secret until they arrive (#270)
  options = hideRandomPicks(options);
  const cards = tierCards(options, challenge);
  const strip = h("div", { class: "tiers", role: "list" });
  for (const card of cards) {
    const speed = `×${formatDecimals(card.speed, 2)}`;
    const speedTone = tone(card.speed);
    const healthTone = tone(card.healthFactor);
    const glow = tierGlow(bossOf(options, card.tier).boss, card.tier);
    const boss = isMixed(options) ? tierBossName(options, card.tier) : null;
    strip.append(
      h(
        "div",
        {
          class: glow ? "tier tier-look" : "tier",
          style: glow ? tierGlowStyle(glow) : undefined,
          role: "listitem",
          tabindex: boss ? "0" : undefined,
        },
        spoken(
          `Tier ${card.tier}${boss ? `, ${boss}` : ""}, round ${card.round}, speed ${speed}, ${SPOKEN[speedTone][0]}, ` +
            `health ${card.health}, ${SPOKEN[healthTone][1]}` +
            (boss ? `, ${card.skulls === null ? "skulls unknown" : `${card.skulls} skulls`}` : ""),
        ),
        h("span", { class: "tier-label", "aria-hidden": "true" }, `T${card.tier}`),
        h("span", { class: "tier-round", "aria-hidden": "true" }, `R${card.round}`),
        boss
          ? h("span", { class: "tier-boss", title: "This tier's boss", "aria-hidden": "true" }, tierPortrait(options, card.tier, boss), breakable(boss))
          : null,
        h("span", { class: `tier-speed ${speedTone}`, title: "Speed compared with the normal game", "aria-hidden": "true" }, speed + ARROW[speedTone]),
        h("span", { class: `tier-health ${healthTone}`, title: "Health", "aria-hidden": "true" }, card.health + ARROW[healthTone]),
        boss
          ? h("span", { class: "tier-skulls", title: "Skulls of this tier's boss", "aria-hidden": "true" }, `☠ ${card.skulls ?? "?"}`)
          : null,
      ),
    );
  }

  const wrapper = h("div", { class: "block" }, h(heading, {}, "Tier Preview"), strip);
  let shown: Note[] | undefined = notes;
  if (shown === undefined && cards.some((card) => card.capped)) {
    // The mod's own warning: Boss Health below 100 % doesn't lower the limit (SetupWarnings.Check)
    const bossHealth = Math.fround(challenge.bossHealth);
    shown = [warningText({ kind: "HealthCapped", args: [maxModelHealth(bossHealth) * Math.max(bossHealth, 1)] })];
  }
  for (const note of shown ?? []) wrapper.append(h("p", { class: "note harder" }, ...noteParts(note)));
  return wrapper;
}

/** A note's text, with its links; they open next to the setup, which isn't lost */
const noteParts = (note: Note): (string | HTMLElement)[] =>
  (typeof note === "string" ? [note] : note).map((part) =>
    typeof part === "string" ? part : h("a", { href: part.href, target: "_blank", rel: "noopener" }, part.text),
  );

/**
 * A preview's heading: h4 under a setup's name (h3), h3 among the Studio's controls, which are under their own h2, so
 * the headings never skip a level
 */
export type Heading = "h3" | "h4";

/** The Skull Preview: the health bar with the skulls on it, like Menus/SkullStrip.cs (the Studio shows it too) */
export function renderSkulls(options: BossOptions, shownTier = 1, heading: Heading = "h4"): HTMLElement {
  // Bosses a game picked at random stay a secret until they arrive (#270)
  options = hideRandomPicks(options);
  const { percents: shown, tier } = skulls(options, shownTier);
  const percents = shown ?? [];
  const bar = h(
    "div",
    { class: "skull-bar", role: "img", "aria-label": `Health bar with skulls at ${percents.map(formatPercent).join(", ")} of the boss's health` },
    h("div", { class: "skull-fill" }),
  );
  for (const value of percents) {
    const marker = h("div", { class: "skull" }, h("span", {}, formatPercent(value)));
    marker.style.left = `${(1 - value) * 100}%`;
    bar.append(marker);
  }
  // Whether labels fit side by side depends on the bar's width, so they are laid out again when it changes
  skullBars.observe(bar);

  // In Advanced Mode each tier has its own skulls
  const own = isMixed(options) ? tierSkullMode(options, tier ?? 1) : options.SkullMode;
  const mode = SKULL_MODE_NAMES[own];
  return h(
    "div",
    { class: "block" },
    h(heading, {}, `Skulls (${mode}${tier ? `, tier ${tier}` : ""})`),
    shown === null
      ? h("p", { class: "muted" }, "A Random tier gets the skulls of the boss it gets when the game starts.")
      : percents.length === 0
        ? h("p", { class: "muted" }, "No skulls: the boss never triggers its skull effect.")
        : bar,
  );
}

/** What a skull block shows, in one line: its heading and the skulls, e.g. "Skulls (custom, tier 3). Health bar …" */
export function skullSummary(block: HTMLElement): string {
  const title = block.querySelector("h4")?.textContent ?? "";
  const detail = block.querySelector(".skull-bar")?.getAttribute("aria-label") ?? block.querySelector("p")?.textContent ?? "";
  return `${title}. ${detail}`;
}

/** One observer for every skull bar; releaseSetup stops watching the bars of a setup that is taken away */
const skullBars = new ResizeObserver((entries) => {
  for (const entry of entries) layOutSkullLabels(entry.target as HTMLElement);
});

/** Call before a rendered setup is removed, so its skull bar can be freed */
export function releaseSetup(root: Element): void {
  for (const bar of root.querySelectorAll(".skull-bar")) skullBars.unobserve(bar);
}

const LABEL_TOP = 48;
const LABEL_LINE = 24;
const LABEL_GAP = 6;
const BAR_MARGIN_BOTTOM = 52;

/**
 * Like the game's Skull Preview: a percentage too close to the one before it on a line goes on the next line down, so
 * no two labels overlap however narrow the bar is
 */
function layOutSkullLabels(bar: HTMLElement): void {
  const labels = [...bar.querySelectorAll<HTMLElement>(".skull span")];
  const lineEnds: number[] = [];
  for (const label of labels) {
    label.style.top = `${LABEL_TOP}px`;
    const { left, right } = label.getBoundingClientRect();
    let line = lineEnds.findIndex((end) => left >= end + LABEL_GAP);
    if (line < 0) line = lineEnds.length;
    lineEnds[line] = right;
    label.style.top = `${LABEL_TOP + line * LABEL_LINE}px`;
  }
  bar.style.marginBottom = `${BAR_MARGIN_BOTTOM + Math.max(lineEnds.length - 1, 0) * LABEL_LINE}px`;
}

function renderRules(options: BossOptions, challenge: Challenge, rounds: number[]): HTMLElement {
  const rows: [string, string][] = [];
  const startValue = (value: number, unit = ""): string => (value < 0 ? "Default" : `${value.toLocaleString("en")}${unit}`);

  rows.push(["Spawn rounds", rounds.join(", ")]);
  rows.push(["Game ends", `Round ${endRound(rounds)}`]);
  if (options.BossEventRounds) rows.push(["Boss Event Rounds", eventRoundsText(options, challenge.mode)]);
  rows.push(["Boss Speed", percent(challenge.bossSpeed)]);
  rows.push(["Boss Health", percent(challenge.bossHealth)]);
  if (options.SpeedPerTier !== 0) rows.push(["Speed per Tier", `${options.SpeedPerTier > 0 ? "+" : ""}${options.SpeedPerTier} %`]);
  if (options.HealthPerTier !== 0) rows.push(["Health per Tier", `${options.HealthPerTier > 0 ? "+" : ""}${options.HealthPerTier} %`]);
  rows.push(["Max Paragons", paragonsText(challenge.maxParagons)]);
  rows.push(["Starting cash", startValue(challenge.cash)]);
  rows.push(["Lives", startValue(challenge.lives)]);
  if (challenge.maxLives >= 0) rows.push(["Max lives", startValue(challenge.maxLives)]);
  if (challenge.round >= 0) rows.push(["Start round", String(challenge.round)]);
  if (challenge.maxTowers >= 0) rows.push(["Max towers", String(challenge.maxTowers)]);
  if (challenge.leastCash >= 0) rows.push(["Least cash", startValue(challenge.leastCash)]);
  if (challenge.leastTiers >= 0) rows.push(["Least tiers", startValue(challenge.leastTiers)]);
  for (const [label, value] of [
    ["Bloon speed", challenge.bloonSpeed],
    ["MOAB speed", challenge.moabSpeed],
    ["Regrow rate", challenge.regrowRate],
    ["Bloon health", challenge.bloonHealth],
    ["MOAB health", challenge.moabHealth],
    ["Ability cooldown", challenge.abilityCooldown],
    ["Removable cost", challenge.removableCost],
  ] as const) {
    if (Math.abs(value - 1) > 0.0001) rows.push([label, percent(value)]);
  }

  const modifiers = [
    challenge.allCamo && "All Camo",
    challenge.allRegen && "All Regrow",
    challenge.allFortified && "All Fortified",
    challenge.disableMK && "No Monkey Knowledge",
    challenge.disableSelling && "No Selling",
    challenge.disablePowers && "No Powers",
    challenge.noContinues && "No Continues",
    challenge.disableDoubleCash && "No Double Cash",
    challenge.disableFastTrack && "No Fast Track",
    // A new challenge gives no Insta Monkey for winning, so only the other way round is worth a chip
    challenge.noInstaReward !== GAME.defaultChallenge.noInstaReward && (challenge.noInstaReward ? "No Insta Monkey reward" : "Insta Monkey reward"),
  ].filter((x): x is string => Boolean(x));

  // Each tower's limit, blocked upgrades and Paragon lock (#167)
  const towers = towersWithRules(challenge).map((id) => `${towerName(id)}: ${towerRuleText(challenge, id)}`);

  const list = h("dl", { class: "rules" });
  for (const [label, value] of rows) list.append(h("div", { class: "rule" }, h("dt", {}, label), h("dd", {}, value)));

  return h(
    "div",
    { class: "block" },
    h("h4", {}, "Rules"),
    list,
    modifiers.length ? h("div", { class: "chips" }, ...modifiers.map((m) => h("span", { class: "chip" }, m))) : null,
    towers.length ? h("details", { class: "towers" }, h("summary", {}, `Tower rules (${towers.length})`), h("ul", {}, ...towers.map((t) => h("li", {}, t)))) : null,
  );
}
