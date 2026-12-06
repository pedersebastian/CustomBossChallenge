// A boss a mod adds (#363) can be marked hidden in its data file (src/data/modbosses/<name>.json) while it isn't finished,
// and then the Studio's boss row and tier bosses offer it only on the dev server (npm run dev) or with
// ?experimental=<its name> in the address (several, separated by commas). Codes with it open and preview everywhere;
// Random never picks it. A boss that isn't hidden is always offered.

import { BOSSES } from "@cbc/share-code";
import { CHOICES, RANDOM } from "@cbc/share-code/tier-bosses";
import { MOD_BOSSES } from "../data/modBosses";

/** The address switch that shows the hidden bosses it names */
export const EXPERIMENTAL_PARAM = "experimental";

/** The mod bosses the Studio offers: the ones that aren't hidden, and the hidden ones `shown` names */
export const offeredModBosses = (shown: readonly string[] = experimentalBosses()): string[] =>
  MOD_BOSSES.filter((boss) => !boss.hidden || shown.some((name) => name.toLowerCase() === boss.name.toLowerCase())).map((boss) => boss.name);

/** The hidden bosses the Studio shows: all of them on the dev server (not in the tests), else the ones the address names */
export function experimentalBosses(
  search: string = typeof location === "undefined" ? "" : location.search,
  dev: boolean = import.meta.env.DEV && import.meta.env.MODE !== "test",
): string[] {
  const hidden = MOD_BOSSES.filter((boss) => boss.hidden).map((boss) => boss.name);
  if (dev) return hidden;
  const named = new URLSearchParams(search).getAll(EXPERIMENTAL_PARAM).flatMap((value) => value.split(",")).map((value) => value.trim().toLowerCase());
  return hidden.filter((name) => named.includes(name.toLowerCase()));
}

/** The bosses of the Studio's boss row */
export const studioBosses = (shown: readonly string[] = experimentalBosses()): readonly string[] => {
  const offered = offeredModBosses(shown);
  return offered.length > 0 ? [...BOSSES, ...offered] : BOSSES;
};

/** The bosses to put on a tier, Random last */
export const studioChoices = (shown: readonly string[] = experimentalBosses()): readonly string[] => {
  const offered = offeredModBosses(shown);
  return offered.length > 0 ? [...CHOICES.filter((choice) => choice !== RANDOM), ...offered, RANDOM] : CHOICES;
};
