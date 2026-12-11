import { api, apiBlob } from "./client";
import type {
  AdminDashboard,
  AdminHousehold,
  AdminHouseholdList,
  AdminRecommendation,
  AdminRecommendationListItem,
  AdminUpdateRecommendationRequest,
  AdminUser,
  AdminUserList,
  RecommendationCriteria,
  RecommendationOrigin,
  RecommendationStatus,
  UserRole,
} from "./types";

function qs(params: Record<string, string | number | undefined>): string {
  const query = new URLSearchParams();
  for (const [key, value] of Object.entries(params))
    if (value !== undefined && value !== "") query.set(key, String(value));
  const s = query.toString();
  return s ? `?${s}` : "";
}

/** Tik Admin vaidmeniui; kitiems backend'as grąžina 403. */
export const adminApi = {
  users: (params: { search?: string; skip?: number; take?: number } = {}) =>
    api.get<AdminUserList>(
      `/api/admin/users${qs({ search: params.search, skip: params.skip || undefined, take: params.take })}`,
    ),
  setRole: (userId: string, role: UserRole) => api.put<AdminUser>(`/api/admin/users/${userId}/role`, { role }),

  /** Išjungia vartotojo MFA (prarastas telefonas) ir baigia visas jo sesijas. */
  resetMfa: (userId: string) => api.post<AdminUser>(`/api/admin/users/${userId}/mfa/reset`),

  dashboard: () => api.get<AdminDashboard>("/api/admin/dashboard"),
  households: (params: { search?: string; skip?: number; take?: number } = {}) =>
    api.get<AdminHouseholdList>(
      `/api/admin/households${qs({ search: params.search, skip: params.skip || undefined, take: params.take })}`,
    ),
  household: (id: string) => api.get<AdminHousehold>(`/api/admin/households/${id}`),
  /** Bet kurio namų ūkio dokumento turinys (prieiga žurnaluojama). */
  documentContent: (documentId: string, signal?: AbortSignal, download = false) =>
    apiBlob(`/api/admin/documents/${documentId}/content${download ? "?download=true" : ""}`, { signal }),
};

/** Rekomendacijų peržiūra ir tvirtinimas prieš siunčiant klientui (tik Admin). */
export const adminRecommendationsApi = {
  list: (params: { status?: RecommendationStatus; origin?: RecommendationOrigin; householdId?: string } = {}) =>
    api.get<AdminRecommendationListItem[]>(`/api/admin/recommendations${qs(params)}`),
  get: (id: string) => api.get<AdminRecommendation>(`/api/admin/recommendations/${id}`),
  create: (householdId: string, contractId: string, criteria?: RecommendationCriteria) =>
    api.post<AdminRecommendation>("/api/admin/recommendations", {
      householdId,
      contractId,
      criteria: criteria ?? null,
    }),
  recalculate: (id: string, criteria: RecommendationCriteria) =>
    api.post<AdminRecommendation>(`/api/admin/recommendations/${id}/recalculate`, criteria),
  update: (id: string, request: AdminUpdateRecommendationRequest) =>
    api.put<AdminRecommendation>(`/api/admin/recommendations/${id}`, request),
  send: (id: string) => api.post<AdminRecommendation>(`/api/admin/recommendations/${id}/send`),
  delete: (id: string) => api.delete(`/api/admin/recommendations/${id}`),
};
