// @vitest-environment happy-dom
// The Boss mods page (#509): which repositories become a mod, what their ModHelperData says, and what the page shows when
// GitHub doesn't answer. Everything a repository holds is written by others.

import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { h } from "../src/dom";
import {
  BossModsError,
  CACHE_KEY,
  CACHE_TIME,
  MODDERS_URL,
  REQUEST_TIME,
  SEARCH_URL,
  cachedBossMods,
  fetchBossMods,
  loadBossMods,
  type BossMod,
  type BossModList,
} from "../src/bossMods/load";
import { BANNED } from "../src/bossMods/banned";
import { cleanText, readModHelperData } from "../src/bossMods/modHelperData";
import { TEXTS, errorText, matchesBossMod, setUpBossMods, sortBossMods } from "../src/bossMods/page";

const NOW = Date.parse("2026-12-31T12:00:00Z");

/** The file of a real boss mod, as it was on 2026-12-31: the description is on the line after its = */
const GILDEBLOON = `namespace GildebloonMod;

public static class ModHelperData
{
    public const string WorksOnVersion = "58.2";
    public const string Version = "0.2.0";
    public const string Name = "Gildebloon";

    public const string Description =
        "Gildebloon, a golden vault boss that takes your cash, for Custom Boss Challenge. Needs Custom Boss Challenge.";

    public const string RepoOwner = "pedersebastian";
    public const string RepoName = "Gildebloon";
}
`;

const cs = (fields: Record<string, string>): string =>
  `public static class ModHelperData\n{\n${Object.entries(fields).map(([key, value]) => `    public const string ${key} = ${value};`).join("\n")}\n}\n`;

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  localStorage.clear();
  document.body.replaceChildren();
});

describe("ModHelperData", () => {
  it.each([["\n"], ["\r\n"]])("reads a real mod's file (line break %j)", (lineBreak) => {
    expect(readModHelperData(GILDEBLOON.replaceAll("\n", lineBreak))).toEqual({
      name: "Gildebloon",
      description: "Gildebloon, a golden vault boss that takes your cash, for Custom Boss Challenge. Needs Custom Boss Challenge.",
      author: "",
      version: "0.2.0",
      worksOn: "58.2",
      icon: "Icon.png",
      repoOwner: "pedersebastian",
      repoName: "Gildebloon",
    });
  });

  it("joins texts, and reads escapes, verbatim and raw texts", () => {
    const read = (value: string) => readModHelperData(cs({ Version: '"1.0"', Description: value }))?.description;
    expect(read('"One, " +\n        "two" + "."')).toBe("One, two.");
    expect(read('"Say \\"hi\\"\\nC:\\\\ \\u00e6\\x41"')).toBe('Say "hi" C:\\ æA');
    expect(read('@"C:\\new ""boss"""')).toBe('C:\\new "boss"');
    expect(read('"""\n        First line\n        and "second"\n        """')).toBe('First line and "second"');
    expect(read('"https://example.com // not a comment"')).toBe("https://example.com // not a comment");
  });

  it("doesn't take one name for another, nor what is commented out", () => {
    const read = readModHelperData(
      `// Version = "9.0"\n/* Name = "Old" */\n${cs({ WorksOnVersion: '"58.2"', RepoName: '"Repo"', Version: '"1.0"' })}`,
    );
    expect(read).toMatchObject({ version: "1.0", worksOn: "58.2", name: "", repoName: "Repo" });
  });

  it("reads JSON, and only its texts", () => {
    expect(readModHelperData('\ufeff{ "Version": "2.1.0", "Name": "Json Boss", "Description": 5, "Author": { "a": 1 } }')).toMatchObject({
      version: "2.1.0",
      name: "Json Boss",
      description: "",
      author: "",
    });
  });

  it.each([
    ["nothing", ""],
    ["a page", "<!doctype html><p>Not found</p>"],
    ["no version", cs({ Name: '"Boss"' })],
    ["a version without a number", cs({ Version: '"soon"' })],
    ["a version that isn't a text", '{ "Version": 1 }'],
    ["broken JSON", '{ "Version": "1.0"'],
    ["a list", "[]"],
    ["a text that never ends", 'Version = "'],
  ])("refuses %s", (_, file) => expect(readModHelperData(file)).toBeNull());

  it("keeps the icon inside the repository", () => {
    const icon = (path: string) => readModHelperData(cs({ Version: '"1"', Icon: `"${path}"` }))?.icon;
    expect(icon("Images/Boss.png")).toBe("Images/Boss.png");
    for (const path of ["../../../other/repo/main/Icon.png", "/Icon.png", "https://example.com/Icon.png", "Icon.svg", "a\\\\b.png", "\\ud800.png"]) {
      expect(icon(path), path).toBe("Icon.png");
    }
  });

  it("makes one line of a text, without characters that hide or turn it, and cuts it", () => {
    expect(cleanText("  A\r\n\tB\0C  ", 50)).toBe("A B C");
    expect(cleanText("Boss\u202egnp.exe\u200b\ufeff", 50)).toBe("Bossgnp.exe");
    expect(cleanText("👑".repeat(10), 5)).toBe(`${"👑".repeat(4)}…`);
    expect(cleanText("12345", 5)).toBe("12345");
  });
});

interface Repo {
  full: string;
  fork?: boolean;
  stars?: number;
  pushed?: string;
  branch?: string;
}

const repository = ({ full, fork = false, stars = 0, pushed = "2026-12-01T00:00:00Z", branch = "main" }: Repo) => {
  const [owner, name] = full.split("/");
  return { name, owner: { login: owner }, default_branch: branch, fork, stargazers_count: stars, pushed_at: pushed };
};

const MODDERS = JSON.stringify({ verified: ["Verified-Maker"], banned: ["BadMaker"], bannedMods: ["Maker/BadMod"] });
const found = (...repos: Repo[]) => JSON.stringify({ total_count: repos.length, incomplete_results: false, items: repos.map(repository) });

/** GitHub with these answers by address; what isn't there is 404. A number is that status, an Error no connection. */
function github(answers: Record<string, string | number | Error | Response>) {
  const asked: string[] = [];
  const all: typeof answers = { [MODDERS_URL]: MODDERS, ...answers };
  const fetch = async (url: string): Promise<Response> => {
    asked.push(url);
    const answer = all[url] ?? 404;
    if (answer instanceof Error) throw answer;
    if (answer instanceof Response) return answer;
    return typeof answer === "number" ? new Response("", { status: answer }) : new Response(answer);
  };
  return { fetch, asked };
}

const raw = (full: string, file = "ModHelperData.cs", branch = "main") => `https://raw.githubusercontent.com/${full}/${branch}/${file}`;
const names = (list: BossModList) => list.mods.map((mod) => mod.name);
const problem = async (list: Promise<unknown>): Promise<BossModsError> => {
  const error = await list.then(() => null, (thrown: unknown) => thrown);
  expect(error).toBeInstanceOf(BossModsError);
  return error as BossModsError;
};

describe("the mods on GitHub", () => {
  it("searches once, for the topic and with forks", async () => {
    const { fetch, asked } = github({ [SEARCH_URL]: found() });
    expect(await fetchBossMods(fetch, NOW)).toEqual({ mods: [], unread: 0, more: false });
    expect(asked.filter((url) => url.startsWith("https://api.github.com/"))).toEqual([SEARCH_URL]);
    expect(new URL(SEARCH_URL).searchParams.get("q")).toBe("topic:cbc-mod fork:true");
  });

  it("reads each file name and the default branch, the last updated first", async () => {
    const { fetch } = github({
      [SEARCH_URL]: found(
        { full: "a/One", pushed: "2026-01-01T00:00:00Z", stars: 3 },
        { full: "b/Two", pushed: "2026-03-01T00:00:00Z", branch: "dev/next #1" },
        { full: "Verified-maker/Three", pushed: "2026-02-01T00:00:00Z" },
      ),
      [raw("a/One")]: GILDEBLOON,
      [raw("b/Two", "ModHelperData.json", "dev/next%20%231")]: '{"Version":"1.0","Icon":"My icons/Boss.png"}',
      [raw("Verified-maker/Three", "ModHelperData.txt")]: cs({ Version: '"3.0"', Name: '"Third"', Author: '"Someone"' }),
    });
    const { mods } = await fetchBossMods(fetch, NOW);
    expect(mods.map(({ name, author, verified }) => [name, author, verified])).toEqual([
      ["Two", "b", false],
      ["Third", "Someone", true],
      ["Gildebloon", "a", false],
    ]);
    expect(mods[0].icon).toBe("https://raw.githubusercontent.com/b/Two/dev/next%20%231/My%20icons/Boss.png");
    // The file says pedersebastian/Gildebloon, but the links go to where it was found
    expect(mods[2]).toMatchObject({ owner: "a", repo: "One", stars: 3, updated: Date.parse("2026-01-01") });
  });

  it("leaves out the banned, in any case, without asking for their files", async () => {
    const { fetch, asked } = github({
      [SEARCH_URL]: found({ full: "badmaker/Boss" }, { full: "maker/badmod" }, { full: "maker/Good" }),
      [raw("badmaker/Boss")]: GILDEBLOON,
      [raw("maker/badmod")]: GILDEBLOON,
      [raw("maker/Good")]: cs({ Version: '"1"' }),
    });
    expect(names(await fetchBossMods(fetch, NOW))).toEqual(["Good"]);
    expect(asked.some((url) => /badm/i.test(url))).toBe(false);
  });

  it("leaves out what our own list bans: a user, or one mod of a user, in any case", async () => {
    const { fetch, asked } = github({
      [SEARCH_URL]: found({ full: "Someone/One" }, { full: "Someone/Two" }, { full: "maker/Bad.Mod" }, { full: "maker/Good" }, { full: "someone2/Fine" }),
      ...Object.fromEntries(["Someone/One", "Someone/Two", "maker/Bad.Mod", "maker/Good", "someone2/Fine"].map((full) => [raw(full), cs({ Version: '"1"' })])),
    });
    const list = await fetchBossMods(fetch, NOW, ["someone", "Maker/bad.mod"]);
    expect(names(list).sort()).toEqual(["Fine", "Good"]);
    expect(asked.some((url) => /Someone\/|Bad\.Mod/.test(url))).toBe(false);
  });

  it("has only GitHub users and user/repository in our own list", () => {
    for (const entry of BANNED) expect(entry).toMatch(/^[\w-]+(\/[\w.-]+)?$/);
  });

  it("takes a fork only when its file names the fork", async () => {
    const { fetch } = github({
      [SEARCH_URL]: found({ full: "copy/Gildebloon", fork: true }, { full: "PederSebastian/gildebloon", fork: true }),
      [raw("copy/Gildebloon")]: GILDEBLOON,
      [raw("PederSebastian/gildebloon")]: GILDEBLOON,
    });
    expect((await fetchBossMods(fetch, NOW)).mods.map((mod) => mod.owner)).toEqual(["PederSebastian"]);
  });

  it("leaves out repositories without a valid file, and answers that aren't a repository", async () => {
    const items = [
      ...[{ full: "a/NoFile" }, { full: "a/NoVersion" }, { full: "a/Good" }].map(repository),
      null,
      5,
      { ...repository({ full: "a/B" }), name: "../../evil" },
      { ...repository({ full: "a/B" }), name: ".." },
      { ...repository({ full: "a/B" }), owner: { login: "a/b?" } },
      { ...repository({ full: "a/B" }), owner: null },
    ];
    const { fetch } = github({
      [SEARCH_URL]: JSON.stringify({ total_count: 9, items }),
      [raw("a/NoVersion")]: cs({ Name: '"X"' }),
      [raw("a/Good")]: cs({ Version: '"1"' }),
    });
    const list = await fetchBossMods(fetch, NOW);
    expect(names(list)).toEqual(["Good"]);
    expect(list.unread).toBe(0);
  });

  it("shows the others when GitHub doesn't answer for some, and says how many", async () => {
    const { fetch } = github({
      [SEARCH_URL]: found({ full: "a/Down" }, { full: "a/Offline" }, { full: "a/Good" }),
      [raw("a/Down")]: 503,
      [raw("a/Offline")]: new TypeError("Failed to fetch"),
      [raw("a/Good")]: cs({ Version: '"1"' }),
    });
    const list = await fetchBossMods(fetch, NOW);
    expect(names(list)).toEqual(["Good"]);
    expect(list.unread).toBe(2);
  });

  it("shows the others when one repository can't be made into addresses", async () => {
    const { fetch } = github({
      [SEARCH_URL]: found({ full: "a/BadIcon" }, { full: "a/BadBranch", branch: "\ud800" }, { full: "a/Good" }),
      [raw("a/BadIcon", "ModHelperData.json")]: '{"Version":"1","Icon":"\\ud800.png"}',
      [raw("a/Good")]: cs({ Version: '"1"' }),
    });
    const { mods } = await fetchBossMods(fetch, NOW);
    expect(mods.map((mod) => [mod.name, mod.icon])).toEqual([
      ["BadIcon", raw("a/BadIcon", "Icon.png")],
      ["Good", raw("a/Good", "Icon.png")],
    ]);
  });

  it("reads many repositories, a few at a time, and says when there are more", async () => {
    const repos = Array.from({ length: 100 }, (_, i) => ({ full: `a/Boss${i}` }));
    const answers = Object.fromEntries(repos.map(({ full }) => [raw(full), cs({ Version: '"1"' })]));
    const { fetch } = github({ [SEARCH_URL]: JSON.stringify({ total_count: 120, items: repos.map(repository) }), ...answers });
    let running = 0;
    let most = 0;
    const list = await fetchBossMods(async (url) => {
      most = Math.max(most, ++running);
      await new Promise((resolve) => setTimeout(resolve, 0));
      running--;
      return fetch(url);
    }, NOW);
    expect(list.mods).toHaveLength(100);
    expect(list.more).toBe(true);
    expect(most).toBeLessThanOrEqual(6);
  });

  it.each([
    ["the search has no connection", { [SEARCH_URL]: new TypeError("Failed to fetch") }],
    ["the search fails", { [SEARCH_URL]: 500 }],
    ["the search isn't JSON", { [SEARCH_URL]: "<html>" }],
    ["the search has no list", { [SEARCH_URL]: "{}" }],
    ["GitHub gave the search up", { [SEARCH_URL]: '{"total_count":0,"incomplete_results":true,"items":[]}' }],
    ["the lists of the banned can't be read", { [SEARCH_URL]: found({ full: "a/B" }), [raw("a/B")]: GILDEBLOON, [MODDERS_URL]: 500 }],
    ["the lists of the banned are gone", { [SEARCH_URL]: found({ full: "a/B" }), [raw("a/B")]: GILDEBLOON, [MODDERS_URL]: "{}" }],
    ["no mod can be read", { [SEARCH_URL]: found({ full: "a/B" }), [raw("a/B")]: 500 }],
  ])("has no list when %s", async (_, answers) => {
    expect((await problem(fetchBossMods(github(answers as Record<string, string>).fetch, NOW))).problem).toBe("Unavailable");
  });

  it.each([
    [403, { "x-ratelimit-remaining": "0", "x-ratelimit-reset": String(NOW / 1000 + 40) }, NOW + 40_000],
    [429, { "retry-after": "90" }, NOW + 90_000],
    [403, { "x-ratelimit-remaining": "0", "x-ratelimit-reset": String(NOW / 1000 - 40) }, null],
    [403, {}, null],
  ])("says when GitHub's limit is reached (%i, %j)", async (status, headers, retryAt) => {
    const { fetch } = github({ [SEARCH_URL]: new Response("{}", { status, headers: headers as Record<string, string> }) });
    const error = await problem(fetchBossMods(fetch, NOW));
    expect([error.problem, error.retryAt]).toEqual(["Limit", retryAt]);
  });

  it("gives up on a request that hangs", async () => {
    vi.useFakeTimers();
    const hangs = (_: string, { signal }: { signal: AbortSignal }) =>
      new Promise<Response>((_resolve, reject) => signal.addEventListener("abort", () => reject(new Error("aborted"))));
    const error = problem(fetchBossMods(hangs, NOW));
    await vi.advanceTimersByTimeAsync(REQUEST_TIME);
    expect((await error).problem).toBe("Unavailable");
  });
});

const mod = (change: Partial<BossMod> = {}): BossMod => ({
  owner: "maker",
  repo: "Boss",
  name: "Boss",
  author: "maker",
  description: "",
  version: "1.0",
  worksOn: "",
  icon: raw("maker/Boss", "Icon.png"),
  stars: 0,
  updated: NOW,
  verified: false,
  ...change,
});

describe("the kept list", () => {
  const stub = (answers: Parameters<typeof github>[0]) => {
    const { fetch, asked } = github(answers);
    vi.stubGlobal("fetch", fetch);
    return asked;
  };
  const one = { [SEARCH_URL]: found({ full: "a/Good" }), [raw("a/Good")]: cs({ Version: '"1"' }) };

  it("is used for a while, then GitHub is asked again", async () => {
    const asked = stub(one);
    const first = await loadBossMods();
    const requests = asked.length;
    expect(await loadBossMods()).toEqual(first);
    expect(asked).toHaveLength(requests);
    const now = Date.now();
    expect(cachedBossMods(now + CACHE_TIME + 1000)).toBeNull();
    expect(cachedBossMods(now - 60_000)).toBeNull();
  });

  it("leaves out what was banned after it was kept", () => {
    const mods = [mod({ owner: "bad" }), mod({ repo: "BadMod" }), mod({ repo: "Good" })];
    localStorage.setItem(CACHE_KEY, JSON.stringify({ at: NOW, more: false, mods }));
    expect(cachedBossMods(NOW, ["Bad", "maker/badmod"])?.mods.map((kept) => kept.repo)).toEqual(["Good"]);
  });

  it("isn't kept when it is empty or a mod is missing from it", async () => {
    stub({ [SEARCH_URL]: found() });
    await loadBossMods();
    expect(localStorage.getItem(CACHE_KEY)).toBeNull();
    stub({ ...one, [SEARCH_URL]: found({ full: "a/Good" }, { full: "a/Down" }), [raw("a/Down")]: 500 });
    expect((await loadBossMods()).unread).toBe(1);
    expect(localStorage.getItem(CACHE_KEY)).toBeNull();
  });

  it.each([
    ["text", "not json"],
    ["no mods", JSON.stringify({ at: NOW, more: false })],
    ["another shape", JSON.stringify({ at: NOW, more: false, mods: [{ name: "Boss" }] })],
    ["an owner that changes the link", JSON.stringify({ at: NOW, more: false, mods: [mod({ owner: "x/../y" })] })],
    ["an icon from elsewhere", JSON.stringify({ at: NOW, more: false, mods: [mod({ icon: "https://example.com/a.png" })] })],
  ])("isn't used when it holds %s", (_, kept) => {
    localStorage.setItem(CACHE_KEY, kept);
    expect(cachedBossMods(NOW)).toBeNull();
  });

  it("does without storage", async () => {
    stub(one);
    const off = () => {
      throw new DOMException("off", "SecurityError");
    };
    vi.stubGlobal("localStorage", { getItem: off, setItem: off, clear: () => {} });
    expect(names(await loadBossMods())).toEqual(["Good"]);
  });
});

describe("the page", () => {
  const stops: (() => void)[] = [];
  beforeEach(() => void stops.splice(0));
  afterEach(() => stops.forEach((stop) => stop()));

  async function page(load: () => Promise<BossModList>) {
    const root = h("div");
    document.body.append(root);
    stops.push(await setUpBossMods(root, load));
    return root;
  }
  const show = (mods: BossMod[], rest: Partial<BossModList> = {}) => page(async () => ({ mods, unread: 0, more: false, ...rest }));
  const shown = (root: HTMLElement) => [...root.querySelectorAll(".boss-mod-name")].map((name) => name.textContent);

  it("shows a mod and links to its repository", async () => {
    const root = await show([mod({ name: "Big Boss", description: "Big.", worksOn: "58.2", stars: 1, verified: true })]);
    expect(root.querySelector(".boss-mod-facts")!.textContent).toBe("Version 1.0 · made for BTD6 58.2 · 1 star · updated 31 Dec 2026");
    expect(root.querySelector(".boss-mod-author")!.textContent).toContain("Verified by Mod Helper");
    expect([...root.querySelectorAll("a")].map((a) => [a.getAttribute("aria-label"), a.href])).toEqual([
      ["Download Big Boss", "https://github.com/maker/Boss/releases/latest"],
      ["GitHub page of Big Boss", "https://github.com/maker/Boss"],
    ]);
    // One mod needs no search
    expect(root.querySelector("input")).toBeNull();
    expect(root.hasAttribute("aria-busy")).toBe(false);
  });

  it("never says a mod isn't verified", async () => {
    expect((await show([mod()])).textContent!.toLowerCase()).not.toContain("verified");
  });

  it("shows HTML in a name, maker or description as text", async () => {
    const html = '<img src=x onerror="alert(1)"><script>alert(2)</script>';
    const { fetch } = github({
      [SEARCH_URL]: found({ full: "a/Html" }),
      [raw("a/Html", "ModHelperData.json")]: JSON.stringify({ Version: "1<b>", Name: html, Author: html.slice(0, 30), Description: html, WorksOnVersion: "5<i>" }),
    });
    const root = await page(() => fetchBossMods(fetch, NOW));
    expect(root.querySelector(".boss-mod-description")!.textContent).toBe(html);
    expect(root.querySelectorAll("script, b, i")).toHaveLength(0);
    expect([...root.querySelectorAll("img")].map((img) => img.getAttribute("src"))).toEqual([raw("a/Html", "Icon.png")]);
  });

  it("shows the first letter when the icon doesn't load", async () => {
    const root = await show([mod({ name: "👑 king" })]);
    root.querySelector("img")!.dispatchEvent(new Event("error"));
    expect(root.querySelector(".boss-mod-icon.none")!.textContent).toBe("👑");
  });

  it("searches and sorts", async () => {
    const root = await show([
      mod({ name: "New", updated: NOW, stars: 1 }),
      mod({ name: "Loved", updated: NOW - 5, stars: 9 }),
      mod({ name: "Old", updated: NOW - 9, stars: 1, author: "Someone Else" }),
    ]);
    const search = root.querySelector("input")!;
    const order = root.querySelector("select")!;
    const type = (text: string) => {
      search.value = text;
      search.dispatchEvent(new Event("input"));
    };
    expect(shown(root)).toEqual(["New", "Loved", "Old"]);
    order.value = "stars";
    order.dispatchEvent(new Event("change"));
    expect(shown(root)).toEqual(["Loved", "New", "Old"]);
    type(" ELSE  old");
    expect(shown(root)).toEqual(["Old"]);
    expect(root.querySelector(".past-events-count")!.textContent).toBe("1 of 3 boss mods");
    type("nothing");
    expect(shown(root)).toEqual([]);
    const empty = [...root.querySelectorAll("p")].find((p) => p.textContent === TEXTS.noMatch)!;
    expect(empty.hidden).toBe(false);
  });

  it("sorts and matches without changing the list", () => {
    const mods = [mod({ name: "A", stars: 1 }), mod({ name: "B", stars: 2 })];
    expect(sortBossMods(mods, "stars").map((m) => m.name)).toEqual(["B", "A"]);
    expect(mods.map((m) => m.name)).toEqual(["A", "B"]);
    expect(matchesBossMod(mods[0], "maker/boss")).toBe(true);
    expect(matchesBossMod(mods[0], "")).toBe(true);
  });

  it("says when there are no mods yet, when some are missing and when there are more", async () => {
    expect((await show([])).textContent).toBe(TEXTS.none);
    expect((await show([mod()], { unread: 1 })).querySelector(".warning")!.textContent).toBe("GitHub didn't answer for 1 mod, so it isn't shown.");
    expect((await show([mod()], { unread: 2, more: true })).querySelector(".warning")!.textContent).toBe(
      "GitHub didn't answer for 2 mods, so they aren't shown. Only the 100 last updated are shown.",
    );
  });

  it("says why there is no list, and tries again", async () => {
    let works = false;
    const root = await page(async () => {
      if (!works) throw new BossModsError("Limit");
      return { mods: [mod()], unread: 0, more: false };
    });
    const retry = () => root.querySelector("button")!;
    expect(root.querySelector(".error")!.textContent).toContain("Try again in a few minutes.");
    expect(root.querySelector("a")!.href).toBe("https://github.com/topics/cbc-mod");
    retry().click();
    await vi.waitFor(() => expect(document.activeElement).toBe(retry()));
    // Still a stop for Tab
    expect(retry().hasAttribute("tabindex")).toBe(false);
    works = true;
    retry().click();
    await vi.waitFor(() => expect(shown(root)).toEqual(["Boss"]));
    // The keyboard stays in the list, not at the top of the page
    expect(root.contains(document.activeElement)).toBe(true);
  });

  it("says how long GitHub's limit lasts", () => {
    const limit = (seconds: number) => errorText(new BossModsError("Limit", NOW + seconds * 1000), NOW);
    expect(limit(40)).toContain("Try again in 1 minute.");
    expect(limit(90)).toContain("Try again in 2 minutes.");
    // This computer's clock is hours off
    expect(limit(9 * 3600)).toContain("Try again in a few minutes.");
    expect(errorText(new BossModsError("Unavailable"), NOW)).toBe(`${TEXTS.unavailable} Try again later.`);
    expect(errorText(new Error("bug"), NOW)).toBe(`${TEXTS.unavailable} Try again later.`);
  });
});
