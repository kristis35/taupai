import { createHmac } from "node:crypto";
import { expect, type Page } from "@playwright/test";

export const PASSWORD = "E2e-Slaptazodis-123";
export const ADMIN_EMAIL = process.env.E2E_ADMIN_EMAIL ?? "e2e-admin@saskaituagentas.lt";
export const API_URL = "http://localhost:5109";

export const uniqueEmail = (prefix: string) => `${prefix}-${Date.now()}-${Math.floor(Math.random() * 1e6)}@test.lt`;

export async function register(page: Page, email: string, name = "Ona Onaitė") {
  await page.goto("/register");
  await page.getByLabel("Vardas ir pavardė").fill(name);
  await page.getByLabel("El. paštas").fill(email);
  await page.getByLabel("Slaptažodis", { exact: true }).fill(PASSWORD);
  await page.getByLabel("Pakartokite slaptažodį").fill(PASSWORD);
  await page.getByRole("checkbox").check();
  await page.getByRole("button", { name: "Registruotis" }).click();
  await expect(page).toHaveURL(/\/dashboard/);
}

export async function login(page: Page, email: string, totpSecret?: string) {
  await page.goto("/login");
  await page.getByLabel("El. paštas").fill(email);
  await page.getByLabel("Slaptažodis").fill(PASSWORD);
  await page.getByRole("button", { name: "Prisijungti" }).click();
  if (totpSecret) {
    await expect(page.getByText("Patvirtinimo kodas")).toBeVisible();
    await page.getByLabel("Kodas").fill(await freshTotp(totpSecret));
    await page.getByRole("button", { name: "Patvirtinti" }).click();
  }
  await expect(page).not.toHaveURL(/\/login/);
}

export async function logout(page: Page) {
  await page.getByRole("button", { name: "Atsijungti" }).click();
  await expect(page).toHaveURL(/\/login/);
}

// --- TOTP (RFC 6238), kaip autentifikavimo programėlėje ---

function base32Decode(text: string): Buffer {
  const alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
  let bits = 0;
  let value = 0;
  const out: number[] = [];
  for (const c of text.replace(/=+$/, "").toUpperCase()) {
    value = (value << 5) | alphabet.indexOf(c);
    bits += 5;
    if (bits >= 8) {
      out.push((value >>> (bits - 8)) & 0xff);
      bits -= 8;
    }
  }
  return Buffer.from(out);
}

export function totp(secret: string, step = Math.floor(Date.now() / 30_000)): string {
  const counter = Buffer.alloc(8);
  counter.writeBigUInt64BE(BigInt(step));
  const hash = createHmac("sha1", base32Decode(secret)).update(counter).digest();
  const offset = hash[hash.length - 1] & 0x0f;
  const code = (hash.readUInt32BE(offset) & 0x7fffffff) % 1_000_000;
  return code.toString().padStart(6, "0");
}

let lastStep = 0;

/** Kodas, dar nenaudotas šiame paleidime (serveris tą patį laiko žingsnį antrą kartą atmeta). */
export async function freshTotp(secret: string): Promise<string> {
  let step = Math.floor(Date.now() / 30_000);
  if (step <= lastStep) {
    step = lastStep + 1; // serveris priima ±1 žingsnį
    if (step > Math.floor(Date.now() / 30_000) + 1) {
      await new Promise((r) => setTimeout(r, 30_000));
      step = Math.floor(Date.now() / 30_000);
    }
  }
  lastStep = step;
  return totp(secret, step);
}

/** Įjungia MFA per nustatymus ir grąžina paslaptį. */
export async function enableMfa(page: Page): Promise<string> {
  await page.goto("/settings#mfa");
  await page.getByRole("button", { name: "Įjungti dviejų veiksnių autentifikaciją" }).click();
  const secret = (await page.getByTestId("mfa-secret").textContent())!.trim();
  await page.getByLabel("2. Įveskite programėlės rodomą kodą").fill(await freshTotp(secret));
  await page.getByRole("button", { name: "Įjungti", exact: true }).click();
  await expect(page.getByTestId("recovery-codes")).toBeVisible();
  return secret;
}
