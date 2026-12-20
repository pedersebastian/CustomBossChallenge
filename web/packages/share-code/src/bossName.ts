// Port of BossRegistry.NameProblem: what a boss's name can be. A boss a mod adds (#363) has a name nobody here has a list
// of, so a code, a file or a tier token keeps any name that could be one, and the site shows it as a boss it has no mod for.

import { netTrim, toLowerAscii } from "./math/dotnet";

/**
 * The value a table has for a boss, or undefined: only the table's own entries count, as a boss a mod adds can have a
 * name like "constructor" or "toString", which a plain lookup finds on every object (#424)
 */
export const byBossName = <T>(table: Readonly<Record<string, T>>, name: string): T | undefined =>
  Object.hasOwn(table, name) ? table[name] : undefined;

/** The longest name a boss can have (BossRegistry.MaxNameLength) */
export const MAX_NAME_LENGTH = 32;

/** The names of CBC's own CHIMPS round sets, which a boss's round set (its name in lower case) must not take */
const CHIMPS_EVENT_ROUND_SETS = ["chimpsboss", "chimpsbloonarius"];

/** The bloons the game's own bosses bring, without the tier, in lower case (BossRegistry.GameBloonNames) */
const GAME_BLOON_NAMES = [
  "diamondbackdiamondbloon", "diamondbackhead", "diamondbackmiddle", "diamondbacktail", "dreadrockbloon",
  "dreadrockbloonstandard", "minilych", "tombstone",
];

const isLetter = (c: string): boolean => (c >= "a" && c <= "z") || (c >= "A" && c <= "Z");
const isDigit = (c: string): boolean => c >= "0" && c <= "9";

/**
 * Whether the text, trimmed, can be a boss's name: letters and digits, starting with a letter, not ending with a digit (the
 * tier follows the name in model ids) or with "Elite" (a tier token's Elite), at most 32 long, and not "Random", "Default"
 * (the game's own round set, #420), the name of a CHIMPS event's round set or of one of the game's own bloons.
 */
export function isBossName(text: string | null | undefined): boolean {
  if (text == null) return false;
  const name = netTrim(text);
  if (name === "" || name.length > MAX_NAME_LENGTH) return false;
  if (!isLetter(name[0]) || ![...name].every((c) => isLetter(c) || isDigit(c))) return false;
  if (isDigit(name[name.length - 1])) return false;
  const lower = toLowerAscii(name);
  return (
    !lower.endsWith("elite") && lower !== "random" && lower !== "default" &&
    !CHIMPS_EVENT_ROUND_SETS.includes(lower) && !GAME_BLOON_NAMES.includes(lower)
  );
}
