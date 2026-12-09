import { api } from "./client";
import type {
  Contract,
  ContractCategory,
  ContractDetail,
  ContractListParams,
  ExpenseSummary,
  Provider,
  UpsertContractRequest,
} from "./types";

const base = (householdId: string) => `/api/households/${householdId}/contracts`;

export const contractsApi = {
  list: (householdId: string, params: ContractListParams = {}) => {
    const query = new URLSearchParams();
    if (params.category) query.set("category", params.category);
    if (params.search) query.set("search", params.search);
    const qs = query.toString();
    return api.get<Contract[]>(`${base(householdId)}${qs ? `?${qs}` : ""}`);
  },
  summary: (householdId: string) => api.get<ExpenseSummary>(`${base(householdId)}/summary`),
  get: (householdId: string, contractId: string) => api.get<ContractDetail>(`${base(householdId)}/${contractId}`),
  create: (householdId: string, request: UpsertContractRequest) => api.post<Contract>(base(householdId), request),
  update: (householdId: string, contractId: string, request: UpsertContractRequest) =>
    api.put<Contract>(`${base(householdId)}/${contractId}`, request),
  delete: (householdId: string, contractId: string) => api.delete(`${base(householdId)}/${contractId}`),
};

export const providersApi = {
  /** Aktyvūs katalogo teikėjai; su `category` – tik tą paslaugą teikiantys. */
  list: (category?: ContractCategory) =>
    api.get<Provider[]>(`/api/providers${category ? `?category=${category}` : ""}`),
};
