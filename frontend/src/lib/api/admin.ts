import { api } from "./client";
import type { AdminUser, AdminUserList, UserRole } from "./types";

/** Tik Admin vaidmeniui; kitiems backend'as grąžina 403. */
export const adminApi = {
  users: (params: { search?: string; skip?: number; take?: number } = {}) => {
    const query = new URLSearchParams();
    if (params.search) query.set("search", params.search);
    if (params.skip) query.set("skip", String(params.skip));
    if (params.take) query.set("take", String(params.take));
    const qs = query.toString();
    return api.get<AdminUserList>(`/api/admin/users${qs ? `?${qs}` : ""}`);
  },
  setRole: (userId: string, role: UserRole) => api.put<AdminUser>(`/api/admin/users/${userId}/role`, { role }),
};
