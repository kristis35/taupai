import type { BillingCycle, ContractCategory, HouseholdRole, SubscriptionKind } from "./types";

// ---------- NEXT-02: nariai ir kvietimai ----------

export interface Invitation {
  id: string;
  email: string;
  role: HouseholdRole;
  invitedByName: string;
  createdAt: string;
  expiresAt: string;
  /** Tik ką tik sukūrus – nuoroda, kurią galima persiųsti pačiam. */
  link: string | null;
}

export interface InvitationLookup {
  householdName: string;
  invitedByName: string;
  email: string;
  role: HouseholdRole;
  expiresAt: string;
  accountExists: boolean;
}

// ---------- NEXT-01: mokėjimai ----------

export type InvoiceKind = "SavingsShare" | "Subscription";
export type InvoiceStatus = "Issued" | "Paid" | "Cancelled";
export type PaymentStatus = "Pending" | "Succeeded" | "Failed" | "Abandoned";
export type SubscriptionStatus = "Active" | "PastDue" | "Cancelled";

export interface InvoiceListItem {
  id: string;
  number: string;
  kind: InvoiceKind;
  status: InvoiceStatus;
  issueDate: string;
  dueDate: string;
  total: number;
  currency: string;
  buyerName: string;
  householdId: string | null;
  paidAt: string | null;
  overdue: boolean;
}

export interface InvoiceSeller {
  name: string;
  companyCode: string;
  vatCode: string | null;
  address: string;
  bankAccount: string | null;
  email: string | null;
}

export interface Payment {
  id: string;
  provider: string;
  status: PaymentStatus;
  amount: number;
  method: string | null;
  isTest: boolean;
  failureReason: string | null;
  createdAt: string;
  completedAt: string | null;
}

export interface Invoice {
  id: string;
  number: string;
  kind: InvoiceKind;
  status: InvoiceStatus;
  title: string;
  issueDate: string;
  dueDate: string;
  seller: InvoiceSeller;
  buyerName: string;
  buyerEmail: string;
  lines: { description: string; quantity: number; unit: string; unitPrice: number; amount: number }[];
  subtotal: number;
  vatRatePercent: number | null;
  vatAmount: number;
  total: number;
  currency: string;
  switchRequestId: string | null;
  periodStart: string | null;
  periodEnd: string | null;
  paidAt: string | null;
  paidVia: string | null;
  cancelledAt: string | null;
  cancellationReason: string | null;
  overdue: boolean;
  canPayOnline: boolean;
  payments: Payment[];
}

export interface Subscription {
  id: string;
  status: SubscriptionStatus;
  monthlyPrice: number;
  currentPeriodStart: string;
  currentPeriodEnd: string;
  cancelAtPeriodEnd: boolean;
  startedAt: string;
}

export interface BillingOverview {
  savingsShareEnabled: boolean;
  savingsSharePercent: number;
  subscriptionEnabled: boolean;
  subscriptionMonthlyPrice: number;
  subscription: Subscription | null;
  verifiedAnnualSavings: number;
  outstanding: number;
  invoices: InvoiceListItem[];
}

export interface TestCheckout {
  paymentId: string;
  invoiceId: string;
  invoiceNumber: string;
  amount: number;
  status: PaymentStatus;
}

export interface BillingSettings {
  savingsShareEnabled: boolean;
  savingsSharePercent: number;
  minimumFee: number;
  subscriptionEnabled: boolean;
  subscriptionMonthlyPrice: number;
  invoiceSeries: string;
  nextInvoiceNumber: number;
  paymentTermDays: number;
  vatRatePercent: number;
  sellerName: string;
  sellerCompanyCode: string;
  sellerVatCode: string | null;
  sellerAddress: string;
  sellerBankAccount: string | null;
  sellerEmail: string | null;
  sellerDetailsComplete: boolean;
  paymentProvider: string;
  paymentProviderTestMode: boolean;
}

export type UpdateBillingSettingsRequest = Omit<
  BillingSettings,
  "nextInvoiceNumber" | "sellerDetailsComplete" | "paymentProvider" | "paymentProviderTestMode"
>;

export interface SavingsInvoicePreview {
  switchRequestId: string;
  canIssue: boolean;
  reason: string | null;
  verifiedAnnualSavings: number | null;
  savingsSharePercent: number;
  fee: number | null;
  existingInvoiceId: string | null;
  existingInvoiceNumber: string | null;
}

export interface AdminInvoiceList {
  items: InvoiceListItem[];
  total: number;
  outstandingTotal: number;
  paidLast30Days: number;
}

// ---------- NEXT-03: TV ir prenumeratos ----------

export type InsightType =
  | "Unused"
  | "RarelyUsed"
  | "Overlap"
  | "FamilyPlan"
  | "AnnualBilling"
  | "CheaperPlan"
  | "TvBundle";

export interface SubscriptionInsight {
  type: InsightType;
  title: string;
  description: string;
  contractIds: string[];
  monthlySaving: number;
  annualSaving: number;
  planId: string | null;
  planName: string | null;
  planProviderName: string | null;
  sourceUrl: string | null;
}

export interface SubscriptionAnalysis {
  contractCount: number;
  monthlyTotal: number;
  annualTotal: number;
  byKind: { kind: SubscriptionKind; count: number; monthlyCost: number }[];
  insights: SubscriptionInsight[];
  potentialMonthlySaving: number;
  usageUnknownCount: number;
}

export interface ContractCancellation {
  id: string;
  category: ContractCategory;
  subscriptionKind: SubscriptionKind | null;
  providerName: string;
  planName: string | null;
  monthlyCost: number;
  cancelledOn: string;
  reason: string | null;
}

export interface SubscriptionAnalysisResponse {
  analysis: SubscriptionAnalysis;
  cancelled: ContractCancellation[];
}

// ---------- NEXT-05: sutaupymai ir ataskaitos ----------

export type SavingsConfidence = "Verified" | "Estimated" | "SelfReported";

export interface SavingsAction {
  type: "Switch" | "Cancellation";
  id: string;
  category: ContractCategory;
  title: string;
  startMonth: string;
  months: number;
  monthlySaving: number;
  confidence: SavingsConfidence;
}

export interface SavingsMonth {
  month: string;
  verified: number;
  estimated: number;
  selfReported: number;
  total: number;
}

export interface SavingsSummary {
  toDate: number;
  verifiedToDate: number;
  estimatedToDate: number;
  selfReportedToDate: number;
  annualRate: number;
  remaining: number;
  months: SavingsMonth[];
  byCategory: { category: ContractCategory; toDate: number; annualRate: number }[];
  actions: SavingsAction[];
}

export interface CategorySpend {
  category: ContractCategory;
  count: number;
  monthlyCost: number;
}

export interface HouseholdAnalytics {
  savings: SavingsSummary;
  currentMonthlySpend: number;
  spendByCategory: CategorySpend[];
  spendHistory: { month: string; monthlySpend: number }[];
  feesPaid: number;
  netBenefit: number;
}

export interface ReportContractDate {
  contractId: string;
  category: ContractCategory;
  name: string;
  date: string;
  monthlyCost: number;
}

export interface MonthlyReport {
  month: string;
  householdName: string;
  contractCount: number;
  monthlySpend: number;
  previousMonthlySpend: number | null;
  spendByCategory: CategorySpend[];
  savings: SavingsMonth;
  savingsToDate: number;
  savingsAnnualRate: number;
  newActions: SavingsAction[];
  upcomingRenewals: ReportContractDate[];
  discountsEnding: ReportContractDate[];
  opportunities: {
    contractId: string;
    recommendationId: string;
    category: ContractCategory;
    name: string;
    savings: number;
    months: number;
  }[];
  subscriptionPotentialMonthly: number;
  subscriptionInsightCount: number;
  feesPaidInMonth: number;
  outstandingInvoices: number;
}

export interface MonthlyReportListItem {
  month: string;
  generatedAt: string;
  monthlySpend: number;
  savings: number;
}

export interface AdminAnalytics {
  households: number;
  householdsWithContracts: number;
  householdsActed: number;
  actedPercent: number;
  completedSwitches: number;
  verifiedSwitches: number;
  cancellations: number;
  savingsToDate: number;
  verifiedSavingsToDate: number;
  annualRate: number;
  medianAnnualSavingsPerActingHousehold: number | null;
  revenuePaid: number;
  revenueOutstanding: number;
  months: SavingsMonth[];
  byCategory: { category: ContractCategory; toDate: number; annualRate: number }[];
}

// ---------- NEXT-04: kainų šaltiniai ----------

export type PriceSourceKind = "EntsoeDayAhead" | "JsonFeed" | "CsvFeed";
export type PriceSourcePermission = "OfficialApi" | "OpenData" | "ProviderAgreement";
export type PriceImportStatus = "Succeeded" | "Unchanged" | "BlockedByRobots" | "Failed";
export type PriceProposalStatus = "Pending" | "Applied" | "Rejected" | "Superseded";

export interface PriceSource {
  id: string;
  name: string;
  kind: PriceSourceKind;
  url: string;
  providerId: string | null;
  providerName: string | null;
  permission: PriceSourcePermission;
  permissionNote: string;
  isEnabled: boolean;
  autoApply: boolean;
  intervalHours: number;
  lastRunAt: string | null;
  lastStatus: PriceImportStatus | null;
  lastError: string | null;
  pendingProposals: number;
}

export interface UpsertPriceSourceRequest {
  name: string;
  kind: PriceSourceKind;
  url: string;
  providerId: string | null;
  permission: PriceSourcePermission;
  permissionNote: string;
  isEnabled: boolean;
  autoApply: boolean;
  intervalHours: number;
}

export interface PriceImportRun {
  id: string;
  priceSourceId: string;
  startedAt: string;
  finishedAt: string | null;
  status: PriceImportStatus;
  itemCount: number;
  proposalCount: number;
  warnings: string[];
  error: string | null;
}

export interface PriceProposal {
  id: string;
  priceSourceId: string;
  sourceName: string;
  servicePlanId: string;
  planName: string;
  providerName: string;
  category: ContractCategory;
  validFrom: string;
  validTo: string | null;
  monthlyFee: number;
  energyPricePerKwh: number | null;
  discountedMonthlyFee: number | null;
  discountMonths: number | null;
  oneTimeFee: number | null;
  currentMonthlyFee: number | null;
  currentEnergyPricePerKwh: number | null;
  explanation: string | null;
  sourceUrl: string;
  status: PriceProposalStatus;
  createdAt: string;
  decidedAt: string | null;
}

export interface MarketPrice {
  area: string;
  month: string;
  averagePriceEurMwh: number;
  pointCount: number;
  isComplete: boolean;
  updatedAt: string;
}

export type { BillingCycle };
