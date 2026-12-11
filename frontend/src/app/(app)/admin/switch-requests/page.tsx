import type { Metadata } from "next";

import { AdminSwitchRequests } from "./admin-switch-requests";

export const metadata: Metadata = { title: "Keitimo užklausos" };

export default function AdminSwitchRequestsPage() {
  return <AdminSwitchRequests />;
}
