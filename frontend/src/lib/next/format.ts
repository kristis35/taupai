import type {
  BillingCycle,
  HouseholdRole,
  InsightType,
  InvoiceStatus,
  PriceImportStatus,
  PriceProposalStatus,
  PriceSourceKind,
  PriceSourcePermission,
  SavingsConfidence,
  SubscriptionKind,
  SubscriptionStatus,
  UsageFrequency,
} from "@/lib/api";

export const ROLE_LABELS: Record<HouseholdRole, string> = {
  Owner: "Savininkas",
  Member: "Narys",
  Viewer: "Tik peržiūra",
};

export const ROLE_HINTS: Record<HouseholdRole, string> = {
  Owner: "Tvarko narius, įgalioja keitimus ir moka sąskaitas.",
  Member: "Tvarko sutartis ir dokumentus, lygina pasiūlymus.",
  Viewer: "Mato sutartis, sutaupymus ir ataskaitas, bet nieko nekeičia.",
};

export const SUBSCRIPTION_KIND_LABELS: Record<SubscriptionKind, string> = {
  VideoStreaming: "Filmai ir serialai",
  Music: "Muzika",
  TvPackage: "Televizija",
  Sports: "Sportas",
  Gaming: "Žaidimai",
  Cloud: "Debesų saugykla",
  News: "Naujienos ir knygos",
  Software: "Programos",
  Fitness: "Sportas ir sveikata",
  Other: "Kita",
};

export const BILLING_CYCLE_LABELS: Record<BillingCycle, string> = {
  Monthly: "Kas mėnesį",
  Quarterly: "Kas ketvirtį",
  Annual: "Kartą per metus",
};

export const USAGE_LABELS: Record<UsageFrequency, string> = {
  Unknown: "Nenurodyta",
  Daily: "Kasdien",
  Weekly: "Kas savaitę",
  Monthly: "Kelis kartus per mėnesį",
  Rarely: "Retai (kelis kartus per metus)",
  Never: "Nenaudoju",
};

export const INSIGHT_LABELS: Record<InsightType, string> = {
  Unused: "Nenaudojama",
  RarelyUsed: "Naudojama retai",
  Overlap: "Persidengia",
  FamilyPlan: "Šeimos planas",
  AnnualBilling: "Metinis mokėjimas",
  CheaperPlan: "Pigesnis planas",
  TvBundle: "TV su internetu",
};

export const INVOICE_STATUS_LABELS: Record<InvoiceStatus, string> = {
  Issued: "Neapmokėta",
  Paid: "Apmokėta",
  Cancelled: "Anuliuota",
};

export const SUBSCRIPTION_STATUS_LABELS: Record<SubscriptionStatus, string> = {
  Active: "Aktyvi",
  PastDue: "Vėluoja mokėjimas",
  Cancelled: "Nutraukta",
};

export const CONFIDENCE_LABELS: Record<SavingsConfidence, string> = {
  Verified: "Patikrinta",
  Estimated: "Įvertinta",
  SelfReported: "Jūsų nurodyta",
};

export const CONFIDENCE_HINTS: Record<SavingsConfidence, string> = {
  Verified: "Vadybininkas patikrino pagal naujas sąskaitas.",
  Estimated: "Pagal patvirtintą keitimo suvestinę – patikrinsime gavę naujas sąskaitas.",
  SelfReported: "Atsisakytos paslaugos kaina, kurią nurodėte patys.",
};

export const SOURCE_KIND_LABELS: Record<PriceSourceKind, string> = {
  EntsoeDayAhead: "ENTSO-E biržos kainos (LT)",
  JsonFeed: "Tiekėjo srautas (JSON)",
  CsvFeed: "Tiekėjo srautas (CSV)",
};

export const PERMISSION_LABELS: Record<PriceSourcePermission, string> = {
  OfficialApi: "Oficiali API su sąlygomis",
  OpenData: "Atvirieji duomenys",
  ProviderAgreement: "Susitarimas su tiekėju",
};

export const IMPORT_STATUS_LABELS: Record<PriceImportStatus, string> = {
  Succeeded: "Pavyko",
  Unchanged: "Nepasikeitė",
  BlockedByRobots: "Draudžia robots.txt",
  Failed: "Nepavyko",
};

export const PROPOSAL_STATUS_LABELS: Record<PriceProposalStatus, string> = {
  Pending: "Laukia",
  Applied: "Pritaikyta",
  Rejected: "Atmesta",
  Superseded: "Pakeista naujesniu",
};

const monthFormat = new Intl.DateTimeFormat("lt-LT", { year: "numeric", month: "long" });

/** „2026-11-01“ → „2026 m. lapkritis“. */
export function formatMonth(iso: string): string {
  const [y, m] = iso.split("-").map(Number);
  return monthFormat.format(new Date(y, m - 1, 1));
}

/** „2026-11-01“ → „2026-11“. */
export function monthKey(iso: string): string {
  return iso.slice(0, 7);
}
