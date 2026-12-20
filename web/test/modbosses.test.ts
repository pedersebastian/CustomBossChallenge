// The bosses other mods add (#363, #374): the site lists the ones it has a file for (src/data/modbosses/<name>.json, written by the
// boss mod's tests, which also check that the file is what the mod gives), and knows no boss by name in its code

import { readdirSync, readFileSync, statSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it, vi } from "vitest";
import {
  byBossName,
  canonicalBossName,
  isBossName,
  modBossRating,
  registeredModBosses,
  registerModBoss,
  type ModBossRating,
} from "@cbc/share-code";
import { loadModBosses, MOD_BOSSES, modBossData, type ModBossData } from "../src/data/modBosses";
import { GAME } from "../src/data/types";

describe("isBossName, as the mod's BossRegistry.NameProblem", () => {
  it("takes a boss's name", () => expect(isBossName("Moonbloon")).toBe(true));
  // The first and last of the letters and digits a name can have
  for (const name of ["Aaz", "Zaz09z"]) {
    it(`takes "${name}"`, () => expect(isBossName(name)).toBe(true));
  }
  // #420: a boss named Default would take the game's own round set, "default"
  for (const name of ["Random", "Default", "default", "ChimpsBoss", "SpikeElite", "Spike2", "Tombstone", "minilych", ""]) {
    it(`refuses "${name}"`, () => expect(isBossName(name)).toBe(false));
  }
  it("refuses no name at all", () => {
    expect(isBossName(null)).toBe(false);
    expect(isBossName(undefined)).toBe(false);
  });
});

describe("registerModBoss (#363)", () => {
  const rating: ModBossRating = { weight: 1.25, skullWeight: 0.3, skulls: 3, eliteSkulls: 6 };

  it("keeps the name as the boss's mod writes it, and the boss's rating", () => {
    registerModBoss("Registerbloon", rating);
    expect(canonicalBossName("REGISTERBLOON")).toBe("Registerbloon");
    expect(modBossRating("registerbloon")).toEqual(rating);
    expect(registeredModBosses()).toContain("Registerbloon");
  });

  it("leaves a name nobody registered as it is, without a rating", () => {
    expect(canonicalBossName("NOBODYBLOON")).toBe("NOBODYBLOON");
    expect(modBossRating("Nobodybloon")).toBeUndefined();
  });

  it("refuses a name a boss can't have, and says which", () => {
    expect(() => registerModBoss("Ends1", rating)).toThrow("Ends1 can't be the name of a boss");
  });
});

describe("byBossName (#424)", () => {
  const table: Record<string, number> = { Lych: 0.75 };
  it("finds a boss the table has", () => expect(byBossName(table, "Lych")).toBe(0.75));
  // Names a mod's boss can have that a plain lookup finds on every object
  for (const name of ["constructor", "toString", "hasOwnProperty", "valueOf"]) {
    it(`finds nothing for "${name}"`, () => {
      expect(isBossName(name)).toBe(true);
      expect(byBossName(table, name)).toBeUndefined();
    });
  }
});

describe("loadModBosses (#424)", () => {
  const boss = (name: string): ModBossData => ({ ...MOD_BOSSES[0], name });
  it("leaves out a file the package refuses, with a warning, and keeps the rest", () => {
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});
    try {
      const loaded = loadModBosses({ "./modbosses/bad.json": boss("Random"), "./modbosses/good.json": boss("Sunbloon") });
      expect(loaded.map((entry) => entry.name)).toEqual(["Sunbloon"]);
      expect(warn).toHaveBeenCalledOnce();
      expect(String(warn.mock.calls[0][0])).toContain("bad.json");
    } finally {
      warn.mockRestore();
    }
  });
});

describe("the mod bosses' data files", () => {
  it("has at least the mod's own", () => expect(MOD_BOSSES.length).toBeGreaterThan(0));

  for (const boss of MOD_BOSSES) {
    describe(boss.name, () => {
      it("has a name a boss can have, and is the file's name", () => {
        expect(isBossName(boss.name)).toBe(true);
        expect(readdirSync(join(__dirname, "..", "src", "data", "modbosses"))).toContain(`${boss.name.toLowerCase()}.json`);
      });

      it("has the five tiers of the game's bosses, normal and Elite, with skulls as the rating says", () => {
        for (const [tiers, skulls] of [[boss.normal, boss.rating.skulls], [boss.elite, boss.rating.eliteSkulls]] as const) {
          expect(tiers).toHaveLength(5);
          for (const tier of tiers) {
            expect(tier.health).toBeGreaterThan(0);
            expect(tier.speed).toBeGreaterThan(0);
            expect(tier.skulls).toHaveLength(skulls);
            expect([...tier.skulls].sort((a, b) => b - a)).toEqual(tier.skulls);
          }
        }
      });

      it("has the portraits it lists, and a name to show", () => {
        expect(boss.displayName).not.toBe("");
        for (const file of boss.portraits) {
          expect(file, `${boss.name}'s portrait`).toMatch(new RegExp(`^${boss.name}(Elite)?\\.webp$`));
          expect(statSync(join(__dirname, "..", "public", "bosses", file)).size).toBeGreaterThan(0);
        }
      });

      it("is on the site's side as a boss with numbers and a rating", () => {
        expect(GAME.bosses[boss.name].normal).toBe(boss.normal);
        expect(modBossRating(boss.name)).toEqual(boss.rating);
        expect(modBossData(boss.name.toUpperCase())).toBe(boss);
        expect(boss.colour === "" || /^#[0-9a-fA-F]{6}$/.test(boss.colour)).toBe(true);
        expect(["Bloonarius", "Lych", "Vortex", "Dreadbloon", "Phayze", "Blastapopoulos", "Diamondback"]).toContain(boss.host);
      });
    });
  }
});

describe("the site's code", () => {
  /** The files of a folder that hold code, not the data */
  function sources(folder: string): string[] {
    return readdirSync(folder).flatMap((entry) => {
      const path = join(folder, entry);
      // The data files (and src/data's JSON) are where the names live; the code next to them is scanned
      if (statSync(path).isDirectory()) return entry === "modbosses" ? [] : sources(path);
      return /\.(ts|css|html|mjs)$/.test(entry) ? [path] : [];
    });
  }

  it("names no boss a mod adds: they come from the data files", () => {
    const names = MOD_BOSSES.map((boss) => boss.name);
    const files = [
      ...sources(join(__dirname, "..", "src")),
      ...sources(join(__dirname, "..", "packages", "share-code", "src")),
      ...sources(join(__dirname, "..", "scripts")),
      // The pages at the web root, which are code too
      ...readdirSync(join(__dirname, "..")).filter((file) => file.endsWith(".html")).map((file) => join(__dirname, "..", file)),
    ];
    expect(files.length).toBeGreaterThan(20);
    for (const file of files) {
      const text = readFileSync(file, "utf8").toLowerCase();
      for (const name of names) expect(text.includes(name.toLowerCase()), `${file} names ${name}`).toBe(false);
    }
  });
});
