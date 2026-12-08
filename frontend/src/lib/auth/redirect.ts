/** Puslapis po prisijungimo, jei `?next=` nenurodytas. */
export const DEFAULT_AFTER_LOGIN = "/dashboard";

/**
 * Leidžia tik vidinius kelius (`/...`), kad `?next=` nebūtų galima panaudoti nukreipimui į svetimą svetainę.
 */
export function safeNext(next: string | null | undefined, fallback = DEFAULT_AFTER_LOGIN): string {
  if (!next || !next.startsWith("/") || next.startsWith("//") || next.startsWith("/\\")) return fallback;
  return next;
}

export function loginUrl(next?: string): string {
  return next && next !== "/" ? `/login?next=${encodeURIComponent(next)}` : "/login";
}
