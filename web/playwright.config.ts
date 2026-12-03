import { defineConfig } from "@playwright/test";

// End-to-end tests of the built website in a real browser (Chromium): what the Vitest unit tests in test/ can't see,
// such as layout, CSS, focus and accessibility. They run against `vite preview` of a fresh build, with
// boss-events.json built from data/boss-events/ as the Pages workflow does, and never reach an outside host
// (see e2e/fixtures.ts).
const PORT = 4173;

export default defineConfig({
  testDir: "e2e",
  // Each test opens its own pages; the preview server is shared and serves static files only
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? [["github"], ["html", { open: "never" }]] : [["list"]],
  use: {
    baseURL: `http://127.0.0.1:${PORT}/`,
    trace: "retain-on-failure",
  },
  projects: [
    { name: "desktop", use: { browserName: "chromium", viewport: { width: 1280, height: 800 } } },
    // Only the axe scans run twice; the other files pick the viewport they test themselves
    {
      name: "mobile",
      testMatch: "a11y.spec.ts",
      use: { browserName: "chromium", viewport: { width: 375, height: 812 }, isMobile: true, hasTouch: true, deviceScaleFactor: 2 },
    },
  ],
  webServer: {
    command: `npm run boss-events && npm run build && npx vite preview --host 127.0.0.1 --port ${PORT} --strictPort`,
    url: `http://127.0.0.1:${PORT}/`,
    // Always a fresh build, never an old preview left running
    reuseExistingServer: false,
    timeout: 180_000,
  },
});
