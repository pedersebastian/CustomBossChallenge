// Port of Config/BossOptions.cs: the boss part of a setup, read the way Json.NET reads it, then brought into range

import { DATA, type Json, type JsonObject } from "./data";
import { MAX_SKULLS, evenlySpaced, normalizeCustom, parseCustom } from "./math/skulls";
import {
  clampHealthPerTier,
  clampSpeedPerTier,
  clampTiers,
  healthPerTierFromExtraTierHealth,
  normalizeRounds,
  spawnRounds,
} from "./math/tiers";
import { isBossName } from "./bossName";
import { canonicalBossName } from "./modBosses";
import { clamp, toLowerAscii } from "./math/dotnet";
import { FOLLOWS, RANDOM, normalizeTierBosses, parseTierList, tierEntry, tierPercents, withTier, type TierBoss } from "./math/tierBosses";

export const SKULL_MODES = ["Vanilla", "EvenlySpaced", "Custom"] as const;
export type SkullMode = (typeof SKULL_MODES)[number];

/** The skull modes as the Boss Creator names them (Texts.SkullsVanilla, SkullsEvenlySpaced, SkullsCustom) (#114) */
export const SKULL_MODE_NAMES: Record<SkullMode, string> = { Vanilla: "Vanilla", EvenlySpaced: "Evenly Spaced", Custom: "Custom %" };

/** The game's bosses, in the order of its BossType: the ones the Studio and Random offer */
export const BOSSES = DATA.bosses;

/**
 * Which rounds Boss Event Rounds play in CHIMPS (#139): the newest CHIMPS event's ("chimpsboss", Diamondback, 2026),
 * the earlier ones' ("chimpsbloonarius", Bloonarius 2024 and Dreadbloon 2025) or the boss's own, as in the other modes
 * (codes from 2.12, CBC5). New values go at the end, so the numbers keep their meaning.
 */
export const CHIMPS_ROUNDS = ["Newest", "Earlier", "Own"] as const;
export type ChimpsRounds = (typeof CHIMPS_ROUNDS)[number];

/** The game mode of CHIMPS in the challenge (BossOptions.ChimpsMode) */
export const CHIMPS_MODE = "Clicks";

export interface BossOptions {
  Boss: string;
  Elite: boolean;
  SkullMode: SkullMode;
  SkullCount: number;
  CustomSkulls: string;
  Tiers: number;
  SpeedPerTier: number;
  HealthPerTier: number;
  SpawnRounds: string | null;
  /** The boss of each tier in Advanced Mode, or null for the same boss on every tier (codes from 2.9, CBC3) */
  TierBosses?: string | null;
  /**
   * The tiers whose bosses a game picked at random, like "2,5", in a code with those bosses (CBC7, #270): they show as
   * Random until the boss arrives
   */
  RandomTiers?: string | null;
  /** The boss events' own rounds, in Standard and in Advanced Mode (codes from 2.10, CBC4) */
  BossEventRounds: boolean;
  /**
   * Which CHIMPS boss events' rounds Boss Event Rounds play in CHIMPS (codes from 2.11); left out of codes when it is
   * Newest, the default
   */
  ChimpsRounds?: ChimpsRounds;
  /** Codes from before 2.3; sanitize turns it into HealthPerTier */
  ExtraTierHealth?: number | null;
}

/** A value Json.NET can't turn into the option's type; the whole code is then unreadable, like in the mod */
export class OptionTypeError extends Error {}

const DEFAULTS = DATA.defaultOptions as unknown as BossOptions;

/** The defaults codes compare with (BossOptions' own), Boss Event Rounds off */
export const defaultOptions = (): BossOptions => ({ ...DEFAULTS, ChimpsRounds: "Newest" });

/** What a new setup starts with (BossOptions.NewSetup, #251): the defaults, with Boss Event Rounds on */
export const newSetupOptions = (): BossOptions => ({ ...defaultOptions(), BossEventRounds: true });

/** The options as JSON, the way the mod writes them (OptionsJson in Persistence/SetupCode.cs) */
export function optionsJson(options: BossOptions): JsonObject {
  const json: JsonObject = {
    Boss: options.Boss,
    Elite: options.Elite,
    SkullMode: options.SkullMode,
    SkullCount: options.SkullCount,
    CustomSkulls: options.CustomSkulls,
    Tiers: options.Tiers,
    SpeedPerTier: options.SpeedPerTier,
    HealthPerTier: options.HealthPerTier,
  };
  // In the order BossOptions declares them, as Json.NET writes them; null ones are left out like in the mod
  if (options.ExtraTierHealth != null) json.ExtraTierHealth = options.ExtraTierHealth;
  json.SpawnRounds = options.SpawnRounds;
  if (options.TierBosses != null) json.TierBosses = options.TierBosses;
  if (options.RandomTiers != null) json.RandomTiers = options.RandomTiers;
  json.BossEventRounds = options.BossEventRounds;
  // DefaultValueHandling.Ignore in the mod: Newest is left out, so codes without it stay the same
  if (options.ChimpsRounds !== undefined && options.ChimpsRounds !== "Newest") json.ChimpsRounds = options.ChimpsRounds;
  return json;
}

function toInt(value: Json, name: string): number {
  // CodeFormat.IntText: only these four white space characters, which Number also skips
  const number = typeof value === "string" && /^[ \t\r\n]*[+-]?[0-9]+[ \t\r\n]*$/.test(value) ? Number(value) : value;
  if (typeof number !== "number" || !Number.isInteger(number) || number < -2_147_483_648 || number > 2_147_483_647) {
    throw new OptionTypeError(`${name} is not a whole number`);
  }
  return number;
}

function toNullableString(value: Json, name: string): string | null {
  if (value === null) return null;
  if (typeof value === "string") return value;
  if (typeof value === "number" || typeof value === "boolean") return String(value);
  throw new OptionTypeError(`${name} is not text`);
}

function toEnum(value: Json, names: readonly string[], name: string, otherNames = false): string | number {
  if (typeof value === "string") {
    // CodeFormat.EnumText: letters and digits, with the same white space around them as IntText
    const text = ENUM_TEXT.test(value) ? value.replace(/[ \t\r\n]/g, "") : null;
    const found = names.find((candidate) => text !== null && toLowerAscii(candidate) === toLowerAscii(text));
    if (found !== undefined) return found;
    // A boss no mod here adds keeps its name, so a code with one reads back as it was (#373, #374)
    if (otherNames && text !== null && isBossName(text)) return canonicalBossName(text);
    throw new OptionTypeError(`${name} '${value}' is unknown`);
  }
  // A number is the enum's value; an undefined one is replaced by sanitize
  return toInt(value, name);
}

/** The options a code can hold, and the JSON type each must have; a "?" type may also be null */
const OPTION_TYPES: Record<string, string> = {
  Boss: "enum", Elite: "bool", SkullMode: "enum", SkullCount: "int", CustomSkulls: "text?", Tiers: "int",
  SpeedPerTier: "int", HealthPerTier: "int", ExtraTierHealth: "int?", SpawnRounds: "text?", TierBosses: "text?",
  RandomTiers: "text?", BossEventRounds: "bool", ChimpsRounds: "enum",
};

/** A whole number in text, only ASCII digits and spaces, like CodeFormat.IntText */
const INT_TEXT = /^[ \t\r\n]*[+-]?[0-9]+[ \t\r\n]*$/;
/** An enum's name in text, like CodeFormat.EnumText */
const ENUM_TEXT = /^[ \t\r\n]*[A-Za-z][A-Za-z0-9]*[ \t\r\n]*$/;

const isInt32 = (value: Json): value is number =>
  typeof value === "number" && Number.isInteger(value) && value >= -2_147_483_648 && value <= 2_147_483_647;

/**
 * CodeFormat.TypedOptions: a code's options, each with the JSON type it must have, or an OptionTypeError (#113). The mod
 * reads codes the same way, so neither takes Json.NET's guesses like 5.5 for 6, "1" for Lych or 3 for true. Options the
 * mod doesn't have are left out.
 */
export function typedOptions(diff: JsonObject): JsonObject {
  const typed: JsonObject = {};
  for (const [name, value] of Object.entries(diff)) {
    const type = Object.prototype.hasOwnProperty.call(OPTION_TYPES, name) ? OPTION_TYPES[name] : undefined;
    if (type === undefined) continue;
    if (value === null) {
      if (!type.endsWith("?")) throw new OptionTypeError(`${name} is null`);
      typed[name] = null;
      continue;
    }
    const base = type.replace("?", "");
    if (base === "bool" && typeof value === "boolean") typed[name] = value;
    else if (base === "text" && typeof value === "string") typed[name] = value;
    else if ((base === "int" || base === "enum") && isInt32(value)) typed[name] = value === 0 ? 0 : value;
    else if (base === "int" && typeof value === "string" && INT_TEXT.test(value) && isInt32(Number(value))) typed[name] = Number(value);
    else if (base === "enum" && typeof value === "string" && ENUM_TEXT.test(value)) typed[name] = value;
    else throw new OptionTypeError(`${name} has the wrong type`);
  }
  return typed;
}

/** Options as read, before sanitize: an enum can still be a number the game doesn't know */
export type RawOptions = Omit<BossOptions, "Boss" | "SkullMode" | "ChimpsRounds"> & {
  Boss: string | number;
  SkullMode: string | number;
  ChimpsRounds: string | number;
};

/** Reads the options JSON with the types BossOptions has; throws OptionTypeError like Json.NET would */
export function readOptions(json: JsonObject): RawOptions {
  // Missing keys keep the default; a null where a value is needed can't be read, like in Json.NET
  const get = (key: keyof BossOptions): Json =>
    Object.prototype.hasOwnProperty.call(json, key) ? json[key] : ((DEFAULTS[key] ?? null) as Json);
  const boolean = (value: Json, name: string): boolean => {
    if (typeof value !== "boolean") throw new OptionTypeError(`${name} is not true or false`);
    return value;
  };
  return {
    Boss: toEnum(get("Boss"), BOSSES, "Boss", true),
    Elite: boolean(get("Elite"), "Elite"),
    SkullMode: toEnum(get("SkullMode"), SKULL_MODES, "SkullMode"),
    SkullCount: toInt(get("SkullCount"), "SkullCount"),
    CustomSkulls: toNullableString(get("CustomSkulls"), "CustomSkulls") as string,
    Tiers: toInt(get("Tiers"), "Tiers"),
    SpeedPerTier: toInt(get("SpeedPerTier"), "SpeedPerTier"),
    HealthPerTier: toInt(get("HealthPerTier"), "HealthPerTier"),
    SpawnRounds: toNullableString(get("SpawnRounds"), "SpawnRounds"),
    ExtraTierHealth: get("ExtraTierHealth") === null ? null : toInt(get("ExtraTierHealth"), "ExtraTierHealth"),
    TierBosses: toNullableString(get("TierBosses"), "TierBosses"),
    RandomTiers: hasOwn(json, "RandomTiers") ? toNullableString(json.RandomTiers, "RandomTiers") : null,
    BossEventRounds: boolean(get("BossEventRounds"), "BossEventRounds"),
    // Not in the defaults the website knows, as the mod leaves it out of them
    ChimpsRounds: hasOwn(json, "ChimpsRounds") ? toEnum(json.ChimpsRounds, CHIMPS_ROUNDS, "ChimpsRounds") : "Newest",
  };
}

const hasOwn = (json: JsonObject, key: string): boolean => Object.prototype.hasOwnProperty.call(json, key);

const enumName = (value: string | number, names: readonly string[], fallback: string): string =>
  typeof value === "string" ? value : Number.isInteger(value) && value >= 0 && value < names.length ? names[value] : fallback;

/**
 * BossOptions.Sanitized: every value in the range the Boss Creator allows. RandomTiers is only kept when the code's
 * version holds it (CBC7, #270), like BossOptions.SanitizedFromCode; older readers dropped it.
 */
export function sanitize(raw: RawOptions, keepRandomTiers = false): BossOptions {
  const tierBosses = normalizeTierBosses(raw.TierBosses);
  const randomTiers = keepRandomTiers ? sanitizedRandomTiers(raw.RandomTiers, tierBosses, clampTiers(raw.Tiers)) : null;
  return {
    Boss: enumName(raw.Boss, BOSSES, DEFAULTS.Boss),
    Elite: raw.Elite,
    SkullMode: enumName(raw.SkullMode, SKULL_MODES, DEFAULTS.SkullMode) as SkullMode,
    SkullCount: clamp(raw.SkullCount, 0, MAX_SKULLS),
    CustomSkulls: normalizeCustom(raw.CustomSkulls, DEFAULTS.CustomSkulls),
    Tiers: clampTiers(raw.Tiers),
    SpeedPerTier: clampSpeedPerTier(raw.SpeedPerTier),
    HealthPerTier: clampHealthPerTier(
      raw.ExtraTierHealth != null && raw.HealthPerTier === 0
        ? healthPerTierFromExtraTierHealth(raw.ExtraTierHealth)
        : raw.HealthPerTier,
    ),
    SpawnRounds: normalizeRounds(raw.SpawnRounds),
    TierBosses: tierBosses,
    // Left out when there is none, like the mod's JSON leaves it out
    ...(randomTiers != null ? { RandomTiers: randomTiers } : {}),
    BossEventRounds: raw.BossEventRounds,
    ChimpsRounds: enumName(raw.ChimpsRounds, CHIMPS_ROUNDS, "Newest") as ChimpsRounds,
    ExtraTierHealth: null,
  };
}

/** BossOptions.SanitizedRandomTiers: in order, without duplicates and tiers past Tiers, or null in Standard Mode */
function sanitizedRandomTiers(list: string | null | undefined, tierBosses: string | null, tiers: number): string | null {
  if (tierBosses == null) return null;
  const random = [...new Set(parseTierList(list).filter((tier) => tier <= tiers))].sort((a, b) => a - b);
  return random.length > 0 ? random.join(",") : null;
}

/** BossOptions.WasRandom: whether a game picked the tier's boss at random, so it is a secret until it arrives (#270) */
export const wasRandom = (options: BossOptions, tier: number): boolean =>
  parseTierList(options.RandomTiers).includes(tier);

/**
 * The options as a player sees them before the game: a tier whose boss a game picked at random shows as Random, with its
 * Elite, speed, health and skulls, so the boss stays a secret until it arrives (#270), like the Boss Creator's Tier
 * Preview. Options without such tiers come back as they are.
 */
export function hideRandomPicks(options: BossOptions): BossOptions {
  const picked = parseTierList(options.RandomTiers);
  if (!isMixed(options) || picked.length === 0) return options;
  let list: string | null | undefined = options.TierBosses;
  for (const tier of picked) list = withTier(list, tier, { ...tierEntry(list, tier), boss: RANDOM });
  return { ...options, TierBosses: list };
}

/** BossOptions.WithoutRandomMark: the options without the mark that a game picked the tier's boss at random */
export function withoutRandomMark(options: BossOptions, tier: number): BossOptions {
  if (!wasRandom(options, tier)) return options;
  const left = parseTierList(options.RandomTiers).filter((other) => other !== tier);
  const { RandomTiers: _, ...rest } = options;
  return left.length > 0 ? { ...rest, RandomTiers: left.join(",") } : rest;
}

/** The skull thresholds (0-1, descending) the options ask for, or null to keep the vanilla skulls */
export function skullPercents(options: BossOptions): number[] | null {
  if (options.SkullMode === "EvenlySpaced") return evenlySpaced(options.SkullCount);
  if (options.SkullMode === "Custom") return parseCustom(options.CustomSkulls);
  return null;
}

/**
 * The skull thresholds a tier asks for, or null to keep its boss's own: in Advanced Mode the tier's own skulls, and the
 * Skulls option for a tier that keeps Vanilla (BossOptions.TierSkullPercents)
 */
export const tierSkullPercents = (options: BossOptions, tier: number): number[] | null =>
  tierPercents(entryOf(options, tier)) ?? skullPercents(options);

/** The skull mode a tier has, the tier's own in Advanced Mode */
export function tierSkullMode(options: BossOptions, tier: number): SkullMode {
  const own = entryOf(options, tier).skulls;
  return own === "Vanilla" ? options.SkullMode : own;
}

/** The round each tier spawns on */
export const effectiveSpawnRounds = (options: BossOptions): number[] => spawnRounds(options.Tiers, options.SpawnRounds);

/** Whether the tiers can have different bosses */
export const isMixed = (options: BossOptions): boolean => options.TierBosses != null;

/** The game mode of Apopalypse in the challenge (BossOptions.ApopalypseMode) */
export const APOPALYPSE_MODE = "Apopalypse";

/**
 * BossOptions.HasRandomRounds: Apopalypse plays random rounds of its own, which a merged round set would turn off, so
 * Boss Event Rounds stay out of it (#354)
 */
export const hasRandomRounds = (mode: unknown): boolean => mode === APOPALYPSE_MODE;

/**
 * BossOptions.UsesBossEventRoundsIn: the event rounds are played in Standard and in Advanced Mode (#84), in every mode
 * but one with random rounds of its own; without a mode, whether the option is on
 */
export const usesBossEventRounds = (options: BossOptions, mode?: unknown): boolean =>
  options.BossEventRounds && !hasRandomRounds(mode);

/**
 * The round set Boss Event Rounds play in <mode>: in CHIMPS the CHIMPS events' set ChimpsRounds picks, for every
 * boss, otherwise null for each boss's own, also in CHIMPS with "Own" (BossOptions.EventRoundSet)
 */
export function chimpsEventRoundSet(options: BossOptions, mode: string): string | null {
  if (mode !== CHIMPS_MODE || options.ChimpsRounds === "Own") return null;
  return options.ChimpsRounds === "Earlier" ? "chimpsbloonarius" : "chimpsboss";
}

/** What a tier was set to: the setup's boss (boss null), a boss of its own, or Random (BossOptions.EntryOf) */
export const entryOf = (options: BossOptions, tier: number): TierBoss =>
  isMixed(options) ? tierEntry(options.TierBosses, tier) : FOLLOWS;

/** The boss and Elite of a tier; a Random tier has the setup's boss until the game starts (BossOptions.BossOf) */
export function bossOf(options: BossOptions, tier: number): { boss: string; elite: boolean } {
  const entry = entryOf(options, tier);
  return entry.boss === null || entry.boss === "Random"
    ? { boss: options.Boss, elite: options.Elite }
    : { boss: entry.boss, elite: entry.elite };
}

/** Whether a boss is one a mod adds (#363): any name that isn't one of the game's bosses */
export const isModBoss = (boss: string): boolean => !BOSSES.includes(boss);

/**
 * Whether the setup has a boss a mod adds, for itself or one of the tiers it plays (BossOptions.UsesModBoss); its codes
 * are CBC8
 */
export function usesModBoss(options: BossOptions): boolean {
  if (isModBoss(options.Boss)) return true;
  for (let tier = 1; tier <= clampTiers(options.Tiers); tier++) {
    if (isModBoss(bossOf(options, tier).boss)) return true;
  }
  return false;
}

/** The boss a tier has in Advanced Mode, e.g. "Elite Lych" or "Random" */
export function tierBossName(options: BossOptions, tier: number): string {
  const entry = entryOf(options, tier);
  if (entry.boss === "Random") return entry.elite ? "Random Elite" : "Random";
  const { boss, elite } = bossOf(options, tier);
  return `${elite ? "Elite " : ""}${boss}`;
}

/** The name a new setup gets, e.g. "Custom Lych" or "Custom Elite Lych" */
export const defaultName = (options: BossOptions): string =>
  isMixed(options) ? "Custom Boss Gauntlet" : `Custom ${options.Elite ? "Elite " : ""}${options.Boss}`;
