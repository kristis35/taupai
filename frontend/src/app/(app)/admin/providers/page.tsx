import type { Metadata } from "next";

import { AdminProviders } from "./admin-providers";

export const metadata: Metadata = { title: "Teikėjai" };

export default function AdminProvidersPage() {
  return <AdminProviders />;
}
