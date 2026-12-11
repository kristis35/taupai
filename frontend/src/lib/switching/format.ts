import type { SwitchRequestStatus } from "@/lib/api";

export const SWITCH_STATUS_LABELS: Record<SwitchRequestStatus, string> = {
  New: "Nauja",
  Reviewing: "Peržiūrima",
  AwaitingCustomer: "Laukiama jūsų atsakymo",
  InProgress: "Vykdoma",
  Completed: "Užbaigta",
  Cancelled: "Atšaukta",
};

/** Ką būsena reiškia klientui. */
export const SWITCH_STATUS_HINTS: Record<SwitchRequestStatus, string> = {
  New: "Užklausa gauta – netrukus ją peržiūrėsime.",
  Reviewing: "Tikriname jūsų sutarties duomenis ir pasiūlymo sąlygas.",
  AwaitingCustomer: "Mums reikia jūsų atsakymo arba papildomos informacijos.",
  InProgress: "Keitimas vykdomas pas teikėjus.",
  Completed: "Teikėjas pakeistas.",
  Cancelled: "Užklausa atšaukta, sutikimai nebegalioja.",
};

export const SWITCH_STATUSES = Object.keys(SWITCH_STATUS_LABELS) as SwitchRequestStatus[];

export function isOpenSwitchStatus(status: SwitchRequestStatus): boolean {
  return status !== "Completed" && status !== "Cancelled";
}
