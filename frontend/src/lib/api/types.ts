/** Backend'o DTO atitikmenys (backend/src/SaskaituAgentas.Api/Dtos). */

/** Sistemos vaidmuo. */
export type UserRole = "Customer" | "Admin";

/** Vaidmuo namų ūkyje. */
export type HouseholdRole = "Owner" | "Member";

export interface User {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
  householdId: string;
  householdRole: HouseholdRole;
  createdAt: string;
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
}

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

/** RFC 9457 Problem Details – visų API klaidų formatas. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
  [key: string]: unknown;
}
