// A tiny element builder. Text always goes in as text, never as HTML, so a code's name can't add markup.

type Child = Node | string | number | null | undefined | false;

export function h<K extends keyof HTMLElementTagNameMap>(
  tag: K,
  props: { class?: string; title?: string; [attribute: string]: string | undefined } = {},
  ...children: Child[]
): HTMLElementTagNameMap[K] {
  const element = document.createElement(tag);
  for (const [name, value] of Object.entries(props)) {
    if (value === undefined) continue;
    if (name === "class") element.className = value;
    else element.setAttribute(name, value);
  }
  for (const child of children) {
    if (child === null || child === undefined || child === false) continue;
    element.append(child instanceof Node ? child : String(child));
  }
  return element;
}

/**
 * Copies text to the clipboard. The Clipboard API only works on https and localhost, so on a plain http address (a
 * phone on the same Wi-Fi) the text is copied the old way, through a hidden text box.
 */
export async function copyText(text: string | Promise<string>): Promise<boolean> {
  if (typeof text !== "string") {
    // Text still being made: Safari only copies in the click itself, so the clipboard gets a ClipboardItem that waits
    // for it. Where that doesn't work, the text is copied once it is made.
    if (window.isSecureContext && navigator.clipboard?.write && typeof ClipboardItem !== "undefined") {
      try {
        const blob = text.then((made) => new Blob([made], { type: "text/plain" }));
        await navigator.clipboard.write([new ClipboardItem({ "text/plain": blob })]);
        return true;
      } catch {
        // Falls back below
      }
    }
    try {
      text = await text;
    } catch {
      return false;
    }
  }

  if (window.isSecureContext && navigator.clipboard) {
    try {
      await navigator.clipboard.writeText(text);
      return true;
    } catch {
      // Falls back below, e.g. when the browser didn't allow it
    }
  }

  const box = h("textarea", { readonly: "", "aria-hidden": "true", class: "copy-box" });
  box.value = text;
  // Selecting the text moves the keyboard to the box: it goes back to where it was, usually the Copy button
  const focused = document.activeElement;
  document.body.append(box);
  box.select();
  box.setSelectionRange(0, text.length);
  try {
    return document.execCommand("copy");
  } catch {
    return false;
  } finally {
    box.remove();
    if (focused instanceof HTMLElement && focused !== document.body && focused.isConnected) focused.focus({ preventScroll: true });
  }
}

/**
 * A box that scrolls sideways when what it holds (a table, a chart) is wider than the screen. While it scrolls, the
 * keyboard can reach it to scroll it with the arrow keys, and screen readers hear its name (WCAG 2.1.1); when it all
 * fits, it is a plain box and no extra stop for Tab.
 */
export function scrollBox(label: string, ...children: Child[]): HTMLDivElement {
  const box = h("div", { class: "table-scroll" }, ...children);
  scrollBoxLabels.set(box, label);
  if (!scrollBoxes) {
    markScrolling(box, true);
    return box;
  }
  // The box's own size changes with the screen, the table's when rows are shown or hidden
  for (const target of [box, ...box.children]) {
    boxOf.set(target, box);
    scrollBoxes.observe(target);
  }
  return box;
}

const scrollBoxLabels = new WeakMap<Element, string>();
const boxOf = new WeakMap<Element, HTMLElement>();

function markScrolling(box: HTMLElement, scrolls: boolean): void {
  if (scrolls === box.hasAttribute("tabindex")) return;
  if (scrolls) {
    box.setAttribute("tabindex", "0");
    box.setAttribute("role", "region");
    box.setAttribute("aria-label", scrollBoxLabels.get(box) ?? "");
  } else {
    box.removeAttribute("tabindex");
    box.removeAttribute("role");
    box.removeAttribute("aria-label");
  }
}

/**
 * One observer for every scroll box, made when this file loads, like the skull bars' in render.ts. A box taken off
 * the page reports a size of nothing, and is then let go.
 */
const scrollBoxes =
  typeof ResizeObserver === "undefined"
    ? null
    : new ResizeObserver((entries) => {
        for (const { target } of entries) {
          const box = boxOf.get(target);
          if (!box) continue;
          if (!box.isConnected) scrollBoxes?.unobserve(target);
          else markScrolling(box, box.scrollWidth > box.clientWidth + 1);
        }
      });

/** Whether the visitor asked for less motion: then scrolling jumps, as style.css does for links (#173) */
export const prefersReducedMotion = (): boolean => window.matchMedia?.("(prefers-reduced-motion: reduce)").matches ?? false;

/** Scrolls an element into view, smoothly unless the visitor asked for less motion */
export function scrollToElement(element: Element): void {
  element.scrollIntoView({ behavior: prefersReducedMotion() ? "auto" : "smooth" });
}

/** Moves the keyboard to an element, also one that isn't focusable by itself, without scrolling again */
export function focusWithoutScroll(element: HTMLElement): void {
  if (!element.hasAttribute("tabindex")) element.setAttribute("tabindex", "-1");
  element.focus({ preventScroll: true });
}

/** The page's one live region: what it says, screen readers read out without moving the focus */
let liveRegion: HTMLElement | null = null;

/** Tells screen readers something that changed on the page, e.g. that copying worked (#113) */
export function announce(message: string): void {
  if (!liveRegion || !liveRegion.isConnected) {
    liveRegion = h("p", { class: "sr-only", role: "status", "aria-live": "polite" });
    document.body.append(liveRegion);
  }
  // Emptied first, so the same message twice in a row is read out again
  liveRegion.textContent = "";
  const region = liveRegion;
  setTimeout(() => (region.textContent = message), 50);
}

/**
 * Keeps password managers out of the website's fields: the Studio's "Challenge name" looks like a name to them, and
 * they offered to fill in the player's own (Dashlane reads data-form-type, 1Password, LastPass and Bitwarden their own
 * markers)
 */
export const NO_AUTOFILL = {
  autocomplete: "off",
  "data-form-type": "other",
  "data-1p-ignore": "true",
  "data-lpignore": "true",
  "data-bwignore": "true",
} as const;

/** How long a button says whether copying worked */
export const FEEDBACK_TIME = 1500;

/**
 * Each button's own label, its aria-label if it has one, and the timer that puts them back, so clicks close together
 * can't leave it on "Copied!"
 */
const feedback = new WeakMap<HTMLButtonElement, { label: string; ariaLabel: string | null; timer?: ReturnType<typeof setTimeout> }>();

/**
 * Copies text, briefly says on the button whether it worked, and tells screen readers too. Text that is still being
 * made can be a promise: the copy still starts in the click.
 */
export async function copyWithFeedback(button: HTMLButtonElement, text: string | Promise<string>, done = "Copied!"): Promise<void> {
  let state = feedback.get(button);
  if (!state) {
    state = { label: button.textContent ?? "", ariaLabel: button.getAttribute("aria-label") };
    feedback.set(button, state);
  }
  const message = (await copyText(text)) ? done : "Copy failed";
  button.textContent = message;
  // The name a screen reader gives the button must hold what it shows (WCAG 2.5.3), so a longer aria-label like "Copy
  // event link: Lych 31" steps aside while it says "Link copied!"
  button.removeAttribute("aria-label");
  announce(message);
  clearTimeout(state.timer);
  const { label, ariaLabel } = state;
  state.timer = setTimeout(() => {
    button.textContent = label;
    if (ariaLabel !== null) button.setAttribute("aria-label", ariaLabel);
  }, FEEDBACK_TIME);
}
