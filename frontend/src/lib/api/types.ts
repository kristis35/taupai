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
}

/** Dokumento įkėlimas. `contractId` – neprivalomas susiejimas su sutartimi. */
export interface UploadDocumentRequest {
  file: File;
  type: DocumentType;
  contractId?: string | null;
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
  notes?: string | null;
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
