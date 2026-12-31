// The Boss mods page (#509): a card for each boss mod on GitHub, with a search and an order once there are two. Names and
// descriptions are written by others: h() puts them in as text, and every link goes to the repository GitHub named.

import { englishDate } from "@cbc/share-code";
import { NO_AUTOFILL, announce, focusWithoutScroll, h } from "../dom";
import { BossModsError, MAX_MODS, TOPIC, loadBossMods, type BossMod, type BossModList } from "./load";

/** How long after the last letter screen readers hear the count, in ms */
export const COUNT_DELAY = 600;

export const TOPIC_PAGE = `https://github.com/topics/${TOPIC}`;

export const TEXTS = {
  loading: "Loading the boss mods…",
  none: "There are no boss mods here yet.",
  noMatch: "No boss mods match your search.",
  unavailable: "GitHub didn't answer, so the boss mods can't be shown right now.",
} as const;

const plural = (count: number, one: string, many = `${one}s`): string => `${count} ${count === 1 ? one : many}`;

export type BossModSort = "updated" | "stars";

export function sortBossMods(mods: readonly BossMod[], sort: BossModSort): BossMod[] {
  return [...mods].sort((a, b) => (sort === "stars" ? b.stars - a.stars : 0) || b.updated - a.updated);
}

/** Whether every word of the search is in the mod's name, its maker's or the repository's */
export function matchesBossMod(mod: BossMod, search: string): boolean {
  const text = `${mod.name} ${mod.author} ${mod.owner}/${mod.repo}`.toLowerCase();
  return search.toLowerCase().split(/\s+/).every((word) => text.includes(word));
}

/** Why there is no list, and when to try again if GitHub said so */
export function errorText(error: unknown, now = Date.now()): string {
  if (!(error instanceof BossModsError) || error.problem !== "Limit") return `${TEXTS.unavailable} Try again later.`;
  const minutes = error.retryAt === null ? null : Math.max(1, Math.ceil((error.retryAt - now) / 60_000));
  // GitHub's limits last an hour at most: a longer wait is this computer's clock being wrong
  const when = minutes === null || minutes > 60 ? "in a few minutes" : `in ${plural(minutes, "minute")}`;
  return `GitHub only answers a few searches a minute, and the limit for your network is reached. Try again ${when}.`;
}

/** The mod's icon, or its first letter where there is none. The name is next to it, so it says nothing by itself. */
function renderIcon(mod: BossMod): HTMLElement {
  const picture = h("img", {
    class: "boss-mod-icon",
    src: mod.icon,
    alt: "",
    width: "80",
    height: "80",
    loading: "lazy",
    decoding: "async",
    referrerpolicy: "no-referrer",
  });
  picture.addEventListener("error", () => {
    picture.replaceWith(h("span", { class: "boss-mod-icon none", "aria-hidden": "true" }, [...mod.name][0].toUpperCase()));
  });
  return picture;
}

export function renderBossMod(mod: BossMod): HTMLElement {
  const repository = `https://github.com/${mod.owner}/${mod.repo}`;
  const facts = [
    `Version ${mod.version}`,
    mod.worksOn && `made for BTD6 ${mod.worksOn}`,
    plural(mod.stars, "star"),
    `updated ${englishDate(mod.updated)}`,
  ];
  return h(
    "article",
    { class: "boss-mod" },
    renderIcon(mod),
    h(
      "div",
      { class: "boss-mod-body" },
      h("h2", { class: "boss-mod-name" }, mod.name),
      h(
        "p",
        { class: "boss-mod-author" },
        `by ${mod.author}`,
        mod.verified && h("span", { class: "boss-mod-verified" }, "Verified by Mod Helper"),
      ),
      mod.description && h("p", { class: "boss-mod-description" }, mod.description),
      h("p", { class: "boss-mod-facts" }, facts.filter((fact) => fact).join(" · ")),
      h(
        "div",
        { class: "actions boss-mod-actions" },
        // GitHub shows every release when there is no latest one
        h("a", { class: "button small", href: `${repository}/releases/latest`, "aria-label": `Download ${mod.name}` }, "Download"),
        h("a", { class: "button small blue", href: repository, "aria-label": `GitHub page of ${mod.name}` }, "GitHub page"),
      ),
    ),
  );
}

/** What the list leaves out, or null when it is whole */
function missingText({ unread, more }: BossModList): string | null {
  const parts = [
    unread > 0 && `GitHub didn't answer for ${plural(unread, "mod")}, so ${unread === 1 ? "it isn't" : "they aren't"} shown.`,
    more && `Only the ${MAX_MODS} last updated are shown.`,
  ].filter((part) => part);
  return parts.length ? parts.join(" ") : null;
}

/** Fills the page: loads the mods (tests give their own) and shows them, or says why it can't. Gives what stops it. */
export async function setUpBossMods(root: HTMLElement, load: () => Promise<BossModList> = loadBossMods): Promise<() => void> {
  let countTimer: ReturnType<typeof setTimeout> | undefined;

  async function start(again: boolean): Promise<void> {
    root.setAttribute("aria-busy", "true");
    const status = h("p", { class: "muted", role: "status" }, TEXTS.loading);
    root.replaceChildren(status);
    // The button that was pressed is gone: the keyboard goes to what took its place
    if (again) focusWithoutScroll(status);
    try {
      show(await load(), again);
    } catch (error) {
      const text = errorText(error);
      const retry = h("button", { type: "button", class: "button small" }, "Try again");
      retry.addEventListener("click", () => void start(true));
      root.replaceChildren(
        h("p", { class: "error" }, text),
        h("div", { class: "actions" }, retry, h("a", { class: "button small blue", href: TOPIC_PAGE }, `See ${TOPIC} on GitHub`)),
      );
      announce(text);
      if (again) retry.focus({ preventScroll: true });
    } finally {
      root.removeAttribute("aria-busy");
    }
  }

  function show(found: BossModList, again: boolean): void {
    const { mods } = found;
    const missing = missingText(found);
    const note = missing && h("p", { class: "warning" }, missing);
    if (mods.length === 0) {
      const none = h("p", { class: "muted" }, TEXTS.none);
      root.replaceChildren(none);
      announce(TEXTS.none);
      if (again) focusWithoutScroll(none);
      return;
    }

    const cards = new Map(mods.map((mod) => [mod, renderBossMod(mod)]));
    const list = h("div", { class: "boss-mods-list" });
    const count = h("p", { class: "past-events-count" });
    const empty = h("p", { class: "muted" }, TEXTS.noMatch);
    const search = h("input", {
      class: "past-events-search",
      type: "search",
      placeholder: "Search by name",
      "aria-label": "Search the boss mods",
      ...NO_AUTOFILL,
    });
    const order = h(
      "select",
      { class: "past-events-filter", "aria-label": "Sort" },
      h("option", { value: "updated" }, "Last updated first"),
      h("option", { value: "stars" }, "Most stars first"),
    );

    const update = (): void => {
      const shown = sortBossMods(mods, order.value === "stars" ? "stars" : "updated").filter((mod) => matchesBossMod(mod, search.value));
      list.replaceChildren(...shown.map((mod) => cards.get(mod)!));
      count.textContent = shown.length === mods.length ? plural(mods.length, "boss mod") : `${shown.length} of ${plural(mods.length, "boss mod")}`;
      empty.hidden = shown.length > 0;
      // Screen readers hear the count once the typing stops, not after every letter
      clearTimeout(countTimer);
      countTimer = setTimeout(() => announce(empty.hidden ? count.textContent ?? "" : TEXTS.noMatch), COUNT_DELAY);
    };
    search.addEventListener("input", update);
    order.addEventListener("change", update);

    root.replaceChildren();
    if (mods.length > 1) root.append(h("div", { class: "past-events-filters" }, search, order, count));
    if (note) root.append(note);
    root.append(list, empty);
    update();
    if (again) focusWithoutScroll(list);
  }

  await start(false);
  return () => clearTimeout(countTimer);
}
