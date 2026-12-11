import type { Metadata } from "next";

import { AdminClients } from "./admin-clients";

export const metadata: Metadata = { title: "Klientai" };

export default function AdminClientsPage() {
  return <AdminClients />;
}
