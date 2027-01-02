// The shapes of the JSON files WebDataTest (Tests/WebDataTest.cs) exports from the game

import game from "./game.json";
import examples from "./examples.json";
import tierLook from "./tierlook.json";
import { MOD_BOSSES } from "./modBosses";

export type Json = null | boolean | number | string | Json[] | { [key: string]: Json };
export type JsonObject = { [key: string]: Json };

export interface BossTier {
  health: number;
  speed: number;
  /** Vanilla skull thresholds, 0-1 */
  skulls: number[];
}

export interface GameData {
  gameVersion: string;
  /** The challenge share codes are made against, without the player's name and seed */
  defaultChallenge: JsonObject;
  defaultOptions: JsonObject;
  /** What a code may set in the challenge, with the JSON type of each field (CodeFormat.ChallengeFields) */
  challengeFields: JsonObject;
  bosses: Record<string, { normal: BossTier[]; elite: BossTier[] }>;
  maps: Record<string, string>;
  /** Each map's group in the game's map lists: Beginner, Intermediate, Advanced or Expert */
  mapDifficulties: Record<string, string>;
  /** How far a boss walks on each map, for the difficulty rating (#575); a map may be missing */
  mapLengths: Record<string, number>;
  towers: Record<string, string>;
  /** Each tower's class in the game: Primary, Military, Magic, Support, or Hero for the heroes */
  towerSets: Record<string, string>;
  /** The towers that have a paragon, the only ones the paragon lock applies to */
  paragonTowers: string[];
  modes: Record<string, string>;
  difficulties: Record<string, string>;
  unsupportedModes: string[];
  limits: {
    maxCodeLength: number;
    maxJsonLength: number;
    maxNameLength: number;
    minMultiplier: number;
    maxMultiplier: number;
    minBossSpeed: number;
    maxBossSpeed: number;
    minBossHealth: number;
    maxBossHealth: number;
    maxCash: number;
    maxLives: number;
    maxRevives: number;
    maxTowerCount: number;
    maxTiersUsed: number;
    maxBlockedTiers: number;
    /** How many different paragons the game has (ParagonMath.Available): a Max Paragons of this or more is no limit */
    paragons: number;
  };
}

/** How strong one tier above 5 looks (Config/TierLook.cs) */
export interface TierLookTier {
  tier: number;
  /** How strongly the glow over the boss shows, before pulsing */
  glowAlpha: number;
  /** The size of the aura behind the boss compared with the boss */
  auraSize: number;
  auraAlpha: number;
  /** How much bigger the boss is drawn than tier 5 */
  scale: number;
  /** How far the glow and aura swing around their strength, as a share of it */
  pulseAmplitude: number;
  /** Seconds per pulse */
  pulsePeriod: number;
}

export interface TierLookData {
  /** The colours of tiers 6 to 10 per boss, as hex codes like #9BFF2E */
  themes: Record<string, string[]>;
  /** The colours of bosses the game adds later */
  defaultTheme: string[];
  /** Tiers 6 to 10 */
  tiers: TierLookTier[];
}

export interface Example {
  name: string;
  description: string;
  code: string;
}

export const GAME = game as unknown as GameData;
// The mod bosses' numbers sit with the game's, so a tier's card is made the same way for every boss
for (const boss of MOD_BOSSES) GAME.bosses[boss.name] = { normal: boss.normal, elite: boss.elite };
export const EXAMPLES = examples as Example[];

/**
 * The names the website shows for a few towers instead of the game's: the Challenge Editor's "Chosen Primary Hero"
 * is the hero each player has picked as their own, whoever that is (#128)
 */
const TOWER_NAMES: Record<string, string> = { ChosenPrimaryHero: "Your own hero" };

/** A tower's or hero's name as the website shows it */
export const towerName = (id: string): string => TOWER_NAMES[id] ?? GAME.towers[id] ?? id;
export const TIER_LOOK = tierLook as TierLookData;
