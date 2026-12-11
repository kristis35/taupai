import type { Metadata } from "next";

import type { SwitchRequestStatus } from "@/lib/api";
import { SWITCH_STATUSES } from "@/lib/switching/format";
import { AdminSwitchRequests } from "./admin-switch-requests";

export const metadata: Metadata = { title: "Keitimo užklausos" };

export default async function AdminSwitchRequestsPage({ searchParams }: PageProps<"/admin/switch-requests">) {
  const { status } = await searchParams;
  const initial = SWITCH_STATUSES.find((s) => s === status) as SwitchRequestStatus | undefined;
  return <AdminSwitchRequests key={initial ?? ""} initialStatus={initial} />;
}
