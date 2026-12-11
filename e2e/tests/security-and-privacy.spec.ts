import { readFile } from "node:fs/promises";

import { expect, test } from "@playwright/test";

import { PASSWORD, register, uniqueEmail } from "./helpers";

/** REL-05: kritiniai saugumo ir privatumo scenarijai naršyklėje. */

test("registracija be sutikimo su sąlygomis neleidžiama", async ({ page }) => {
  await page.goto("/register");
  await page.getByLabel("Vardas ir pavardė").fill("Jonas Jonaitis");
  await page.getByLabel("El. paštas").fill(uniqueEmail("be-salygu"));
  await page.getByLabel("Slaptažodis", { exact: true }).fill(PASSWORD);
  await page.getByLabel("Pakartokite slaptažodį").fill(PASSWORD);
  await page.getByRole("button", { name: "Registruotis" }).click();
  await expect(page).toHaveURL(/\/register/);
  await expect(page.getByRole("link", { name: /privatumo politik/i }).first()).toBeVisible();
});

test("teisiniai puslapiai pažymėti kaip juodraščiai", async ({ page }) => {
  for (const path of ["/privatumo-politika", "/salygos"]) {
    await page.goto(path);
    await expect(page.getByText(/Juodraštis/).first()).toBeVisible();
  }
});

test("klientas negali atidaryti administravimo ir svetimų duomenų", async ({ page }) => {
  await register(page, uniqueEmail("smalsus"));
  await page.goto("/admin");
  await expect(page.getByRole("heading", { name: "Prieiga uždrausta" })).toBeVisible();

  const status = await page.evaluate(async () => {
    const r = await fetch("http://localhost:5109/api/households/00000000-0000-0000-0000-000000000001/contracts", {
      credentials: "include",
    });
    return r.status;
  });
  expect(status).toBe(404);
});

test("ne PDF failas su .pdf plėtiniu atmetamas", async ({ page }) => {
  await register(page, uniqueEmail("failai"));
  await page.goto("/contracts/new");
  await page.getByLabel("Paslauga").selectOption("Mobile");
  await page.getByLabel("Teikėjas").selectOption({ label: "Telia" });
  await page.getByLabel("Planas").fill("Planas");
  await page.getByLabel("Kaina per mėnesį, €").fill("10");
  await page.getByRole("button", { name: "Pridėti sutartį" }).click();
  await expect(page).toHaveURL(/\/contracts\/[0-9a-f-]{36}$/);

  await page.locator("#document-file").setInputFiles({
    name: "apgaule.pdf",
    mimeType: "application/pdf",
    buffer: Buffer.from("MZ\x90\x00 tai ne PDF, o vykdomasis failas"),
  });
  await page.getByRole("button", { name: "Įkelti" }).click();
  await expect(page.getByRole("alert").filter({ hasText: /./ }).first()).toBeVisible();
  await expect(page.getByText("apgaule.pdf")).toHaveCount(0);
});

test("duomenų kopija ir paskyros ištrynimas", async ({ page }) => {
  const email = uniqueEmail("trinamas");
  await register(page, email);
  await page.goto("/settings");

  const downloadPromise = page.waitForEvent("download");
  await page.getByRole("button", { name: "Atsisiųsti duomenų kopiją" }).click();
  const download = await downloadPromise;
  const exported = JSON.parse(await readFile((await download.path())!, "utf8"));
  expect(JSON.stringify(exported)).toContain(email);

  await page.getByRole("button", { name: "Ištrinti paskyrą" }).click();
  await page.getByLabel("Patvirtinkite slaptažodžiu").fill(PASSWORD);
  await page.getByRole("button", { name: "Ištrinti visam laikui" }).click();
  await expect(page).toHaveURL(/\/login\?deleted=1/);
  await expect(page.getByText("Paskyra ir jos duomenys ištrinti.")).toBeVisible();

  // Prisijungti nebegalima
  await page.goto("/login");
  await page.getByLabel("El. paštas").fill(email);
  await page.getByLabel("Slaptažodis").fill(PASSWORD);
  await page.getByRole("button", { name: "Prisijungti" }).click();
  await expect(page.getByRole("alert").filter({ hasText: /./ }).first()).toBeVisible();
  await expect(page).toHaveURL(/\/login/);
});
