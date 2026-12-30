import { api } from "./client";
import type {
  AdminAnalytics,
  AdminInvoiceList,
  BillingOverview,
  BillingSettings,
  Invitation,
  InvitationLookup,
  Invoice,
  InvoiceStatus,
  HouseholdAnalytics,
  MarketPrice,
  MonthlyReport,
  MonthlyReportListItem,
  PriceImportRun,
  PriceProposal,
  PriceProposalStatus,
  PriceSource,
  SavingsInvoicePreview,
  SubscriptionAnalysisResponse,
  ContractCancellation,
  TestCheckout,
  UpdateBillingSettingsRequest,
  UpsertPriceSourceRequest,
} from "./next-types";
import type { HouseholdMember, HouseholdRole, SessionResponse, UsageFrequency } from "./types";

/** NEXT-02: namų ūkio nariai ir kvietimai. */
export const membersApi = {
  invitations: (householdId: string) => api.get<Invitation[]>(`/api/households/${householdId}/invitations`),
  invite: (householdId: string, email: string, role: HouseholdRole) =>
    api.post<Invitation>(`/api/households/${householdId}/invitations`, { email, role }),
  revoke: (householdId: string, invitationId: string) =>
    api.delete(`/api/households/${householdId}/invitations/${invitationId}`),
  changeRole: (householdId: string, memberId: string, role: HouseholdRole) =>
    api.put<HouseholdMember>(`/api/households/${householdId}/members/${memberId}`, { role }),
  /** Savininkas pašalina narį; savo ID – išeiti iš namų ūkio. */
  remove: (householdId: string, memberId: string) => api.delete(`/api/households/${householdId}/members/${memberId}`),
  lookup: (token: string) => api.post<InvitationLookup>("/api/invitations/lookup", { token }, { auth: false }),
  accept: async (token: string) => (await api.post<SessionResponse>("/api/invitations/accept", { token })).user,
};

/** NEXT-01: mokėjimai. */
export const billingApi = {
  overview: () => api.get<BillingOverview>("/api/billing"),
  invoice: (id: string) => api.get<Invoice>(`/api/billing/invoices/${id}`),
  pay: (id: string) => api.post<{ paymentId: string; redirectUrl: string }>(`/api/billing/invoices/${id}/pay`),
  subscribe: () => api.post<Invoice>("/api/billing/subscription"),
  unsubscribe: () => api.delete("/api/billing/subscription"),
  testCheckout: (paymentId: string) => api.get<TestCheckout>(`/api/billing/test-checkout/${paymentId}`),
  completeTestCheckout: (paymentId: string, success: boolean) =>
    api.post<TestCheckout>(`/api/billing/test-checkout/${paymentId}`, { success }),
};

export const adminBillingApi = {
  settings: () => api.get<BillingSettings>("/api/admin/billing/settings"),
  updateSettings: (request: UpdateBillingSettingsRequest) =>
    api.put<BillingSettings>("/api/admin/billing/settings", request),
  invoices: (params: { status?: InvoiceStatus; search?: string } = {}) => {
    const q = new URLSearchParams();
    if (params.status) q.set("status", params.status);
    if (params.search) q.set("search", params.search);
    return api.get<AdminInvoiceList>(`/api/admin/invoices${q.size ? `?${q}` : ""}`);
  },
  invoice: (id: string) => api.get<Invoice>(`/api/admin/invoices/${id}`),
  markPaid: (id: string, paidOn: string, paidVia: string) =>
    api.post<Invoice>(`/api/admin/invoices/${id}/mark-paid`, { paidOn, paidVia }),
  cancel: (id: string, reason: string) => api.post<Invoice>(`/api/admin/invoices/${id}/cancel`, { reason }),
  savingsInvoicePreview: (switchRequestId: string) =>
    api.get<SavingsInvoicePreview>(`/api/admin/switch-requests/${switchRequestId}/invoice`),
  issueSavingsInvoice: (switchRequestId: string) =>
    api.post<Invoice>(`/api/admin/switch-requests/${switchRequestId}/invoice`),
};

/** NEXT-03: TV ir prenumeratos. */
export const subscriptionsApi = {
  analysis: (householdId: string) =>
    api.get<SubscriptionAnalysisResponse>(`/api/households/${householdId}/subscriptions/analysis`),
  setUsage: (householdId: string, contractId: string, usage: UsageFrequency) =>
    api.put(`/api/households/${householdId}/contracts/${contractId}/usage`, { usage }),
  cancel: (householdId: string, contractId: string, reason: string | null, cancelledOn?: string) =>
    api.post<ContractCancellation>(`/api/households/${householdId}/contracts/${contractId}/cancel`, {
      reason,
      cancelledOn,
    }),
  undoCancellation: (householdId: string, cancellationId: string) =>
    api.delete(`/api/households/${householdId}/cancellations/${cancellationId}`),
};

/** NEXT-05: sutaupymai ir ataskaitos. */
export const analyticsApi = {
  household: (householdId: string) => api.get<HouseholdAnalytics>(`/api/households/${householdId}/analytics`),
  reports: (householdId: string) => api.get<MonthlyReportListItem[]>(`/api/households/${householdId}/reports`),
  report: (householdId: string, month: string) =>
    api.get<MonthlyReport>(`/api/households/${householdId}/reports/${month}`),
  current: (householdId: string) => api.get<MonthlyReport>(`/api/households/${householdId}/reports/current`),
  admin: () => api.get<AdminAnalytics>("/api/admin/analytics"),
  generateReports: () => api.post<{ generated: number }>("/api/admin/analytics/generate-reports"),
};

/** NEXT-04: kainų šaltiniai. */
export const priceSourcesApi = {
  list: () => api.get<PriceSource[]>("/api/admin/price-sources"),
  create: (request: UpsertPriceSourceRequest) => api.post<PriceSource>("/api/admin/price-sources", request),
  update: (id: string, request: UpsertPriceSourceRequest) =>
    api.put<PriceSource>(`/api/admin/price-sources/${id}`, request),
  remove: (id: string) => api.delete(`/api/admin/price-sources/${id}`),
  runs: (id: string) => api.get<PriceImportRun[]>(`/api/admin/price-sources/${id}/runs`),
  run: (id: string) => api.post<PriceImportRun>(`/api/admin/price-sources/${id}/run`),
  proposals: (status?: PriceProposalStatus) =>
    api.get<PriceProposal[]>(`/api/admin/price-sources/proposals${status ? `?status=${status}` : ""}`),
  apply: (id: string) => api.post<PriceProposal>(`/api/admin/price-sources/proposals/${id}/apply`),
  reject: (id: string) => api.post<PriceProposal>(`/api/admin/price-sources/proposals/${id}/reject`),
  marketPrices: () => api.get<MarketPrice[]>("/api/admin/price-sources/market-prices"),
};
