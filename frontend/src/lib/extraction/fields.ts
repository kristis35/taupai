import type {
  Contract,
  ContractCategory,
  ContractField,
  ExtractionConfidence,
  ExtractionResult,
  ExtractionStatus,
  VerificationStatus,
} from "@/lib/api";
import { formatMoney } from "@/lib/contracts/format";

/**
 * AI ištrauktų duomenų laukai (backend: `Extraction/ExtractionSchemas.cs`): kaip juos rodyti ir redaguoti.
 * `path` – kelias rezultato JSON, pvz. `pricing.monthlyCost`.
 */
export type FieldKind = "text" | "longtext" | "number" | "integer" | "date" | "bool" | "enum";
export type Unit = "eur" | "eurPerKwh" | "kwh" | "gb" | "mbps" | "min" | "months" | "days";

export interface FieldSpec {
  path: string;
  label: string;
  kind: FieldKind;
  unit?: Unit;
  /** `enum` laukų reikšmės. */
  options?: readonly string[];
  /** Laukas privalomas (negali būti tuščias). */
  required?: boolean;
}

export interface FieldSection {
  title: string;
  fields: FieldSpec[];
}

export const ENUM_LABELS: Record<string, string> = {
  bill: "Sąskaita",
  contract: "Sutartis",
  offer: "Pasiūlymas",
  fixed: "Fiksuota",
  variable: "Kintama",
  exchange: "Biržos",
  mixed: "Mišri",
  one_zone: "Viena",
  two_zones: "Dvi (diena / naktis)",
  four_zones: "Keturios",
  fiber: "Šviesolaidis",
  vdsl: "VDSL / DSL",
  cable: "Kabelinis",
  mobile: "Mobilusis (4G / 5G)",
  fixed_wireless: "Fiksuotas belaidis",
  satellite: "Palydovinis",
  other: "Kita",
  iptv: "Interaktyvi TV (IPTV)",
  terrestrial: "Antžeminė",
  streaming: "Tik internetu",
  video_streaming: "Filmai ir serialai",
  music: "Muzika",
  tv_package: "Televizija",
  sports: "Sportas",
  gaming: "Žaidimai",
  cloud: "Debesų saugykla",
  news: "Naujienos ir knygos",
  software: "Programos",
  fitness: "Sportas ir sveikata",
  monthly: "Kas mėnesį",
  quarterly: "Kas ketvirtį",
  annual: "Kartą per metus",
};

const COMMON: FieldSection[] = [
  {
    title: "Bendra",
    fields: [
      {
        path: "documentKind",
        label: "Dokumentas",
        kind: "enum",
        options: ["bill", "contract", "offer", "other"],
        required: true,
      },
      { path: "provider.name", label: "Tiekėjas", kind: "text" },
      { path: "provider.companyCode", label: "Įmonės kodas", kind: "text" },
      { path: "planName", label: "Planas", kind: "text" },
      { path: "contractNumber", label: "Sutarties Nr.", kind: "text" },
      { path: "customerNumber", label: "Kliento Nr.", kind: "text" },
      { path: "documentDate", label: "Dokumento data", kind: "date" },
      { path: "billingPeriod.start", label: "Laikotarpio pradžia", kind: "date" },
      { path: "billingPeriod.end", label: "Laikotarpio pabaiga", kind: "date" },
    ],
  },
  {
    title: "Kaina",
    fields: [
      { path: "pricing.monthlyCost", label: "Mėnesio kaina", kind: "number", unit: "eur" },
      { path: "pricing.amountDue", label: "Mokėtina suma", kind: "number", unit: "eur" },
      { path: "pricing.currency", label: "Valiuta", kind: "text" },
      { path: "pricing.vatIncluded", label: "Su PVM", kind: "bool" },
      { path: "pricing.discountEndDate", label: "Nuolaida iki", kind: "date" },
      { path: "pricing.monthlyCostAfterDiscount", label: "Kaina po nuolaidos", kind: "number", unit: "eur" },
    ],
  },
  {
    title: "Sutartis",
    fields: [
      { path: "contractTerms.startDate", label: "Pradžia", kind: "date" },
      { path: "contractTerms.endDate", label: "Pabaiga", kind: "date" },
      { path: "contractTerms.termMonths", label: "Terminas", kind: "integer", unit: "months" },
      { path: "contractTerms.autoRenewal", label: "Pratęsiama automatiškai", kind: "bool" },
      { path: "contractTerms.noticePeriodDays", label: "Įspėjimo terminas", kind: "integer", unit: "days" },
      { path: "contractTerms.terminationFee", label: "Nutraukimo mokestis", kind: "number", unit: "eur" },
      { path: "contractTerms.terminationTerms", label: "Nutraukimo sąlygos", kind: "longtext" },
    ],
  },
];

const plan = (path: string, label: string, kind: FieldKind, unit?: Unit, options?: string[]): FieldSpec => ({
  path: `plan.${path}`,
  label,
  kind,
  unit,
  options,
});
const usage = (path: string, label: string, kind: FieldKind, unit?: Unit): FieldSpec => ({
  path: `usage.${path}`,
  label,
  kind,
  unit,
});

/** Paslaugai būdingi laukai (`plan` ir `usage`). */
const CATEGORY_SECTIONS: Partial<Record<ContractCategory, FieldSection[]>> = {
  Electricity: [
    {
      title: "Planas",
      fields: [
        plan("pricingType", "Kainos tipas", "enum", undefined, ["fixed", "variable", "exchange", "mixed"]),
        plan("timeZones", "Laiko zonos", "enum", undefined, ["one_zone", "two_zones", "four_zones"]),
        plan("energyPricePerKwh", "Energijos kaina", "number", "eurPerKwh"),
        plan("nightEnergyPricePerKwh", "Naktinė kaina", "number", "eurPerKwh"),
        plan("distributionPricePerKwh", "Persiuntimo kaina", "number", "eurPerKwh"),
        plan("totalPricePerKwh", "Bendra kaina", "number", "eurPerKwh"),
        plan("fixedMonthlyFee", "Pastovusis mokestis", "number", "eur"),
        plan("greenEnergy", "Žalioji energija", "bool"),
      ],
    },
    {
      title: "Naudojimas",
      fields: [
        usage("consumptionKwh", "Suvartota", "number", "kwh"),
        usage("dayKwh", "Dieninė zona", "number", "kwh"),
        usage("nightKwh", "Naktinė zona", "number", "kwh"),
        usage("annualKwh", "Per metus", "number", "kwh"),
        usage("energyCost", "Už energiją", "number", "eur"),
        usage("distributionCost", "Už persiuntimą", "number", "eur"),
      ],
    },
  ],
  Mobile: [
    {
      title: "Planas",
      fields: [
        plan("lineCount", "Numerių", "integer"),
        plan("dataGb", "Duomenys", "number", "gb"),
        plan("unlimitedData", "Neriboti duomenys", "bool"),
        plan("minutes", "Pokalbiai", "integer", "min"),
        plan("unlimitedMinutes", "Neriboti pokalbiai", "bool"),
        plan("sms", "SMS", "integer"),
        plan("unlimitedSms", "Neribotos SMS", "bool"),
        plan("euRoamingDataGb", "Duomenys ES", "number", "gb"),
        plan("network5g", "5G", "bool"),
      ],
    },
    {
      title: "Naudojimas",
      fields: [
        usage("dataUsedGb", "Išnaudota duomenų", "number", "gb"),
        usage("minutesUsed", "Pokalbių", "integer", "min"),
        usage("smsUsed", "SMS", "integer"),
        usage("extraCharges", "Papildomi mokesčiai", "number", "eur"),
        usage("deviceInstallmentMonthly", "Įrenginio įmoka", "number", "eur"),
        usage("deviceInstallmentEndDate", "Įmokos iki", "date"),
      ],
    },
  ],
  Internet: [
    {
      title: "Planas",
      fields: [
        plan("technology", "Technologija", "enum", undefined, [
          "fiber",
          "vdsl",
          "cable",
          "mobile",
          "fixed_wireless",
          "satellite",
          "other",
        ]),
        plan("downloadMbps", "Parsisiuntimas", "number", "mbps"),
        plan("uploadMbps", "Išsiuntimas", "number", "mbps"),
        plan("dataCapGb", "Duomenų limitas", "number", "gb"),
        plan("includesTv", "Su televizija", "bool"),
        plan("equipmentMonthlyFee", "Įrangos nuoma", "number", "eur"),
      ],
    },
    {
      title: "Naudojimas",
      fields: [
        usage("dataUsedGb", "Išnaudota duomenų", "number", "gb"),
        usage("extraCharges", "Papildomi mokesčiai", "number", "eur"),
      ],
    },
  ],
  Tv: [
    {
      title: "Paketas",
      fields: [
        plan("technology", "Kaip transliuojama", "enum", undefined, [
          "iptv",
          "cable",
          "satellite",
          "terrestrial",
          "streaming",
          "other",
        ]),
        plan("channelCount", "Kanalų", "integer"),
        plan("includedServices", "Įskaičiuotos platformos", "text"),
        plan("equipmentMonthlyFee", "Priedėlio nuoma", "number", "eur"),
        plan("bundledWithInternet", "Kartu su internetu", "bool"),
      ],
    },
    {
      title: "Naudojimas",
      fields: [usage("extraCharges", "Papildomi mokesčiai", "number", "eur")],
    },
  ],
  Subscription: [
    {
      title: "Prenumerata",
      fields: [
        plan("serviceKind", "Rūšis", "enum", undefined, [
          "video_streaming",
          "music",
          "tv_package",
          "sports",
          "gaming",
          "cloud",
          "news",
          "software",
          "fitness",
          "other",
        ]),
        plan("billingCycle", "Mokėjimo dažnumas", "enum", undefined, ["monthly", "quarterly", "annual"]),
        plan("chargedAmount", "Nuskaitoma suma", "number", "eur"),
        plan("userCount", "Vartotojų", "integer"),
        plan("nextRenewalDate", "Kitas atnaujinimas", "date"),
      ],
    },
    {
      title: "Laikotarpis",
      fields: [usage("trialEndDate", "Bandomasis laikotarpis iki", "date")],
    },
  ],
};

const NOTES: FieldSection = { title: "Pastabos", fields: [{ path: "notes", label: "Pastabos", kind: "longtext" }] };

/** Visos kategorijos laukų sekcijos (redagavimo ir peržiūros tvarka). */
export function sectionsFor(category: ContractCategory): FieldSection[] {
  return [...COMMON, ...(CATEGORY_SECTIONS[category] ?? []), NOTES];
}

export function fieldLabel(category: ContractCategory, path: string): string {
  for (const section of sectionsFor(category)) {
    const field = section.fields.find((f) => f.path === path);
    if (field) return field.label;
  }
  return path;
}

type Scalar = string | number | boolean | null;

/** Reikšmė pagal kelią, pvz. `getValue(result, "pricing.monthlyCost")`. */
export function getValue(result: unknown, path: string): Scalar {
  let node: unknown = result;
  for (const part of path.split(".")) {
    if (node === null || typeof node !== "object") return null;
    node = (node as Record<string, unknown>)[part];
  }
  return node === undefined ? null : (node as Scalar);
}

function setValue(target: Record<string, unknown>, path: string, value: Scalar) {
  const parts = path.split(".");
  let node = target;
  for (const part of parts.slice(0, -1)) {
    node[part] ??= {};
    node = node[part] as Record<string, unknown>;
  }
  node[parts[parts.length - 1]] = value;
}

const numberFormat = new Intl.NumberFormat("lt-LT", { maximumFractionDigits: 3 });

/** Reikšmė rodymui (null – nėra). */
export function formatFieldValue(field: Pick<FieldSpec, "kind" | "unit">, value: Scalar): string | null {
  if (value === null || value === "") return null;
  if (typeof value === "boolean") return value ? "Taip" : "Ne";
  if (typeof value === "number") {
    switch (field.unit) {
      case "eur":
        return formatMoney(value);
      case "eurPerKwh":
        return `${numberFormat.format(value)} €/kWh`;
      case "kwh":
        return `${numberFormat.format(value)} kWh`;
      case "gb":
        return `${numberFormat.format(value)} GB`;
      case "mbps":
        return `${numberFormat.format(value)} Mb/s`;
      case "min":
        return `${numberFormat.format(value)} min.`;
      case "months":
        return `${numberFormat.format(value)} mėn.`;
      case "days":
        return `${numberFormat.format(value)} d.`;
      default:
        return numberFormat.format(value);
    }
  }
  return field.kind === "enum" ? (ENUM_LABELS[value] ?? value) : value;
}

// ---------- Redagavimo forma ----------

/** Formos reikšmės: kelias → tekstas (`""` – tuščia; taip / ne – `"true"` / `"false"`). */
export type FormValues = Record<string, string>;

function toInput(value: Scalar): string {
  if (value === null) return "";
  if (typeof value === "number") return String(value).replace(".", ",");
  return String(value);
}

export function toFormValues(category: ContractCategory, result: ExtractionResult): FormValues {
  const values: FormValues = { matchesCategory: String(result.matchesCategory) };
  for (const section of sectionsFor(category))
    for (const field of section.fields) values[field.path] = toInput(getValue(result, field.path));
  return values;
}

const DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

function parseField(field: FieldSpec, raw: string): { value: Scalar } | { error: string } {
  const text = raw.trim();
  if (text === "") return field.required ? { error: "Privalomas laukas." } : { value: null };
  switch (field.kind) {
    case "number":
    case "integer": {
      const normalized = text.replace(/\s/g, "").replace(",", ".");
      const n = Number(normalized);
      if (!/^\d+(\.\d+)?$/.test(normalized) || !Number.isFinite(n)) return { error: "Įveskite neneigiamą skaičių." };
      if (field.kind === "integer" && !Number.isInteger(n)) return { error: "Įveskite sveikąjį skaičių." };
      return { value: n };
    }
    case "date": {
      const valid = DATE_PATTERN.test(text) && !Number.isNaN(Date.parse(`${text}T00:00:00Z`));
      return valid && new Date(`${text}T00:00:00Z`).toISOString().startsWith(text)
        ? { value: text }
        : { error: "Data turi būti formatu MMMM-MM-DD." };
    }
    case "bool":
      return { value: text === "true" };
    case "enum":
      return field.options?.includes(text) ? { value: text } : { error: "Pasirinkite reikšmę." };
    default:
      return text.length > (field.path === "notes" ? 2000 : 500) ? { error: "Per ilgas tekstas." } : { value: text };
  }
}

/** Formos reikšmės → rezultatas (be `confidence` ir `uncertainFields`) arba laukų klaidos. */
export function fromFormValues(
  category: ContractCategory,
  values: FormValues,
):
  | { ok: true; result: Omit<ExtractionResult, "confidence" | "uncertainFields"> }
  | { ok: false; errors: Record<string, string> } {
  const result: Record<string, unknown> = { matchesCategory: values.matchesCategory === "true" };
  const errors: Record<string, string> = {};
  for (const section of sectionsFor(category)) {
    for (const field of section.fields) {
      const parsed = parseField(field, values[field.path] ?? "");
      if ("error" in parsed) errors[field.path] = parsed.error;
      else setValue(result, field.path, parsed.value);
    }
  }
  return Object.keys(errors).length > 0
    ? { ok: false, errors }
    : { ok: true, result: result as Omit<ExtractionResult, "confidence" | "uncertainFields"> };
}

/** Ar formos reikšmė skiriasi nuo AI rezultato (lyginamos išanalizuotos reikšmės). */
export function isChanged(field: FieldSpec, raw: string, original: ExtractionResult): boolean {
  const parsed = parseField(field, raw);
  if ("error" in parsed) return true;
  return parsed.value !== getValue(original, field.path);
}

// ---------- Sutarties atnaujinimas ----------

export interface ContractFieldSpec {
  field: ContractField;
  label: string;
  /** Šaltinis dokumento duomenyse. */
  path: string;
  /** Dabartinė sutarties reikšmė. */
  current: (c: Contract) => string | number | null;
  format: "text" | "money" | "date";
}

/** Atitinka backend'o `DocumentExtractionService.ContractFieldPaths`. */
export const CONTRACT_FIELDS: ContractFieldSpec[] = [
  { field: "ProviderName", label: "Teikėjas", path: "provider.name", current: (c) => c.providerName, format: "text" },
  { field: "PlanName", label: "Planas", path: "planName", current: (c) => c.planName, format: "text" },
  {
    field: "ContractNumber",
    label: "Sutarties nr.",
    path: "contractNumber",
    current: (c) => c.contractNumber,
    format: "text",
  },
  {
    field: "MonthlyCost",
    label: "Kaina per mėn.",
    path: "pricing.monthlyCost",
    current: (c) => c.monthlyCost,
    format: "money",
  },
  {
    field: "StartDate",
    label: "Pradžios data",
    path: "contractTerms.startDate",
    current: (c) => c.startDate,
    format: "date",
  },
  {
    field: "EndDate",
    label: "Pabaigos data",
    path: "contractTerms.endDate",
    current: (c) => c.endDate,
    format: "date",
  },
  {
    field: "DiscountEndDate",
    label: "Nuolaida galioja iki",
    path: "pricing.discountEndDate",
    current: (c) => c.discountEndDate,
    format: "date",
  },
  {
    field: "MonthlyCostAfterDiscount",
    label: "Kaina pasibaigus nuolaidai",
    path: "pricing.monthlyCostAfterDiscount",
    current: (c) => c.monthlyCostAfterDiscount,
    format: "money",
  },
  {
    field: "TerminationFee",
    label: "Nutraukimo mokestis",
    path: "contractTerms.terminationFee",
    current: (c) => c.terminationFee,
    format: "money",
  },
  {
    field: "TerminationTerms",
    label: "Nutraukimo sąlygos",
    path: "contractTerms.terminationTerms",
    current: (c) => c.terminationTerms,
    format: "text",
  },
];

export function formatContractValue(spec: ContractFieldSpec, value: string | number | boolean | null): string {
  if (value === null || value === "") return "—";
  if (spec.format === "money" && typeof value === "number") return formatMoney(value);
  return String(value);
}

// ---------- Būsenos ----------

export const EXTRACTION_STATUS_LABELS: Record<ExtractionStatus, string> = {
  Pending: "Laukia eilėje",
  Processing: "Apdorojama",
  Completed: "Duomenys ištraukti",
  Failed: "Nepavyko",
};

export const VERIFICATION_LABELS: Record<VerificationStatus, string> = {
  Unverified: "Laukia patikros",
  Confirmed: "Patvirtinta",
  Corrected: "Pataisyta ir patvirtinta",
  Rejected: "Atmesta",
};

export const CONFIDENCE_LABELS: Record<ExtractionConfidence, string> = {
  High: "Aukštas",
  Medium: "Vidutinis",
  Low: "Žemas",
};
