// What every page of the site shares: the fonts, the game version in the footer and the menu's What's new.
// The fonts are part of the site, so they load nothing from other servers (only the visit counter in the HTML does).
// The site is in English: Latin is enough.
import "@fontsource/luckiest-guy/latin-400.css";
import "@fontsource/nunito/latin-400.css";
import "@fontsource/nunito/latin-700.css";
import "@fontsource/nunito/latin-800.css";
import { GAME } from "./data/types";
import { setUpKonami } from "./fun/konami";
import { keepsSetup } from "./code/link";
import { focusWithoutScroll, scrollToElement } from "./dom";
import { setUpWhatsNew } from "./news/whatsNew";

setUpKonami();

// A link to a part of the page (the menu's #codes) would replace the #code=… or #a=…&b=… the address holds, so the
// address would no longer point at the setup shown. Such links scroll there and leave the address as it is (#113).
document.addEventListener("click", (event) => {
  const link = event.target instanceof Element ? event.target.closest<HTMLAnchorElement>('a[href^="#"]') : null;
  if (!link || event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey) return;
  if (!keepsSetup(location.hash)) return;
  const target = document.getElementById(decodeURIComponent(link.hash.slice(1)));
  if (!target) return;
  event.preventDefault();
  scrollToElement(target);
  // Where the keyboard goes next, as following the link would have done
  focusWithoutScroll(target);
});

// The menu follows the scroll, and on a tablet it wraps to two rows: a link within the page must land below it, so
// the space style.css keeps free at the top follows the menu's height
const header = document.querySelector<HTMLElement>("header.top");
if (header && typeof ResizeObserver !== "undefined") {
  new ResizeObserver(() => document.documentElement.style.setProperty("--header-height", `${header.offsetHeight}px`)).observe(header);
}

const version = document.getElementById("game-version");
if (version) version.textContent = `Boss data from BTD6 ${GAME.gameVersion}`;

// What's new in the newest versions of the mod, from CHANGELOG.md (#264)
const news = document.getElementById("whats-new");
if (news instanceof HTMLButtonElement) setUpWhatsNew(news);
