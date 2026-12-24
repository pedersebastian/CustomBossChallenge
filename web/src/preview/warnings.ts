// The Boss Creator's warnings under the Tier Preview (#186), with its own texts (Menus/Texts.cs, Texts.Warning)

import type { BossOptions, Challenge } from "@cbc/share-code";
import { bossOf, entryOf, isModBoss } from "@cbc/share-code";
import { formatHealth, VANILLA_TIERS, clampTiers } from "@cbc/share-code/tiers";
import { factsOf, setupWarnings, type TierBase, type Warning } from "@cbc/share-code/warnings";
import { modBossData } from "../data/modBosses";
import { MOD_TEXTS } from "../modTexts";
import { modelOf } from "./compute";

/**
 * The health and speed of the game's model each tier is made from, like TierStrip.Facts: tier 5's for the tiers above
 * it, and null for a Random tier or a boss the website doesn't know
 */
export function tierBases(options: BossOptions): (TierBase | null)[] {
  return Array.from({ length: clampTiers(options.Tiers) }, (_, i) => {
    const tier = i + 1;
    if (entryOf(options, tier).boss === "Random") return null;
    const model = modelOf(options, Math.min(tier, VANILLA_TIERS), tier);
    return model ? { health: model.health, speed: model.speed } : null;
  });
}

/** The warnings the Boss Creator shows for the setup, in its order */
export const warningsOf = (options: BossOptions, challenge: Challenge): Warning[] =>
  setupWarnings(factsOf(options, challenge, tierBases(options)));

/** A warning as the Boss Creator says it */
export function warningText(warning: Warning): string {
  const fill = (text: string, ...args: (number | string | boolean)[]): string =>
    text.replace(/\{(\d+)\}/g, (all, i: string) => (Number(i) < args.length ? String(args[Number(i)]) : all));
  switch (warning.kind) {
    case "StartRoundClose":
      return fill(MOD_TEXTS.StartRoundClose, ...warning.args);
    case "TiersClose":
      return warning.args[1] === true
        ? `${fill(MOD_TEXTS.TiersClose, warning.args[0])} ${MOD_TEXTS.TiersCloseApopalypse}`
        : fill(MOD_TEXTS.TiersClose, warning.args[0]);
    case "HealthCapped":
      return fill(MOD_TEXTS.HealthCap, formatHealth(warning.args[0] as number));
    case "SameTiers":
      return fill(MOD_TEXTS.SameTiers, warning.args[0]);
    case "ChimpsEventRounds":
      return warning.args[0] === "Earlier" ? MOD_TEXTS.ChimpsEventRoundsEarlier : MOD_TEXTS.ChimpsEventRoundsNewest;
    case "HardSetup":
      return MOD_TEXTS.HardSetup;
  }
}

/** A part of a note: text, or text that links to a page */
export type NotePart = string | { text: string; href: string };

/** A note under the Tier Preview, whole or in parts when some of it is a link */
export type Note = string | NotePart[];

/** The bosses a mod adds that the setup plays, in the order they come (#374) */
export function modBossesOf(options: BossOptions): string[] {
  const names = [options.Boss, ...Array.from({ length: clampTiers(options.Tiers) }, (_, i) => bossOf(options, i + 1).boss)];
  // The same boss written in two cases is one boss
  return names.filter(isModBoss).filter((name, i, all) => all.findIndex((other) => other.toLowerCase() === name.toLowerCase()) === i);
}

/**
 * The website's own warning for a boss a mod adds: the game plays the setup only with that mod, and the numbers of a boss
 * the site has no file for are not known. The mod's own warnings are the Boss Creator's.
 */
export const modBossWarning = (options: BossOptions): Note[] => {
  const names = modBossesOf(options);
  if (names.length === 0) return [];
  const bosses = names.flatMap((name, i): NotePart[] => {
    const href = safeLink(modBossData(name)?.link);
    return [...(i > 0 ? [", "] : []), href ? { text: name, href } : name];
  });
  const version = newestVersion(names.map((name) => modBossData(name)?.minCbcVersion ?? ""));
  return [
    [
      "Needs a boss mod: ",
      ...bosses,
      ` ${names.length === 1 ? "is" : "are"} added by a mod, and the game plays this setup only with it.`,
      ...(version ? [` It needs Custom Boss Challenge ${version} or newer.`] : []),
    ],
  ];
};

/** The address when it is one of a web page over https, which is all a boss's data file may link to (#517) */
export function safeLink(link: string | undefined): string | undefined {
  try {
    const url = new URL(link ?? "");
    return url.protocol === "https:" ? url.href : undefined;
  } catch {
    return undefined;
  }
}

/** The newest of the versions like "2.18.0"; anything else is left out, and "" is none */
export const newestVersion = (versions: string[]): string =>
  versions
    .filter((version) => /^\d+(\.\d+){1,3}$/.test(version))
    .sort((a, b) => a.localeCompare(b, "en", { numeric: true }))
    .at(-1) ?? "";

/** The texts of the warnings the Boss Creator shows for the setup, and the website's about boss mods */
export const warningTexts = (options: BossOptions, challenge: Challenge): Note[] => [
  ...modBossWarning(options),
  ...warningsOf(options, challenge).map(warningText),
];
