// The bosses other mods add (#363) and what the difficulty rating knows about them. The package knows no boss by name
// but the game's: a site that has data for a mod's boss (web/src/data/modbosses/<name>.json, written by the boss mod's tests
// with the mod's BossWebData) registers it here. A name nobody registered is still read, kept and written back, and rates as
// an average boss (#374).

import { isBossName } from "./bossName";
import { toLowerAscii } from "./math/dotnet";

/** What the difficulty rating needs: how much harder the boss is than Bloonarius, and its skulls (DifficultyRating) */
export interface ModBossRating {
  weight: number;
  skullWeight: number;
  /** How many skulls the boss has, and its Elite */
  skulls: number;
  eliteSkulls: number;
}

const registered = new Map<string, { name: string; rating: ModBossRating }>();

/** Tells the package a boss a mod adds, so it is written the way its mod writes it and rated by its own numbers */
export function registerModBoss(name: string, rating: ModBossRating): void {
  if (!isBossName(name)) throw new Error(`${name} can't be the name of a boss`);
  registered.set(toLowerAscii(name), { name, rating });
}

/** The names registered, in the order they were */
export const registeredModBosses = (): string[] => [...registered.values()].map((boss) => boss.name);

/** The name as its mod writes it when the boss is registered, whatever case it was read in; else the name as it is */
export const canonicalBossName = (name: string): string => registered.get(toLowerAscii(name))?.name ?? name;

/** The rating of a registered boss, or undefined for a boss nobody has told the package of */
export const modBossRating = (name: string): ModBossRating | undefined => registered.get(toLowerAscii(name))?.rating;
