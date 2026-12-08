import { api } from "./client";
import type { Household, HouseholdMember, UpdateHouseholdRequest } from "./types";

export const householdsApi = {
  mine: () => api.get<Household>("/api/households/me"),
  get: (id: string) => api.get<Household>(`/api/households/${id}`),
  /** Tik namų ūkio savininkas (Owner); kitiems – 403. */
  update: (id: string, request: UpdateHouseholdRequest) => api.put<Household>(`/api/households/${id}`, request),
  members: (id: string) => api.get<HouseholdMember[]>(`/api/households/${id}/members`),
};
