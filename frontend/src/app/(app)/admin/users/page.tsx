import type { Metadata } from "next";

import { AdminUsers } from "./admin-users";

export const metadata: Metadata = { title: "Vartotojai" };

export default function AdminUsersPage() {
  return <AdminUsers />;
}
