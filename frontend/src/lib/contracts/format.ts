import type { Contract, ContractCategory, ContractStatus, DocumentType } from "@/lib/api";

export const CATEGORY_LABELS: Record<ContractCategory, string> = {
  Electricity: "Elektra",
  Mobile: "Mobilusis ryšys",
  Internet: "Internetas",
  Tv: "Televizija",
  Subscription: "Prenumerata",
};

export const CATEGORIES = Object.keys(CATEGORY_LABELS) as ContractCategory[];

export const STATUS_LABELS: Record<ContractStatus, string> = {
  Active: "Galioja",
  ExpiringSoon: "Baigiasi",
  Expired: "Pasibaigė",
};

export const DOCUMENT_TYPE_LABELS: Record<DocumentType, string> = {
  Bill: "Sąskaita",
  Contract: "Sutartis",
  Other: "Kita",
};

const money = new Intl.NumberFormat("lt-LT", { style: "currency", currency: "EUR" });

export function formatMoney(value: number): string {
  return money.format(value);
}

/** ISO data (YYYY-MM-DD) → „2027-03-31“; be laiko juostų poslinkio. */
export function formatDate(value: string | null): string {
  return value ?? "—";
}

export function formatDateTime(value: string): string {
  return new Date(value).toLocaleString("lt-LT", { dateStyle: "short", timeStyle: "short" });
}

export function formatFileSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(0)} KB`;
  return `${(bytes / 1024 / 1024).toFixed(1)} MB`;
}

/** Trumpas pabaigos aprašymas, pvz. „liko 12 d.“ ar „pasibaigė prieš 3 d.“. */
export function describeEnd(contract: Pick<Contract, "daysUntilEnd">): string {
  const days = contract.daysUntilEnd;
  if (days === null) return "Neterminuota";
  if (days === 0) return "Baigiasi šiandien";
  return days > 0 ? `Liko ${days} d.` : `Pasibaigė prieš ${-days} d.`;
}

/** Nuolaidos būsenos aprašymas, pvz. „Nuolaida dar 30 d.“; null – nuolaidos nėra. */
export function describeDiscount(contract: Pick<Contract, "daysUntilDiscountEnd">): string | null {
  const days = contract.daysUntilDiscountEnd;
  if (days === null) return null;
  if (days === 0) return "Nuolaida baigiasi šiandien";
  return days > 0 ? `Nuolaida dar ${days} d.` : `Nuolaida pasibaigė prieš ${-days} d.`;
}
