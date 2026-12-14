import { expect, test, type Page } from "@playwright/test";

import { PASSWORD, logout, register, uniqueEmail } from "./helpers";

/**
 * NEXT-02 / NEXT-03 / NEXT-05: šeimos nariai su skirtingomis teisėmis, TV ir prenumeratų analizė, sutaupymų analitika.
 * (NEXT-01 mokėjimas ir NEXT-04 kainų šaltiniai – customer-journey.spec.ts, nes reikia administratoriaus.)
 */
test.describe.configure({ mode: "serial" });

/** `provider` – katalogo teikėjas; `other` – laisvu tekstu įvedamas teikėjas. */
async function addSubscription(page: Page, who: { provider: string } | { other: string }, plan: string, price: string) {
  await page.goto("/contracts/new");
  await page.getByLabel("Paslauga").selectOption("Subscription");
  if ("provider" in who) {
    await page.getByLabel("Teikėjas").selectOption({ label: who.provider });
  } else {
    await page.getByLabel("Teikėjas").selectOption({ label: "Kitas teikėjas…" });
    await page.getByLabel("Teikėjo pavadinimas").fill(who.other);
  }
  await page.getByLabel("Planas").fill(plan);
  await page.getByLabel("Kaina per mėnesį, €").fill(price);
  await page.getByLabel("Rūšis").selectOption("VideoStreaming");
  await page.getByRole("button", { name: "Pridėti sutartį" }).click();
  await expect(page).toHaveURL(/\/contracts\/[0-9a-f-]{36}$/);
}

test("prenumeratos, sutaupymai ir šeimos narys tik peržiūrai", async ({ page }) => {
  const ownerEmail = uniqueEmail("seima");
  const viewerEmail = uniqueEmail("vaikas");

  await register(page, ownerEmail, "Jonas Jonaitis");

  // NEXT-03: dvi persidengiančios filmų prenumeratos, viena nenaudojama
  await addSubscription(page, { provider: "Netflix" }, "Premium", "13.99");
  await addSubscription(page, { other: "Go3" }, "Filmai", "9.99");

  await page.goto("/subscriptions");
  await expect(page.getByRole("heading", { name: "TV ir prenumeratos" })).toBeVisible();
  await expect(page.getByText("Persidengia").first()).toBeVisible();
  await page.getByLabel("Naudojimas: Go3").selectOption("Never");
  await expect(page.getByText("Nenaudojama").first()).toBeVisible();
  await page.screenshot({ path: "test-results/next-03-subscriptions.png", fullPage: true });

  page.once("dialog", (d) => void d.accept("Nebežiūrime"));
  await page.getByRole("listitem").filter({ hasText: "Go3" }).getByRole("button", { name: "Atsisakiau" }).click();
  await expect(page.getByText("Atsisakytos paslaugos")).toBeVisible();
  await expect(page.getByText(/Nebežiūrime/)).toBeVisible();

  // NEXT-05: sutaupymai ir ataskaitos
  await page.goto("/analytics");
  await expect(page.getByText("Sutaupoma per metus")).toBeVisible();
  await expect(page.getByText("Go3").first()).toBeVisible();
  await page.screenshot({ path: "test-results/next-05-analytics.png", fullPage: true });
  await page.goto("/reports/current");
  await expect(page.getByText("Išlaidos per mėnesį")).toBeVisible();
  await page.screenshot({ path: "test-results/next-05-report.png", fullPage: true });

  // NEXT-02: kvietimas tik peržiūrai
  await page.goto("/settings");
  await page.getByLabel("Pakviesti el. paštu").fill(viewerEmail);
  await page.getByLabel("Vaidmuo", { exact: true }).selectOption("Viewer");
  await page.getByRole("button", { name: "Pakviesti" }).click();
  const link = (await page.getByTestId("invite-link").textContent())!.trim();
  await expect(page.getByText(viewerEmail, { exact: true })).toBeVisible();
  await page.screenshot({ path: "test-results/next-02-members.png", fullPage: true });
  await logout(page);

  await page.goto(link.replace(/^https?:\/\/[^/]+/, ""));
  await expect(page.getByText(/kviečia jus prisijungti/)).toBeVisible();
  await page.getByLabel("Vardas ir pavardė").fill("Rūta Jonaitytė");
  await page.getByLabel("Slaptažodis").fill(PASSWORD);
  await page.getByRole("checkbox").check();
  await page.getByRole("button", { name: "Sukurti paskyrą ir prisijungti" }).click();
  await expect(page).toHaveURL(/\/dashboard/);
  await expect(page.getByText(/tik peržiūros/)).toBeVisible();

  // Mato bendrus duomenis, bet negali keisti
  await page.goto("/subscriptions");
  await expect(page.getByRole("link", { name: "Netflix Premium" })).toBeVisible();
  await expect(page.getByRole("button", { name: "Atsisakiau" })).toHaveCount(0);
  await expect(page.getByLabel("Naudojimas: Netflix")).toBeDisabled();
  await page.screenshot({ path: "test-results/next-02-viewer.png", fullPage: true });
});
