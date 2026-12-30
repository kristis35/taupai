export { api, apiBlob, apiFetch, ApiError, onSessionExpired, refreshSession } from "./client";
export { accountApi, authApi } from "./auth";
export { householdsApi } from "./households";
export { adminApi, adminRecommendationsApi } from "./admin";
export { contractsApi, providersApi } from "./contracts";
export { documentsApi, DOCUMENT_ACCEPT, DOCUMENT_CONTENT_TYPES } from "./documents";
export { offerAdminApi, recommendationsApi } from "./offers";
export { adminSwitchRequestsApi, switchRequestsApi } from "./switch-requests";
export type * from "./types";
export type * from "./next-types";
export { adminBillingApi, analyticsApi, billingApi, membersApi, priceSourcesApi, subscriptionsApi } from "./next";

import { api } from "./client";

export interface HealthReport {
  status: "Healthy" | "Degraded" | "Unhealthy";
  totalDurationMs: number;
  checks: Record<string, { status: string; durationMs: number; description: string | null; error: string | null }>;
}

export const healthApi = {
  ready: () => api.get<HealthReport>("/health/ready", { auth: false }),
};
