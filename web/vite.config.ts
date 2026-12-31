import { readFileSync } from "node:fs";
import { configDefaults, defineConfig } from "vitest/config";

export default defineConfig({
  // Relative paths, so the built site works from any folder, e.g. GitHub Pages under /CustomBossChallenge/
  base: "./",
  // What's new (#264): the mod's CHANGELOG.md, read when the site is built, as the text __CHANGELOG__. Read here
  // rather than imported, so the dev server serves nothing outside web/.
  define: { __CHANGELOG__: JSON.stringify(readFileSync(new URL("../CHANGELOG.md", import.meta.url), "utf8")) },
  server: { port: 5173, strictPort: true },
  // The main page, the one that compares two setups, the one that makes them (#12), the past boss events (#213), their
  // stats (#265) and the boss mods (#509)
  build: {
    rollupOptions: {
      input: { main: "index.html", compare: "compare.html", studio: "studio.html", pastEvents: "past-events.html", stats: "stats.html", bossMods: "boss-mods.html" },
    },
  },
  // CSS on, so a test can read style.css as text. Not the copy of web/ that mutation testing (#268) runs in, nor the
  // Playwright tests in e2e/ (npm run e2e).
  test: { environment: "node", css: true, exclude: [...configDefaults.exclude, ".stryker-tmp/**", "e2e/**"] },
});
