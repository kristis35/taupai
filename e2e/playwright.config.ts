import { defineConfig, devices } from "@playwright/test";

/**
 * Kritinių vartotojo scenarijų E2E testai (REL-05) prieš tikrą API, tikrą PostgreSQL ir netikrą Claude API.
 * Paleidžia viską pats (webServer): netikrą Claude API, API (švari DB) ir sukurtą frontend'ą (`next start`).
 * Jau veikiančius serverius naudoja pakartotinai, jei ne CI (`reuseExistingServer`).
 *   npm run build -w frontend && npm run e2e
 */
export default defineConfig({
  testDir: "./tests",
  timeout: 90_000,
  expect: { timeout: 15_000 },
  fullyParallel: false,
  workers: 1,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? [["github"], ["html", { open: "never" }]] : [["list"]],
  use: {
    baseURL: "http://localhost:3000",
    locale: "lt-LT",
    timezoneId: "Europe/Vilnius",
    screenshot: "only-on-failure",
    trace: "off",
  },
  projects: [{ name: "chromium", use: { ...devices["Desktop Chrome"] } }],
  webServer: [
    {
      command: "node mock-anthropic.mjs",
      url: "http://127.0.0.1:4010/health",
      reuseExistingServer: !process.env.CI,
    },
    {
      command: "sh scripts/start-api.sh",
      url: "http://localhost:5109/health/ready",
      timeout: 180_000,
      reuseExistingServer: !process.env.CI,
      stdout: "ignore",
    },
    {
      command: "npm run start -w frontend",
      cwd: "..",
      url: "http://localhost:3000/login",
      timeout: 60_000,
      reuseExistingServer: !process.env.CI,
    },
  ],
});
