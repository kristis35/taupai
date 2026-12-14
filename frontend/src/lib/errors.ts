import { ApiError } from "@/lib/api";

export const PASSWORD_MIN_LENGTH = 8;

/** Vartotojui suprantamas klaidos pranešimas iš API ar tinklo klaidos. */
export function errorMessage(error: unknown, fallback = "Įvyko klaida. Bandykite dar kartą."): string {
  if (error instanceof ApiError) {
    // 429 / 503 su mūsų paaiškinimu (pvz. paskyra laikinai užrakinta, failo patikra nepasiekiama) – rodome jį.
    if ((error.status === 429 || error.status === 503) && error.problem?.detail) return error.problem.detail;
    if (error.status === 429) return "Per daug bandymų. Palaukite minutę ir bandykite vėl.";
    if (error.status === 403) return "Neturite teisės atlikti šio veiksmo.";
    if (error.status >= 500) return "Serverio klaida. Bandykite vėliau.";
    // Problem Details „detail“ – mūsų pačių lietuviški pranešimai; validacijos klaidos – angliški, todėl jų nerodome.
    if (error.problem?.detail) return error.problem.detail;
    if (error.status === 400) return "Patikrinkite įvestus duomenis.";
    return fallback;
  }
  if (error instanceof TypeError) return "Nepavyko susisiekti su serveriu. Patikrinkite interneto ryšį.";
  return fallback;
}
