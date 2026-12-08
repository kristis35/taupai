import type { Metadata } from "next";

import { RequireAuth } from "@/components/auth/route-guards";

export const metadata: Metadata = { title: "Administravimas" };

/** /admin/* – tik Admin vaidmeniui (backend'as tikrina tą patį per „Admin“ politiką). */
export default function AdminLayout({ children }: LayoutProps<"/admin">) {
  return <RequireAuth role="Admin">{children}</RequireAuth>;
}
