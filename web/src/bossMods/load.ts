// Finds the boss mods on GitHub (#509): the repositories with the topic cbc-mod, each with what its ModHelperData says,
// the way Mod Helper's mod browser finds mods by btd6-mod. One search per visit, as GitHub only allows ten a minute
// without a login; the rest is read from raw.githubusercontent.com, which doesn't count. Nothing here touches the page
// and fetch is given in, so a scheduled Action could make the list instead if the limits ever get in the way.

import { BANNED } from "./banned";
import { cleanText, readModHelperData } from "./modHelperData";

export const TOPIC = "cbc-mod";

/** GitHub's most for one search; the list shows no more */
export const MAX_MODS = 100;

export const SEARCH_URL =
  `https://api.github.com/search/repositories?q=${encodeURIComponent(`topic:${TOPIC} fork:true`)}&sort=updated&order=desc&per_page=${MAX_MODS}`;

/** Mod Helper's lists of verified and banned mod makers */
export const MODDERS_URL = "https://raw.githubusercontent.com/gurrenm3/BTD-Mod-Helper/master/modders.json";

const RAW = "https://raw.githubusercontent.com/";

/** The names the file can have, in the order Mod Helper looks for them */
const DATA_FILES = ["ModHelperData.cs", "ModHelperData.json", "ModHelperData.txt"];

/** How long one request may take, in ms */
export const REQUEST_TIME = 15_000;

/** How many repositories are read at the same time */
const AT_ONCE = 6;

export interface BossMod {
  /** From GitHub's answer, never from the mod's own file, so a mod can't point its links at another repository */
  owner: string;
  repo: string;
  name: string;
  author: string;
  description: string;
  version: string;
  /** The game version it was made for, or "" */
  worksOn: string;
  /** The icon's address; there may be no picture there */
  icon: string;
  stars: number;
  /** When something was last pushed to it, in ms */
  updated: number;
  /** Whether its owner is on Mod Helper's list of verified mod makers */
  verified: boolean;
}

export interface BossModList {
  mods: BossMod[];
  /** Repositories GitHub didn't answer for: they may be mods, but aren't shown */
  unread: number;
  /** Whether there are more repositories with the topic than the list asks for */
  more: boolean;
}

/** Why there is no list: GitHub's limit is reached (until `retryAt`, in ms, when it says so), or it didn't answer */
export class BossModsError extends Error {
  constructor(
    readonly problem: "Limit" | "Unavailable",
    readonly retryAt: number | null = null,
  ) {
    super(problem);
  }
}

type Fetch = (url: string, init: { signal: AbortSignal }) => Promise<Response>;

interface Answer {
  status: number;
  headers: Headers;
  text: string;
}

/** The whole answer, within the time; anything else is thrown. AbortSignal.timeout is too new for some browsers. */
async function get(fetch: Fetch, url: string): Promise<Answer> {
  const abort = new AbortController();
  const timer = setTimeout(() => abort.abort(), REQUEST_TIME);
  try {
    const response = await fetch(url, { signal: abort.signal });
    return { status: response.status, headers: response.headers, text: response.ok ? await response.text() : "" };
  } finally {
    clearTimeout(timer);
  }
}

const ok = (answer: Answer): boolean => answer.status >= 200 && answer.status < 300;

function parse(text: string): Record<string, unknown> | null {
  try {
    const json: unknown = JSON.parse(text);
    return typeof json === "object" && json !== null && !Array.isArray(json) ? (json as Record<string, unknown>) : null;
  } catch {
    return null;
  }
}

/** When the limit ends: GitHub gives seconds to wait, or the time in seconds the count starts again */
function retryAt(headers: Headers, now: number): number | null {
  const wait = Number(headers.get("retry-after") ?? NaN);
  if (Number.isFinite(wait) && wait > 0) return now + wait * 1000;
  const reset = Number(headers.get("x-ratelimit-reset") ?? NaN);
  return headers.get("x-ratelimit-remaining") === "0" && Number.isFinite(reset) && reset * 1000 > now ? reset * 1000 : null;
}

interface Repository {
  owner: string;
  repo: string;
  branch: string;
  fork: boolean;
  stars: number;
  updated: number;
}

/** What GitHub lets an owner and a repository be called, so neither can change where a link goes */
const isOwner = (name: unknown): name is string => typeof name === "string" && /^[\w-]{1,100}$/.test(name);
const isRepo = (name: unknown): name is string => typeof name === "string" && /^[\w.-]{1,100}$/.test(name) && !/^\.+$/.test(name);

function readRepository(item: unknown): Repository | null {
  if (typeof item !== "object" || item === null) return null;
  const { name, owner, default_branch: branch, fork, stargazers_count: stars, pushed_at: pushed } = item as Record<string, unknown>;
  const login = (owner as { login?: unknown } | null | undefined)?.login;
  const updated = typeof pushed === "string" ? Date.parse(pushed) : NaN;
  if (!isOwner(login) || !isRepo(name) || typeof branch !== "string" || branch === "" || Number.isNaN(updated)) return null;
  return { owner: login, repo: name, branch, fork: fork === true, stars: typeof stars === "number" ? stars : 0, updated };
}

async function search(fetch: Fetch, now: number): Promise<{ repositories: Repository[]; more: boolean }> {
  const answer = await get(fetch, SEARCH_URL);
  if (answer.status === 403 || answer.status === 429) throw new BossModsError("Limit", retryAt(answer.headers, now));
  const json = ok(answer) ? parse(answer.text) : null;
  if (!json || !Array.isArray(json.items)) throw new BossModsError("Unavailable");
  // A search GitHub gave up on can be empty although there are mods: that isn't "no mods yet"
  if (json.items.length === 0 && json.incomplete_results === true) throw new BossModsError("Unavailable");
  return {
    repositories: json.items.map(readRepository).filter((found): found is Repository => found !== null),
    more: typeof json.total_count === "number" && json.total_count > json.items.length,
  };
}

interface Modders {
  verified: Set<string>;
  /** Users, and user/repository for one mod */
  banned: Set<string>;
}

const lowerCased = (list: unknown[]): Set<string> =>
  new Set(list.filter((name): name is string => typeof name === "string").map((name) => name.toLowerCase()));

/** Whether the list has the repository's owner, or the repository itself as owner/repository */
const isBanned = (banned: Set<string>, { owner, repo }: { owner: string; repo: string }): boolean =>
  banned.has(owner.toLowerCase()) || banned.has(`${owner}/${repo}`.toLowerCase());

/** Without the lists of the banned there is no list of mods: better none than one with mods Mod Helper has taken out */
async function modders(fetch: Fetch): Promise<Modders> {
  const answer = await get(fetch, MODDERS_URL);
  const json = ok(answer) ? parse(answer.text) : null;
  if (!json || !Array.isArray(json.banned) || !Array.isArray(json.bannedMods)) throw new BossModsError("Unavailable");
  return {
    verified: lowerCased(Array.isArray(json.verified) ? json.verified : []),
    banned: lowerCased([...json.banned, ...json.bannedMods]),
  };
}

const rawUrl = ({ owner, repo, branch }: Repository, path: string): string =>
  `${RAW}${owner}/${repo}/${[...branch.split("/"), ...path.split("/")].map(encodeURIComponent).join("/")}`;

/** The mod in the repository, null when there is no valid one, or "unread" when GitHub didn't answer */
async function readMod(fetch: Fetch, found: Repository, verified: boolean): Promise<BossMod | null | "unread"> {
  for (const file of DATA_FILES) {
    let answer: Answer;
    try {
      answer = await get(fetch, rawUrl(found, file));
    } catch {
      return "unread";
    }
    if (answer.status === 404) continue;
    if (!ok(answer)) return "unread";

    const data = readModHelperData(answer.text);
    if (!data) return null;
    // A fork has the original's file until its maker changes it, so it only counts when the file names the fork, as in
    // Mod Helper
    const itsOwn =
      data.repoOwner.toLowerCase() === found.owner.toLowerCase() && data.repoName.toLowerCase() === found.repo.toLowerCase();
    if (found.fork && !itsOwn) return null;
    return {
      owner: found.owner,
      repo: found.repo,
      name: data.name || found.repo,
      author: data.author || found.owner,
      description: data.description,
      version: data.version,
      worksOn: data.worksOn,
      icon: rawUrl(found, data.icon),
      stars: found.stars,
      updated: found.updated,
      verified,
    };
  }
  return null;
}

/**
 * Every boss mod on GitHub, the last updated first, without the ones Mod Helper or `banned` bans; throws a BossModsError
 * when there is no list to show
 */
export async function fetchBossMods(fetch: Fetch, now = Date.now(), banned: readonly string[] = BANNED): Promise<BossModList> {
  let found: Awaited<ReturnType<typeof search>>;
  let lists: Modders;
  try {
    [found, lists] = await Promise.all([search(fetch, now), modders(fetch)]);
  } catch (error) {
    throw error instanceof BossModsError ? error : new BossModsError("Unavailable");
  }

  const ours = lowerCased([...banned]);
  const allowed = found.repositories.filter((repository) => !isBanned(lists.banned, repository) && !isBanned(ours, repository));
  const read: (BossMod | null | "unread")[] = [];
  let next = 0;
  const worker = async (): Promise<void> => {
    while (next < allowed.length) {
      const at = next++;
      try {
        read[at] = await readMod(fetch, allowed[at], lists.verified.has(allowed[at].owner.toLowerCase()));
      } catch {
        // Whatever is wrong with one repository, the others are still shown
        read[at] = null;
      }
    }
  };
  await Promise.all(Array.from({ length: AT_ONCE }, worker));

  const mods = read.filter((mod): mod is BossMod => mod !== null && mod !== "unread");
  const unread = read.filter((mod) => mod === "unread").length;
  if (mods.length === 0 && unread > 0) throw new BossModsError("Unavailable");
  return { mods: mods.sort((a, b) => b.updated - a.updated), unread, more: found.more };
}

/** Where the browser keeps the list between visits, and for how long, in ms */
export const CACHE_KEY = "cbc-boss-mods";
export const CACHE_TIME = 15 * 60 * 1000;

function isBossMod(value: unknown): value is BossMod {
  if (typeof value !== "object" || value === null) return false;
  const mod = value as Record<string, unknown>;
  const texts = ["name", "author", "description", "version", "worksOn"];
  return (
    isOwner(mod.owner) && isRepo(mod.repo) && typeof mod.icon === "string" && mod.icon.startsWith(RAW)
    && texts.every((key) => typeof mod[key] === "string" && cleanText(mod[key], 400) === mod[key])
    && Number.isFinite(mod.stars) && Number.isFinite(mod.updated) && typeof mod.verified === "boolean"
  );
}

/** The kept list, or null when there is none, it is too old, or it isn't one this version wrote */
export function cachedBossMods(now = Date.now(), banned: readonly string[] = BANNED): BossModList | null {
  let json: Record<string, unknown> | null;
  try {
    json = parse(localStorage.getItem(CACHE_KEY) ?? "");
  } catch {
    // Storage turned off
    return null;
  }
  if (!json || typeof json.at !== "number" || json.at > now || now - json.at > CACHE_TIME) return null;
  if (!Array.isArray(json.mods) || !json.mods.every(isBossMod) || typeof json.more !== "boolean") return null;
  // Banned since the list was kept
  const ours = lowerCased([...banned]);
  return { mods: json.mods.filter((mod) => !isBanned(ours, mod)), unread: 0, more: json.more };
}

/** Only a list with everything in it is kept, and not an empty one: a mod maker who just added the topic looks again */
function keep(list: BossModList, now: number): void {
  if (list.mods.length === 0 || list.unread > 0) return;
  try {
    localStorage.setItem(CACHE_KEY, JSON.stringify({ at: now, mods: list.mods, more: list.more }));
  } catch {
    // Private browsing or storage turned off: the next visit asks GitHub again
  }
}

/** The list the page shows: the kept one, or a new one from GitHub */
export async function loadBossMods(): Promise<BossModList> {
  const now = Date.now();
  const kept = cachedBossMods(now);
  if (kept) return kept;
  const list = await fetchBossMods((url, init) => fetch(url, init), now);
  keep(list, now);
  return list;
}
