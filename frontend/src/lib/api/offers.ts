import { api } from "./client";
import type {
  AdminProvider,
  ContractCategory,
  PlanPriceVersion,
  Recommendation,
  RecommendationCriteria,
  RecommendationSummary,
  ServicePlan,
  ServicePlanDetail,
  UpsertPlanPriceVersionRequest,
  UpsertProviderRequest,
  UpsertServicePlanRequest,
} from "./types";

/** Pasiūlymų katalogo administravimas (tik Admin). */
export const offerAdminApi = {
  providers: () => api.get<AdminProvider[]>("/api/admin/providers"),
  createProvider: (request: UpsertProviderRequest) => api.post<AdminProvider>("/api/admin/providers", request),
  updateProvider: (id: string, request: UpsertProviderRequest) =>
    api.put<AdminProvider>(`/api/admin/providers/${id}`, request),
  deleteProvider: (id: string) => api.delete(`/api/admin/providers/${id}`),

  plans: (params: { category?: ContractCategory; providerId?: string } = {}) => {
    const query = new URLSearchParams();
    if (params.category) query.set("category", params.category);
    if (params.providerId) query.set("providerId", params.providerId);
    const qs = query.toString();
    return api.get<ServicePlan[]>(`/api/admin/plans${qs ? `?${qs}` : ""}`);
  },
  plan: (id: string) => api.get<ServicePlanDetail>(`/api/admin/plans/${id}`),
  createPlan: (request: UpsertServicePlanRequest) => api.post<ServicePlanDetail>("/api/admin/plans", request),
  updatePlan: (id: string, request: UpsertServicePlanRequest) =>
    api.put<ServicePlanDetail>(`/api/admin/plans/${id}`, request),
  deletePlan: (id: string) => api.delete(`/api/admin/plans/${id}`),

  addPrice: (planId: string, request: UpsertPlanPriceVersionRequest) =>
    api.post<PlanPriceVersion>(`/api/admin/plans/${planId}/prices`, request),
  updatePrice: (id: string, request: UpsertPlanPriceVersionRequest) =>
    api.put<PlanPriceVersion>(`/api/admin/prices/${id}`, request),
  deletePrice: (id: string) => api.delete(`/api/admin/prices/${id}`),
};

const base = (householdId: string, contractId: string) =>
  `/api/households/${householdId}/contracts/${contractId}/recommendations`;

/** Pigesnių pasiūlymų palyginimai sutarčiai. */
export const recommendationsApi = {
  create: (householdId: string, contractId: string, criteria: RecommendationCriteria) =>
    api.post<Recommendation>(base(householdId, contractId), criteria),
  list: (householdId: string, contractId: string) => api.get<RecommendationSummary[]>(base(householdId, contractId)),
  get: (householdId: string, contractId: string, id: string) =>
    api.get<Recommendation>(`${base(householdId, contractId)}/${id}`),
};
