import type { Metadata } from "next";

import { RequireAuth } from "@/components/auth/route-guards";
import { AdminNav } from "./admin-nav";
import { MfaGate } from "./mfa-gate";

export const metadata: Metadata = { title: "Administravimas" };

/** /admin/* – tik Admin vaidmeniui (backend'as tikrina tą patį per „Admin“ politiką). */
export default function AdminLayout({ children }: LayoutProps<"/admin">) {
  return (
    <RequireAuth role="Admin">
      <MfaGate>
        <div className="grid gap-6">
          <AdminNav />
          {children}
        </div>
      </MfaGate>
    </RequireAuth>
  );
}
