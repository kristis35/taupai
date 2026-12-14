import { expect, test } from "@playwright/test";

import { billPdf } from "./files";
import { ADMIN_EMAIL, enableMfa, login, logout, register, uniqueEmail } from "./helpers";

/**
 * REL-05 / REL-07: pilnas kliento kelias per naršyklę –
 * registracija → sąskaita → AI analizė → patikra → pasiūlymas → patvirtinimas → keitimas (administratorius) → rezultatas.
 */
test.describe.configure({ mode: "serial" });

test("registracija → sąskaita → analizė → pasiūlymas → patvirtinimas → keitimas", async ({ page }) => {
  const customerEmail = uniqueEmail("klientas");

  // 1. Registracija
  await register(page, customerEmail, "Ona Onaitė");

  // 2. Sutartis ir sąskaita
  await page.goto("/contracts/new");
  await page.getByLabel("Paslauga").selectOption("Mobile");
  await page.getByLabel("Teikėjas").selectOption({ label: "Telia" });
  await page.getByLabel("Planas").fill("Senas planas");
  await page.getByLabel("Kaina per mėnesį, €").fill("22");
  await page.getByRole("button", { name: "Pridėti sutartį" }).click();
  await expect(page).toHaveURL(/\/contracts\/[0-9a-f-]{36}$/);
  const contractUrl = page.url();

  await page
    .locator("#document-file")
    .setInputFiles({ name: "telia-saskaita.pdf", mimeType: "application/pdf", buffer: billPdf() });
  await page.getByRole("button", { name: "Įkelti" }).click();
  await expect(page.getByText("telia-saskaita.pdf")).toBeVisible();

  // 3. AI analizė (netikras Claude API) ir patikra
  await page.getByRole("button", { name: "Ištraukti duomenis" }).click();
  await page.getByRole("link", { name: "Tikrinti ir patvirtinti" }).click({ timeout: 45_000 });
  await expect(page).toHaveURL(/\/documents\/.+\/review/);
  await expect(page.getByLabel(/Mėnesio kaina/).first()).toHaveValue("29,99");
  await page.screenshot({ path: "test-results/journey-03-review.png", fullPage: true });
  await expect(page.getByRole("checkbox", { name: "Atnaujinti: Kaina per mėn." })).toBeChecked();
  await page.getByRole("button", { name: "Patvirtinti" }).click();
  await expect(page.getByText(/Duomenys patvirtinti, sutartyje atnaujinta laukų/)).toBeVisible();

  await page.goto(contractUrl);
  await expect(page.getByText("29,99 €").first()).toBeVisible();

  // 4. Pasiūlymai
  await page.getByRole("link", { name: "Pigesni pasiūlymai" }).click();
  await page.getByRole("button", { name: "Palyginti" }).click();
  const sortIt = page.getByRole("button", { name: "Sutvarkyk už mane" }).first();
  await expect(sortIt).toBeVisible();
  await page.screenshot({ path: "test-results/journey-04-offers.png", fullPage: true });

  // 5. Patvirtinimas: suvestinė ir sutikimai
  await sortIt.click();
  const dialog = page.getByRole("dialog");
  await expect(dialog).toBeVisible();
  await expect(dialog.getByText("Galutinė kaina per 12 mėn.")).toBeVisible(); // suvestinė įkelta
  await expect(dialog.getByRole("checkbox")).toHaveCount(3);
  for (const box of await dialog.getByRole("checkbox").all()) await box.check();
  await dialog.getByLabel("Kontaktinis telefonas").fill("+370 600 00000");
  await page.screenshot({ path: "test-results/journey-05-confirm.png", fullPage: true });
  await dialog.getByRole("button", { name: "Patvirtinti ir pateikti" }).click();
  await expect(page).toHaveURL(/\/switch-requests\/[0-9a-f-]{36}/);
  const requestUrl = page.url();
  const requestId = requestUrl.split("/").pop()!;
  await expect(page.getByText("Pateikta").first()).toBeVisible();
  await logout(page);

  // 6. Keitimas: administratorius (MFA privalomas)
  await register(page, ADMIN_EMAIL, "E2E Vadybininkas");
  await page.goto("/admin");
  await expect(page.getByText("Reikia dviejų veiksnių autentifikacijos")).toBeVisible();
  const secret = await enableMfa(page);
  await logout(page);
  await login(page, ADMIN_EMAIL, secret);

  await page.goto(`/admin/switch-requests/${requestId}`);
  for (const [value, label] of [
    ["Reviewing", "Peržiūrima"],
    ["InProgress", "Vykdoma"],
    ["Completed", "Užbaigta"],
  ]) {
    await page.getByLabel("Nauja būsena").selectOption(value);
    await page.getByLabel(/Komentaras klientui/).fill(`Būsena: ${label}`);
    await page.getByRole("button", { name: "Išsaugoti", exact: true }).click();
    await expect(page.getByText(`Būsena: ${label}`).first()).toBeVisible();
  }
  await page.screenshot({ path: "test-results/journey-06-admin.png", fullPage: true });

  // 6a. NEXT-01: pardavėjo rekvizitai, faktinis sutaupymas ir sąskaita (10 % nuo pirmųjų metų sutaupymo)
  await page.goto("/admin/billing");
  await page.getByLabel("Pardavėjas").fill("UAB Sąskaitų agentas");
  await page.getByLabel("Įmonės kodas").fill("300000000");
  await page.getByLabel("Adresas").fill("Gedimino pr. 1, Vilnius");
  await page.getByRole("button", { name: "Išsaugoti" }).click();
  await expect(page.getByText("Išsaugota.")).toBeVisible();

  await page.goto(`/admin/switch-requests/${requestId}`);
  await page.getByLabel("Sutaupyta, €").fill("120");
  await page.getByLabel("Per kiek mėnesių").fill("12");
  await page.getByRole("button", { name: "Išsaugoti rezultatą" }).click();
  await expect(page.getByText("Per metus: 120,00 €")).toBeVisible();
  page.once("dialog", (d) => void d.accept());
  await page.getByRole("button", { name: "Išrašyti sąskaitą" }).click();
  await expect(page.getByRole("link", { name: /^SA-\d{6}$/ })).toBeVisible();
  await page.screenshot({ path: "test-results/next-01-admin-invoice.png", fullPage: true });

  // 6b. NEXT-04: kainų šaltinių puslapis
  await page.goto("/admin/price-sources");
  await expect(page.getByText(/Naudojame tik šaltinius, kurie leidžia automatinį duomenų gavimą/)).toBeVisible();
  await page.getByRole("button", { name: "Pridėti šaltinį" }).click();
  await page.getByLabel("Tipas").selectOption("EntsoeDayAhead");
  await page.screenshot({ path: "test-results/next-04-price-sources.png", fullPage: true });
  await logout(page);

  // 7. Klientas mato užbaigtą keitimą
  await login(page, customerEmail);
  await page.goto(requestUrl);
  await expect(page.getByText("Užbaigta").first()).toBeVisible();
  await page.screenshot({ path: "test-results/journey-07-completed.png", fullPage: true });

  // 8. NEXT-01: klientas apmoka sąskaitą (bandomasis mokėjimų tiekėjas)
  await page.goto("/billing");
  await expect(page.getByText("10% pirmųjų metų sutaupymo")).toBeVisible();
  await page.getByRole("link", { name: /SA-\d{6}/ }).click();
  await expect(page.getByText("12,00 €").first()).toBeVisible();
  await page.screenshot({ path: "test-results/next-01-invoice.png", fullPage: true });
  await page.getByRole("button", { name: "Apmokėti" }).click();
  await expect(page).toHaveURL(/\/billing\/test-checkout/);
  await page.getByRole("button", { name: "Apmokėti" }).click();
  await expect(page.getByText("Ačiū, sąskaita apmokėta.")).toBeVisible();
  await page.screenshot({ path: "test-results/next-01-paid.png", fullPage: true });
});
