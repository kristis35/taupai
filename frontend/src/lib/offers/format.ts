import type { ContractCategory, ElectricityPricing, InternetTechnology, ServicePlan } from "@/lib/api";

/** Kategorijos, kurioms veikia pasiūlymų palyginimas. */
export const OFFER_CATEGORIES: ContractCategory[] = ["Electricity", "Mobile", "Internet"];

export const ELECTRICITY_PRICING_LABELS: Record<ElectricityPricing, string> = {
  Fixed: "Fiksuota kaina",
  Exchange: "Biržos kaina",
  Regulated: "Visuomeninis tiekimas",
};

export const INTERNET_TECHNOLOGY_LABELS: Record<InternetTechnology, string> = {
  Fiber: "Šviesolaidis",
  Cable: "Kabelinis",
  Mobile: "Mobilusis (4G/5G)",
  Other: "Kita",
};

const kwhPrice = new Intl.NumberFormat("lt-LT", { minimumFractionDigits: 3, maximumFractionDigits: 5 });

export function formatKwhPrice(value: number): string {
  return `${kwhPrice.format(value)} €/kWh`;
}

/** Įsipareigojimo aprašymas: „24 mėn. sutartis“, „Be įsipareigojimo“, „Terminas nežinomas“. */
export function describeTerm(months: number | null): string {
  if (months === null) return "Terminas nežinomas";
  return months === 0 ? "Be įsipareigojimo" : `${months} mėn. sutartis`;
}

type PlanParams = Pick<
  ServicePlan,
  | "category"
  | "electricityPricing"
  | "priceFixedMonths"
  | "dataGb"
  | "dataUnlimited"
  | "minutesUnlimited"
  | "downloadMbps"
  | "internetTechnology"
>;

/** Pagrindiniai plano parametrai trumpai, pvz. „25 GB · Neribotos MIN/SMS“. */
export function describePlanParams(plan: PlanParams): string[] {
  const parts: string[] = [];
  switch (plan.category) {
    case "Electricity":
      if (plan.electricityPricing) parts.push(ELECTRICITY_PRICING_LABELS[plan.electricityPricing]);
      if (plan.priceFixedMonths) parts.push(`kaina fiksuota ${plan.priceFixedMonths} mėn.`);
      break;
    case "Mobile":
      parts.push(plan.dataUnlimited ? "Neriboti GB" : plan.dataGb !== null ? `${plan.dataGb} GB` : "GB nenurodyta");
      if (plan.minutesUnlimited) parts.push("Neribotos MIN/SMS");
      break;
    case "Internet":
      if (plan.downloadMbps)
        parts.push(plan.downloadMbps >= 1000 ? `${plan.downloadMbps / 1000} Gb/s` : `${plan.downloadMbps} Mb/s`);
      if (plan.internetTechnology) parts.push(INTERNET_TECHNOLOGY_LABELS[plan.internetTechnology]);
      break;
  }
  return parts;
}

/** Mėnesio pavadinimas iš YYYY-MM-DD, pvz. „2027-01“. */
export function formatMonth(value: string): string {
  return value.slice(0, 7);
}
