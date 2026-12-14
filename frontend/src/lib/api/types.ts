/** Backend'o DTO atitikmenys (backend/src/SaskaituAgentas.Api/Dtos). */

/** Sistemos vaidmuo. */
export type UserRole = "Customer" | "Admin";

/** Vaidmuo namų ūkyje. */
export type HouseholdRole = "Owner" | "Member" | "Viewer";

export interface User {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
  householdId: string;
  householdRole: HouseholdRole;
  createdAt: string;
  /** Paskyroje įjungta dviejų veiksnių autentifikacija. */
  mfaEnabled: boolean;
  /** Ši sesija patvirtinta antruoju veiksniu. */
  mfaAuthenticated: boolean;
  /** Administratorius be MFA patvirtintos sesijos – administravimas neleidžiamas, kol nepatvirtins. */
  mfaRequired: boolean;
  termsVersion: string | null;
  /** Sutikta su dabartine sąlygų ir privatumo politikos versija. */
  termsAccepted: boolean;
}

/** Prisijungimas, kai po slaptažodžio reikia MFA kodo (HTTP 202). */
export interface MfaChallenge {
  mfaRequired: true;
  expiresAt: string;
}

export interface MfaStatus {
  enabled: boolean;
  enabledAt: string | null;
  recoveryCodesLeft: number;
  requiredForRole: boolean;
}

export interface MfaSetup {
  secret: string;
  otpauthUri: string;
}

export interface MfaRecoveryCodes {
  recoveryCodes: string[];
  session: SessionResponse | null;
}

/** Atsakymas po login/register/refresh. Žetonai – tik HttpOnly slapukuose, ne čia. */
export interface SessionResponse {
  user: User;
  accessTokenExpiresAt: string;
  refreshTokenExpiresAt: string;
}

export interface RegisterRequest {
  email: string;
  password: string;
  fullName: string;
  householdName?: string;
  /** Sutinku su paslaugų sąlygomis ir privatumo politika (privaloma). */
  acceptTerms: boolean;
  /** Kvietimo į esamą namų ūkį žetonas (NEXT-02). */
  invitationToken?: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface ResetPasswordRequest {
  token: string;
  newPassword: string;
}

export interface UpdateProfileRequest {
  email: string;
  fullName: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}

export interface Household {
  id: string;
  name: string;
  city: string | null;
  residentCount: number | null;
  /** Prieš kiek dienų iki sutarties pabaigos priminti. */
  renewalReminderDays: number;
  createdAt: string;
  updatedAt: string;
}

export interface UpdateHouseholdRequest {
  name: string;
  city?: string | null;
  residentCount?: number | null;
  renewalReminderDays?: number | null;
}

export interface HouseholdMember {
  id: string;
  email: string;
  fullName: string;
  householdRole: HouseholdRole;
  createdAt: string;
}

export interface AdminUser {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
  householdId: string;
  householdName: string;
  householdRole: HouseholdRole;
  lastLoginAt: string | null;
  createdAt: string;
  mfaEnabled: boolean;
}

export interface AdminUserList {
  items: AdminUser[];
  total: number;
}

export type ContractCategory = "Electricity" | "Mobile" | "Internet" | "Tv" | "Subscription";

/** Apskaičiuojama backend'e pagal pabaigos datą ir namų ūkio `renewalReminderDays`. */
export type ContractStatus = "Active" | "ExpiringSoon" | "Expired";

export interface Provider {
  id: string;
  name: string;
  categories: ContractCategory[];
  website: string | null;
}

export interface Contract {
  id: string;
  householdId: string;
  category: ContractCategory;
  /** Teikėjas iš katalogo; null – įvestas laisvu tekstu. */
  providerId: string | null;
  providerName: string;
  planName: string | null;
  contractNumber: string | null;
  monthlyCost: number;
  /** ISO data (YYYY-MM-DD). */
  startDate: string | null;
  endDate: string | null;
  /** Iki kada galioja nuolaida (imtinai); `monthlyCost` – kaina su nuolaida. */
  discountEndDate: string | null;
  /** Kaina pasibaigus nuolaidai. */
  monthlyCostAfterDiscount: number | null;
  /** Dienų iki nuolaidos pabaigos (neigiama – pasibaigė); null – nuolaidos nėra. */
  daysUntilDiscountEnd: number | null;
  /** Šiandien mokama kaina (pasibaigus nuolaidai – `monthlyCostAfterDiscount`). */
  currentMonthlyCost: number;
  /** Išankstinio nutraukimo mokestis, €. */
  terminationFee: number | null;
  terminationTerms: string | null;
  notes: string | null;
  status: ContractStatus;
  /** Dienų iki pabaigos (neigiama – pasibaigė); null – neterminuota. */
  daysUntilEnd: number | null;
  documentCount: number;
  createdAt: string;
  updatedAt: string;
  /** TV ir prenumeratos (NEXT-03). */
  subscriptionKind: SubscriptionKind | null;
  billingCycle: BillingCycle;
  usage: UsageFrequency;
}

export type SubscriptionKind =
  | "VideoStreaming"
  | "Music"
  | "TvPackage"
  | "Sports"
  | "Gaming"
  | "Cloud"
  | "News"
  | "Software"
  | "Fitness"
  | "Other";
export type BillingCycle = "Monthly" | "Quarterly" | "Annual";
export type UsageFrequency = "Unknown" | "Daily" | "Weekly" | "Monthly" | "Rarely" | "Never";

export type DocumentType = "Bill" | "Contract" | "Other";

export interface ContractDocument {
  id: string;
  contractId: string | null;
  type: DocumentType;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  createdAt: string;
  /** AI duomenų ištraukimo būsena; null – nepaleistas. */
  extractionStatus: ExtractionStatus | null;
  /** AI duomenų patikros būsena; null – ištraukimas nepaleistas. */
  verificationStatus: VerificationStatus | null;
}

/** Dokumento įkėlimas. `contractId` – neprivalomas susiejimas su sutartimi. */
export interface UploadDocumentRequest {
  file: File;
  type: DocumentType;
  contractId?: string | null;
}

/** `Pending` – laukia eilėje arba pakartotinio bandymo po laikinos klaidos (`error` ir `nextAttemptAt`). */
export type ExtractionStatus = "Pending" | "Processing" | "Completed" | "Failed";

export type ExtractionErrorCode =
  | "AiUnavailable"
  | "AiNotConfigured"
  | "AiError"
  | "InvalidResponse"
  | "Refused"
  | "TooLarge"
  | "UnsupportedFile"
  | "FileMissing"
  | "Cancelled"
  | "Unexpected";

export type ExtractionConfidence = "Low" | "Medium" | "High";

/** Vartotojo patikra: nepatikrinta, patvirtinta be pakeitimų, pataisyta, atmesta. */
export type VerificationStatus = "Unverified" | "Confirmed" | "Corrected" | "Rejected";

/** `PdfText` – AI siųstas PDF teksto sluoksnis; `File` – pats failas (skenuotas PDF, nuotrauka). */
export type ExtractionTextSource = "PdfText" | "File";

/**
 * Ištraukti duomenys (backend: `Extraction/ExtractionSchemas.cs`). Bendri laukai vienodi visoms paslaugoms;
 * `plan` ir `usage` – pagal paslaugą (elektra, mobilusis ryšys, internetas). Nežinomos reikšmės – null.
 */
export interface ExtractionResult {
  documentKind: "bill" | "contract" | "offer" | "other";
  matchesCategory: boolean;
  provider: { name: string | null; companyCode: string | null };
  planName: string | null;
  contractNumber: string | null;
  customerNumber: string | null;
  documentDate: string | null;
  billingPeriod: { start: string | null; end: string | null };
  pricing: {
    monthlyCost: number | null;
    amountDue: number | null;
    currency: string | null;
    vatIncluded: boolean | null;
    discountEndDate: string | null;
    monthlyCostAfterDiscount: number | null;
  };
  contractTerms: {
    startDate: string | null;
    endDate: string | null;
    termMonths: number | null;
    autoRenewal: boolean | null;
    noticePeriodDays: number | null;
    terminationFee: number | null;
    terminationTerms: string | null;
  };
  plan: Record<string, string | number | boolean | null>;
  usage: Record<string, string | number | boolean | null>;
  confidence: "high" | "medium" | "low";
  /** Laukų keliai (pvz. `pricing.monthlyCost`), kurių reikšme AI abejoja. */
  uncertainFields: string[];
  notes: string | null;
}

export interface DocumentExtraction {
  documentId: string;
  contractId: string | null;
  category: ContractCategory;
  status: ExtractionStatus;
  textSource: ExtractionTextSource | null;
  /** AI rezultatas (nekeičiamas). */
  result: ExtractionResult | null;
  /** Paskutinė klaida; kai `status` – `Pending`, bus bandoma dar kartą `nextAttemptAt`. */
  error: string | null;
  errorCode: ExtractionErrorCode | null;
  attempts: number;
  maxAttempts: number;
  nextAttemptAt: string | null;
  confidence: ExtractionConfidence | null;
  uncertainFields: string[];
  /** Duomenys ištraukti, bet dar nepatikrinti. */
  needsReview: boolean;
  verificationStatus: VerificationStatus;
  /** Vartotojo patvirtinti / pataisyti duomenys. */
  verifiedResult: ExtractionResult | null;
  correctedFields: string[];
  verifiedAt: string | null;
  verifiedBy: string | null;
  appliedToContractAt: string | null;
  createdAt: string;
  updatedAt: string;
  completedAt: string | null;
}

/** Namų ūkio dokumentų apdorojimo užduočių sąrašo eilutė. */
export interface DocumentExtractionSummary {
  documentId: string;
  fileName: string;
  documentType: DocumentType;
  contractId: string | null;
  contractProviderName: string | null;
  category: ContractCategory;
  status: ExtractionStatus;
  error: string | null;
  errorCode: ExtractionErrorCode | null;
  attempts: number;
  nextAttemptAt: string | null;
  confidence: ExtractionConfidence | null;
  uncertainFieldCount: number;
  needsReview: boolean;
  verificationStatus: VerificationStatus;
  updatedAt: string;
}

/** Sutarties laukai, kuriuos galima atnaujinti iš patvirtintų dokumento duomenų. */
export type ContractField =
  | "ProviderName"
  | "PlanName"
  | "ContractNumber"
  | "MonthlyCost"
  | "StartDate"
  | "EndDate"
  | "DiscountEndDate"
  | "MonthlyCostAfterDiscount"
  | "TerminationFee"
  | "TerminationTerms";

/** Patvirtinimas (su pataisymais) arba atmetimas. `result` – be `confidence` ir `uncertainFields`. */
export type ReviewExtractionRequest =
  | {
      action: "Confirm";
      result: Omit<ExtractionResult, "confidence" | "uncertainFields">;
      applyToContract?: ContractField[];
    }
  | { action: "Reject" };

export interface ExtractionCapabilities {
  enabled: boolean;
  categories: ContractCategory[];
}

export interface ContractDetail {
  contract: Contract;
  provider: Provider | null;
  documents: ContractDocument[];
}

/** Teikėjas – `providerId` (iš katalogo) arba `providerName` (laisvas tekstas). */
export interface UpsertContractRequest {
  category: ContractCategory;
  providerId?: string | null;
  providerName?: string | null;
  planName?: string | null;
  contractNumber?: string | null;
  monthlyCost: number;
  startDate?: string | null;
  endDate?: string | null;
  discountEndDate?: string | null;
  /** Nurodoma tik kartu su `discountEndDate`. */
  monthlyCostAfterDiscount?: number | null;
  terminationFee?: number | null;
  terminationTerms?: string | null;
  notes?: string | null;
  subscriptionKind?: SubscriptionKind | null;
  billingCycle?: BillingCycle | null;
  usage?: UsageFrequency | null;
}

export interface CategoryExpense {
  category: ContractCategory;
  contractCount: number;
  monthlyTotal: number;
}

export interface MonthExpense {
  /** Pirmoji mėnesio diena (YYYY-MM-DD). */
  month: string;
  total: number;
}

export interface UpcomingPriceChange {
  contractId: string;
  category: ContractCategory;
  providerName: string;
  discountEndDate: string;
  daysUntilDiscountEnd: number;
  currentMonthlyCost: number;
  /** Kaina pasibaigus nuolaidai; null – nenurodyta. */
  newMonthlyCost: number | null;
}

/** Mėnesinių išlaidų suvestinė (`GET /contracts/summary`). */
export interface ExpenseSummary {
  contractCount: number;
  monthlyTotal: number;
  monthlyTotalAfterDiscounts: number;
  /** Artimiausių 12 mėn. prognozė (`months` suma). */
  nextYearTotal: number;
  expiringSoonCount: number;
  expiredCount: number;
  byCategory: CategoryExpense[];
  months: MonthExpense[];
  upcomingPriceChanges: UpcomingPriceChange[];
}

export interface ContractListParams {
  category?: ContractCategory;
  search?: string;
}

/** Elektros kainodara: fiksuota, biržos, visuomeninis (reguliuojamas) tiekimas. */
export type ElectricityPricing = "Fixed" | "Exchange" | "Regulated";

export type InternetTechnology = "Fiber" | "Cable" | "Mobile" | "Other";

/** Teikėjas administravimo sąraše. */
export interface AdminProvider {
  id: string;
  name: string;
  categories: ContractCategory[];
  website: string | null;
  isActive: boolean;
  planCount: number;
  contractCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface UpsertProviderRequest {
  name: string;
  categories: ContractCategory[];
  website?: string | null;
  isActive: boolean;
}

/** Plano kaina laikotarpiui. Sumos su PVM; elektrai – galutinė su persiuntimu. */
export interface PlanPriceVersion {
  id: string;
  servicePlanId: string;
  validFrom: string;
  /** Paskutinė galiojimo diena (imtinai); null – neribotai. */
  validTo: string | null;
  monthlyFee: number;
  energyPricePerKwh: number | null;
  discountedMonthlyFee: number | null;
  discountMonths: number | null;
  oneTimeFee: number | null;
  sourceUrl: string;
  checkedAt: string;
  notes: string | null;
  updatedAt: string;
}

export type UpsertPlanPriceVersionRequest = Omit<PlanPriceVersion, "id" | "servicePlanId" | "updatedAt">;

/** Katalogo planas (pasiūlymas). */
export interface ServicePlan {
  id: string;
  providerId: string;
  providerName: string;
  category: ContractCategory;
  name: string;
  description: string | null;
  sourceUrl: string;
  isActive: boolean;
  /** Nuo / iki kada pasiūlymą galima užsisakyti. */
  availableFrom: string | null;
  availableUntil: string | null;
  /** 0 – be įsipareigojimo; null – nežinoma. */
  contractTermMonths: number | null;
  earlyTerminationFee: number | null;
  newCustomersOnly: boolean;
  /** Tuščias – visa Lietuva. */
  regions: string[];
  requiresAvailabilityCheck: boolean;
  electricityPricing: ElectricityPricing | null;
  priceFixedMonths: number | null;
  maxAnnualConsumptionKwh: number | null;
  dataGb: number | null;
  dataUnlimited: boolean;
  minutesUnlimited: boolean;
  downloadMbps: number | null;
  internetTechnology: InternetTechnology | null;
  notes: string | null;
  /** Šiandien galiojanti (ar artimiausia būsima) kaina. */
  currentPrice: PlanPriceVersion | null;
  lastCheckedAt: string | null;
  priceVersionCount: number;
  updatedAt: string;
}

export interface ServicePlanDetail {
  plan: ServicePlan;
  /** Naujausios pirmos. */
  priceVersions: PlanPriceVersion[];
}

export type UpsertServicePlanRequest = Omit<
  ServicePlan,
  "id" | "providerName" | "currentPrice" | "lastCheckedAt" | "priceVersionCount" | "updatedAt"
>;

/** Palyginimo kriterijai; visi neprivalomi. */
export interface RecommendationCriteria {
  monthlyKwh?: number | null;
  minDataGb?: number | null;
  requireUnlimitedData?: boolean;
  minDownloadMbps?: number | null;
  /** 0 – tik be įsipareigojimo. */
  maxContractTermMonths?: number | null;
  electricityPricing?: ElectricityPricing[] | null;
  /** Nenurodžius – nuo kito mėnesio pradžios. */
  switchDate?: string | null;
}

export interface CalculationAssumptions {
  calculatedOn: string;
  switchDate: string;
  periodStart: string;
  months: number;
  monthlyKwh: number | null;
  monthlyKwhSource: "user" | "default" | null;
  currentMonthlyCost: number;
  currentMonthlyCostAfterDiscount: number | null;
  currentDiscountEndDate: string | null;
  currentContractEndDate: string | null;
  terminationFeeApplied: boolean;
  switchingFee: number;
  pricesIncludeVat: boolean;
  notes: string[];
}

export interface MonthCost {
  /** Mėnesio pirmoji diena. */
  month: string;
  amount: number;
}

export interface OfferCostBreakdown {
  months: MonthCost[];
  monthlyFees: number;
  energy: number;
  discounts: number;
  oneTimeFees: number;
  /** Dabartinės sutarties nutraukimo mokestis. */
  switchingFee: number;
  total: number;
  priceVersionIds: string[];
  extrapolatedMonths: string[];
}

export interface OfferComparison {
  planId: string;
  providerId: string;
  providerName: string;
  planName: string;
  description: string | null;
  sourceUrl: string;
  priceSourceUrl: string;
  priceCheckedAt: string;
  contractTermMonths: number | null;
  earlyTerminationFee: number | null;
  newCustomersOnly: boolean;
  electricityPricing: ElectricityPricing | null;
  priceFixedMonths: number | null;
  dataGb: number | null;
  dataUnlimited: boolean;
  minutesUnlimited: boolean;
  downloadMbps: number | null;
  internetTechnology: InternetTechnology | null;
  notes: string | null;
  monthlyFee: number;
  energyPricePerKwh: number | null;
  oneTimeFee: number | null;
  cost: OfferCostBreakdown;
  /** Dabartinė kaina − pasiūlymo kaina; neigiamas – brangiau. */
  savings: number;
  savingsPercent: number;
  warnings: string[];
}

export interface ExcludedOffer {
  planId: string;
  providerName: string;
  planName: string;
  reasons: string[];
}

export interface Recommendation {
  id: string;
  contractId: string;
  category: ContractCategory;
  currentProviderName: string;
  currentPlanName: string | null;
  createdAt: string;
  periodStart: string;
  months: number;
  currentCost: number;
  bestSavings: number | null;
  eligibleCount: number;
  criteria: RecommendationCriteria;
  assumptions: CalculationAssumptions;
  current: { months: MonthCost[]; total: number };
  /** Pigiausi pirmi (klientui – be administratoriaus paslėptų). */
  offers: OfferComparison[];
  excluded: ExcludedOffer[];
  origin: RecommendationOrigin;
  status: RecommendationStatus;
  /** Kada administratorius išsiuntė klientui. */
  sentAt: string | null;
  /** Administratoriaus komentaras klientui. */
  adminNote: string | null;
  /** Administratoriaus rekomenduojamas pasiūlymas. */
  recommendedPlanId: string | null;
}

export type RecommendationOrigin = "Customer" | "Admin";
export type RecommendationStatus = "Draft" | "Sent";

export interface RecommendationSummary {
  id: string;
  contractId: string;
  category: ContractCategory;
  createdAt: string;
  periodStart: string;
  months: number;
  currentCost: number;
  bestSavings: number | null;
  eligibleCount: number;
  origin: RecommendationOrigin;
  sentAt: string | null;
}

// --- Administratoriaus rekomendacijos (ADM-04) ---

export interface AdminRecommendationListItem {
  id: string;
  householdId: string;
  householdName: string;
  contractId: string;
  category: ContractCategory;
  currentProviderName: string;
  currentPlanName: string | null;
  origin: RecommendationOrigin;
  status: RecommendationStatus;
  createdAt: string;
  sentAt: string | null;
  currentCost: number;
  bestSavings: number | null;
  eligibleCount: number;
  recommendedOffer: string | null;
}

export interface AdminRecommendation {
  /** Visi pasiūlymai, ir paslėpti. */
  recommendation: Recommendation;
  householdId: string;
  householdName: string;
  /** Dabartiniai sutarties duomenys (documentCount čia neskaičiuojamas). */
  contract: Contract | null;
  hiddenPlanIds: string[];
  createdByName: string | null;
  reviewedByName: string | null;
  /** Iki kada skaičiavimas galioja (vėliau prieš siunčiant – perskaičiuoti). */
  validUntil: string;
  canEdit: boolean;
}

export interface AdminUpdateRecommendationRequest {
  recommendedPlanId: string | null;
  hiddenPlanIds: string[];
  adminNote: string | null;
}

// --- Apžvalga ir klientai (ADM-01, ADM-02) ---

export interface AdminDashboard {
  households: number;
  newHouseholds: number;
  users: number;
  contracts: number;
  contractsByCategory: { category: ContractCategory; count: number }[];
  contractsExpiringSoon: number;
  monthlySpend: number;
  documents: number;
  extractionsToVerify: number;
  switchRequests: number;
  openSwitchRequests: number;
  switchRequestsByStatus: { status: SwitchRequestStatus; count: number }[];
  recommendationDrafts: number;
  recommendationsSent: number;
  activePlans: number;
  plansWithStalePrices: number;
  completedSwitches: number;
  expectedSavings: number;
  completedWithActualSavings: number;
  actualAnnualSavings: number;
  serviceFees: number;
  serviceFeesUnpaid: number;
  periodDays: number;
  stalePriceDays: number;
}

export interface AdminHouseholdListItem {
  id: string;
  name: string;
  city: string | null;
  memberCount: number;
  ownerName: string | null;
  ownerEmail: string | null;
  contractCount: number;
  monthlySpend: number;
  documentCount: number;
  openSwitchRequests: number;
  createdAt: string;
}

export interface AdminHouseholdList {
  items: AdminHouseholdListItem[];
  total: number;
}

export interface AdminHousehold {
  id: string;
  name: string;
  city: string | null;
  residentCount: number | null;
  renewalReminderDays: number;
  createdAt: string;
  members: AdminUser[];
  contracts: Contract[];
  documents: ContractDocument[];
  switchRequests: SwitchRequestListItem[];
  recommendations: AdminRecommendationListItem[];
}

/** RFC 9457 Problem Details – visų API klaidų formatas. */
// --- Keitimo užklausos („Sutvarkyk už mane“) ---

export type SwitchRequestStatus = "New" | "Reviewing" | "AwaitingCustomer" | "InProgress" | "Completed" | "Cancelled";
export type SwitchRequestActor = "Customer" | "Admin";
export type AuthorizationType = "SwitchMandate" | "DataSharing";

export interface SwitchPreviewRequest {
  recommendationId: string;
  planId: string;
}

export interface CreateSwitchRequest extends SwitchPreviewRequest {
  summaryConfirmed: boolean;
  consentVersion: string;
  consents: AuthorizationType[];
  contactPhone: string | null;
  note: string | null;
}

export interface SwitchFee {
  label: string;
  amount: number;
  /** Ar įskaičiuotas į galutinę kainą per laikotarpį. */
  includedInTotal: boolean;
  note: string | null;
}

export interface SwitchConsent {
  type: AuthorizationType;
  title: string;
  text: string;
}

/** Galutinė suvestinė prieš patvirtinimą. */
export interface SwitchSummary {
  recommendationId: string;
  planId: string;
  contractId: string;
  category: ContractCategory;
  currentProviderName: string;
  currentPlanName: string | null;
  contractNumber: string | null;
  newProviderName: string;
  newPlanName: string;
  sourceUrl: string;
  priceCheckedAt: string;
  switchDate: string;
  periodStart: string;
  months: number;
  monthlyFee: number;
  energyPricePerKwh: number | null;
  monthlyKwh: number | null;
  firstMonthCost: number;
  newCost: number;
  currentCost: number;
  savings: number;
  savingsPercent: number;
  fees: SwitchFee[];
  oneTimeFeesTotal: number;
  terms: string[];
  warnings: string[];
  calculatedAt: string;
  validUntil: string;
  consentVersion: string;
  consents: SwitchConsent[];
}

export interface SwitchStatusChange {
  id: string;
  fromStatus: SwitchRequestStatus | null;
  toStatus: SwitchRequestStatus;
  note: string | null;
  actor: SwitchRequestActor;
  createdAt: string;
}

export interface CustomerAuthorization {
  id: string;
  type: AuthorizationType;
  title: string;
  textVersion: string;
  text: string;
  grantedByName: string;
  grantedAt: string;
  revokedAt: string | null;
  revocationReason: string | null;
  /** Tik administratoriui. */
  grantedByEmail: string | null;
  ipAddress: string | null;
  userAgent: string | null;
}

export interface SwitchRequestListItem {
  id: string;
  contractId: string | null;
  category: ContractCategory;
  status: SwitchRequestStatus;
  currentProviderName: string;
  currentPlanName: string | null;
  newProviderName: string;
  newPlanName: string;
  switchDate: string;
  newCost: number;
  savings: number;
  months: number;
  createdAt: string;
  updatedAt: string;
  lastNote: string | null;
  householdName: string | null;
}

export interface SwitchRequest {
  id: string;
  contractId: string | null;
  servicePlanId: string | null;
  status: SwitchRequestStatus;
  contactPhone: string | null;
  customerNote: string | null;
  createdAt: string;
  updatedAt: string;
  summaryConfirmedAt: string;
  completedAt: string | null;
  cancelledAt: string | null;
  summary: SwitchSummary;
  history: SwitchStatusChange[];
  authorizations: CustomerAuthorization[];
  canCancel: boolean;
  canReply: boolean;
}

export interface AdminSwitchRequest {
  request: SwitchRequest;
  householdId: string;
  householdName: string;
  householdCity: string | null;
  createdByName: string | null;
  createdByEmail: string | null;
  nextStatuses: SwitchRequestStatus[];
  /** Vidinės pastabos (naujausios pirmos) – klientas nemato. */
  internalNotes: SwitchNote[];
  outcome: SwitchOutcome;
}

export interface SwitchNote {
  id: string;
  authorName: string;
  text: string;
  createdAt: string;
}

/** Užbaigto keitimo rezultatas (ADM-06). */
export interface SwitchOutcome {
  expectedSavings: number;
  expectedMonths: number;
  actualSavings: number | null;
  actualSavingsMonths: number | null;
  actualAnnualSavings: number | null;
  actualSavingsNote: string | null;
  actualSavingsRecordedAt: string | null;
  serviceFee: number | null;
  serviceFeeNote: string | null;
  serviceFeePaidOn: string | null;
  serviceFeeRecordedAt: string | null;
  canRecord: boolean;
}

export interface AdminSwitchOutcomeRequest {
  actualSavings: number | null;
  actualSavingsMonths: number | null;
  actualSavingsNote: string | null;
  serviceFee: number | null;
  serviceFeeNote: string | null;
  serviceFeePaidOn: string | null;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
  [key: string]: unknown;
}
