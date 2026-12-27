// @vitest-environment happy-dom
// The bosses other mods add (#363, #374): the site lists the ones it has a file for (src/data/modbosses/<name>.json, written by the
// boss mod's tests, which also check that the file is what the mod gives), and knows no boss by name in its code

import { readdirSync, readFileSync, statSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it, vi } from "vitest";
import {
  byBossName,
  canonicalBossName,
  defaultOptions,
  isBossName,
  modBossRating,
  registeredModBosses,
  registerModBoss,
  usesModBoss,
  type BossOptions,
  type Challenge,
  type ModBossRating,
} from "@cbc/share-code";
import { difficultyPoints } from "@cbc/share-code/difficulty";
import { setupFacts } from "@cbc/share-code/warnings";
import { loadModBosses, MOD_BOSSES, modBossData, type ModBossData } from "../src/data/modBosses";
import { GAME } from "../src/data/types";
import { tierCards } from "../src/preview/compute";
import { renderTiers } from "../src/preview/render";
import { modBossWarning, newestVersion, safeLink, type Note } from "../src/preview/warnings";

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

  // 8 skulls: 5 more than its own 3, and 2 more than its Elite's 6
  it.each([
    [false, 1.25 + 5 * 0.3],
    [true, 1.25 + 3 + 2 * 0.3],
  ])("rates it by its own weight and skulls (Elite %s)", (Elite, points) => {
    registerModBoss("Ratedbloon", rating);
    const options: BossOptions = { ...defaultOptions(), Boss: "Ratedbloon", Elite, SkullMode: "EvenlySpaced", SkullCount: 8 };
    expect(difficultyPoints(setupFacts({ options }))).toBeCloseTo(points, 6);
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

describe("a setup with a mod's boss (#374)", () => {
  const setup = (changes: Partial<BossOptions>): BossOptions => ({ ...defaultOptions(), ...changes });

  it("uses one when only the setup's boss is, or only the last tier's", () => {
    expect(usesModBoss(setup({ Boss: "Mk2Boss", Tiers: 1, TierBosses: "Lych" }))).toBe(true);
    expect(usesModBoss(setup({ Tiers: 2, TierBosses: "Lych,Mk2Boss" }))).toBe(true);
    expect(usesModBoss(setup({ Tiers: 1, TierBosses: "Lych,Mk2Boss" }))).toBe(false);
  });

  /** What a note reads as, links and all */
  const text = (notes: Note[]): string[] => notes.map((note) => (typeof note === "string" ? note : note.map((part) => (typeof part === "string" ? part : part.text)).join("")));

  it("says which mod's bosses it needs", () => {
    expect(text(modBossWarning(setup({ Boss: "Mk2Boss" })))).toEqual([
      "Needs a boss mod: Mk2Boss is added by a mod, and the game plays this setup only with it.",
    ]);
    expect(text(modBossWarning(setup({ Boss: "Mk2Boss", Tiers: 2, TierBosses: ",ZedBoss" })))).toEqual([
      "Needs a boss mod: Mk2Boss, ZedBoss are added by a mod, and the game plays this setup only with it.",
    ]);
    expect(modBossWarning(setup({ Boss: "Lych" }))).toEqual([]);
  });

  it("links to the mod of each boss whose file says where it is, and says the version it needs (#517)", () => {
    const gildebloon = { text: "Gildebloon", href: "https://github.com/pedersebastian/Gildebloon" };
    const needs = ` It needs Custom Boss Challenge ${modBossData("Gildebloon")!.minCbcVersion} or newer.`;
    expect(modBossWarning(setup({ Boss: "Gildebloon" }))).toEqual([
      ["Needs a boss mod: ", gildebloon, " is added by a mod, and the game plays this setup only with it.", needs],
    ]);
    // One with a file and one without
    expect(modBossWarning(setup({ Boss: "Mk2Boss", Tiers: 2, TierBosses: ",Gildebloon" }))).toEqual([
      ["Needs a boss mod: ", "Mk2Boss", ", ", gildebloon, " are added by a mod, and the game plays this setup only with it.", needs],
    ]);
  });

  it("puts the link in the note under the Tier Preview, and nothing but text without one", () => {
    const challenge = { bossSpeed: 1, bossHealth: 1 } as Challenge;
    const notes = (boss: string): Element => renderTiers(setup({ Boss: boss }), challenge, modBossWarning(setup({ Boss: boss })));
    const link = notes("Gildebloon").querySelector<HTMLAnchorElement>(".note a")!;
    expect([link.textContent, link.href, link.target, link.rel]).toEqual([
      "Gildebloon", "https://github.com/pedersebastian/Gildebloon", "_blank", "noopener",
    ]);
    expect(notes("Mk2Boss").querySelectorAll(".note")).toHaveLength(1);
    expect(notes("Mk2Boss").querySelector(".note a")).toBeNull();
  });

  it("links to nothing but https pages", () => {
    expect(safeLink("https://example.com/mod")).toBe("https://example.com/mod");
    for (const link of [undefined, "", "http://example.com", "javascript:alert(1)", "data:text/html,x", "//example.com", "mod"]) {
      expect(safeLink(link)).toBeUndefined();
    }
  });

  it("knows the newest version, and takes only versions", () => {
    expect(newestVersion(["2.9.0", "2.18.0", "", "2.18"])).toBe("2.18.0");
    expect(newestVersion(["", "soon", "<b>3.0.0</b>"])).toBe("");
    // Text on one side only, and a part with more than one digit first (#533)
    expect(newestVersion(["v3.0.0", "2.18.0"])).toBe("2.18.0");
    expect(newestVersion(["3.0.0-beta", "2.18.0"])).toBe("2.18.0");
    expect(newestVersion(["10.0.0", "2.18.0"])).toBe("10.0.0");
  });

  it("shows a boss's own numbers for the tiers after 5, without the 1.5 times for each (#467)", () => {
    const tiers = Array.from({ length: 6 }, (_, i) => ({ health: 1000 * (i + 1), speed: i + 1, skulls: [0.5] }));
    GAME.bosses.Sixbloon = { normal: tiers, elite: tiers };
    try {
      const cards = tierCards(setup({ Boss: "Sixbloon", Tiers: 7 }), { bossSpeed: 1, bossHealth: 1 } as Challenge);
      expect(cards[4]).toMatchObject({ healthValue: 5000, speedValue: 5 });
      expect(cards[5]).toMatchObject({ healthValue: 6000, speedValue: 6 });
      // It gives none for tier 7, which is tier 5 made stronger twice
      expect(cards[6]).toMatchObject({ healthValue: 5000 * 1.5 ** 2, speedValue: 5 });
    } finally {
      delete GAME.bosses.Sixbloon;
    }
  });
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
