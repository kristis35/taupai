import { api } from "./client";
import type {
  AdminSwitchOutcomeRequest,
  AdminSwitchRequest,
  CreateSwitchRequest,
  SwitchPreviewRequest,
  SwitchRequest,
  SwitchRequestListItem,
  SwitchRequestStatus,
  SwitchSummary,
} from "./types";

const base = (householdId: string) => `/api/households/${householdId}/switch-requests`;

/** „Sutvarkyk už mane“ – teikėjo keitimo užklausos. */
export const switchRequestsApi = {
  preview: (householdId: string, request: SwitchPreviewRequest) =>
    api.post<SwitchSummary>(`${base(householdId)}/preview`, request),
  create: (householdId: string, request: CreateSwitchRequest) => api.post<SwitchRequest>(base(householdId), request),
  list: (householdId: string, contractId?: string) =>
    api.get<SwitchRequestListItem[]>(`${base(householdId)}${contractId ? `?contractId=${contractId}` : ""}`),
  get: (householdId: string, id: string) => api.get<SwitchRequest>(`${base(householdId)}/${id}`),
  cancel: (householdId: string, id: string, reason: string | null) =>
    api.post<SwitchRequest>(`${base(householdId)}/${id}/cancel`, { reason }),
  reply: (householdId: string, id: string, message: string) =>
    api.post<SwitchRequest>(`${base(householdId)}/${id}/reply`, { message }),
};

/** Keitimo užklausų tvarkymas (tik Admin). */
export const adminSwitchRequestsApi = {
  list: (status?: SwitchRequestStatus) =>
    api.get<SwitchRequestListItem[]>(`/api/admin/switch-requests${status ? `?status=${status}` : ""}`),
  get: (id: string) => api.get<AdminSwitchRequest>(`/api/admin/switch-requests/${id}`),
  changeStatus: (id: string, status: SwitchRequestStatus, note: string | null) =>
    api.post<AdminSwitchRequest>(`/api/admin/switch-requests/${id}/status`, { status, note }),
  /** Vidinė pastaba (klientas nemato). */
  addNote: (id: string, text: string) => api.post<AdminSwitchRequest>(`/api/admin/switch-requests/${id}/notes`, { text }),
  /** Faktinis sutaupymas ir paslaugos mokestis (tik užbaigtai užklausai). */
  recordOutcome: (id: string, request: AdminSwitchOutcomeRequest) =>
    api.put<AdminSwitchRequest>(`/api/admin/switch-requests/${id}/outcome`, request),
};
