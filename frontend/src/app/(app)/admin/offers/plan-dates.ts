/** Kainos patikra senesnė nei 30 dienų – verta patikrinti šaltinyje iš naujo. */
export function isStale(checkedAt: string | null, days = 30): boolean {
  if (!checkedAt) return false;
  const age = Date.now() - new Date(`${checkedAt}T00:00:00`).getTime();
  return age > days * 24 * 60 * 60 * 1000;
}

/** Šiandienos data YYYY-MM-DD (vietos laiku). */
export function todayIso(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
}
