import { api, apiBlob, apiFetch } from "./client";
import type {
  ChangePasswordRequest,
  LoginRequest,
  MfaChallenge,
  MfaRecoveryCodes,
  MfaSetup,
  MfaStatus,
  RegisterRequest,
  ResetPasswordRequest,
  SessionResponse,
  UpdateProfileRequest,
  User,
} from "./types";

/** Sesija laikoma backend'o nustatytuose HttpOnly slapukuose – čia jokių žetonų nesaugome. */
export const authApi = {
  register: async (request: RegisterRequest): Promise<User> =>
    (await api.post<SessionResponse>("/api/auth/register", request, { auth: false })).user,

  /** Vartotojas arba, jei įjungtas MFA, iššūkis – tada reikia {@link authApi.verifyMfa}. */
  login: async (request: LoginRequest): Promise<User | MfaChallenge> => {
    const response = await api.post<SessionResponse | MfaChallenge>("/api/auth/login", request, { auth: false });
    return "user" in response ? response.user : response;
  },

  /** Antrasis prisijungimo žingsnis: kodas iš programėlės arba atsarginis kodas. */
  verifyMfa: async (code: string): Promise<User> =>
    (await api.post<SessionResponse>("/api/auth/mfa/verify", { code }, { auth: false })).user,

  mfaStatus: () => api.get<MfaStatus>("/api/auth/mfa"),
  beginMfaSetup: () => api.post<MfaSetup>("/api/auth/mfa/setup"),
  enableMfa: (code: string) => api.post<MfaRecoveryCodes>("/api/auth/mfa/enable", { code }),
  disableMfa: async (password: string, code: string): Promise<User> =>
    (await api.post<SessionResponse>("/api/auth/mfa/disable", { password, code })).user,
  regenerateRecoveryCodes: (code: string) => api.post<MfaRecoveryCodes>("/api/auth/mfa/recovery-codes", { code }),

  logout: () => api.post("/api/auth/logout", undefined, { auth: false }).catch(() => undefined),

  /** Prisijungęs vartotojas; pasibaigus prieigos žetonui sesija automatiškai pratęsiama. 401 – neprisijungęs. */
  me: () => api.get<User>("/api/auth/me"),

  forgotPassword: (email: string) => api.post("/api/auth/forgot-password", { email }, { auth: false }),

  resetPassword: (request: ResetPasswordRequest) =>
    api.post("/api/auth/reset-password", request, { auth: false }),

  updateProfile: (request: UpdateProfileRequest) => api.put<User>("/api/auth/me", request),

  /** Kitos sesijos atjungiamos; šiai backend'as nustato naujus slapukus. */
  changePassword: async (request: ChangePasswordRequest): Promise<User> =>
    (await api.post<SessionResponse>("/api/auth/change-password", request)).user,
};

/** Duomenų subjekto teisės: duomenų kopija, paskyros ištrynimas, sąlygų sutikimas. */
export const accountApi = {
  /** Visi paskyros ir namų ūkio duomenys JSON faile. */
  exportData: () => apiBlob("/api/account/export"),

  /** Negrįžtamai ištrina paskyrą (savininkui – visą namų ūkį). */
  deleteAccount: (password: string) => apiFetch<void>("/api/account", { method: "DELETE", body: { password } }),

  acceptTerms: () => api.post<User>("/api/account/accept-terms"),
};
