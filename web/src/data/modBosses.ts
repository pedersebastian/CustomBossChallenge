// The bosses other mods add (#363, #374), from src/data/modbosses/<name>.json: each boss mod writes its file with its tests
// (the mod's BossWebData) and the site lists the bosses it has a file for. A boss without a file is still read, shown
// by its name and written back, but it has no numbers here.

import { registerModBoss, type ModBossRating } from "@cbc/share-code";
import type { BossTier } from "./types";

export interface ModBossData {
  name: string;
  /** The game's boss it is made from */
  host: string;
  /** The name the site shows; the same as `name` unless the mod says otherwise */
  displayName: string;
  /** The mod it comes from, as the mod calls itself */
  mod: string;
  /** Where the mod can be found, or "" */
  link: string;
  /** The portrait files in public/bosses/ the mod gives the site */
  portraits: string[];
  /** The lowest version of Custom Boss Challenge that has it, or "" for any */
  minCbcVersion: string;
  /** Kept out of the Studio's boss row until the address asks for it (?experimental=<name>); a code with it opens anyway */
  hidden: boolean;
  /** The badge's colour, or "" for the site's default */
  colour: string;
  rating: ModBossRating;
  normal: BossTier[];
  elite: BossTier[];
}

const files = import.meta.glob<ModBossData>("./modbosses/*.json", { eager: true, import: "default" });

/**
 * The bosses whose files can be read, registered with the share-code package. A file it refuses (a name no boss can have,
 * a rating out of range) is left out with a warning, so one bad file doesn't stop the whole site (#424).
 */
export function loadModBosses(found: Record<string, ModBossData>): ModBossData[] {
  const loaded: ModBossData[] = [];
  for (const [file, boss] of Object.entries(found)) {
    try {
      registerModBoss(boss.name, boss.rating);
      loaded.push(boss);
    } catch (error) {
      console.warn(`Left out the mod boss in ${file}: ${error instanceof Error ? error.message : String(error)}`);
    }
  }
  return loaded.sort((a, b) => a.name.localeCompare(b.name));
}

/** Every boss the site has a file for, by name */
export const MOD_BOSSES: readonly ModBossData[] = loadModBosses(files);

/** The data of the mod boss with the name, in any case, or undefined */
export const modBossData = (name: string): ModBossData | undefined =>
  MOD_BOSSES.find((boss) => boss.name.toLowerCase() === name.toLowerCase());
