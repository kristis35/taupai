import { api } from "./client";
import type {
  ChangePasswordRequest,
  LoginRequest,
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

  login: async (request: LoginRequest): Promise<User> =>
    (await api.post<SessionResponse>("/api/auth/login", request, { auth: false })).user,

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
