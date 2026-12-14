import type { Metadata } from "next";

import { AdminBilling } from "./admin-billing";

export const metadata: Metadata = { title: "Sąskaitos – administravimas" };

export default function AdminBillingPage() {
  return <AdminBilling />;
}
