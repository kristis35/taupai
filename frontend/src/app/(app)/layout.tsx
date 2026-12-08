import { RequireAuth } from "@/components/auth/route-guards";
import { AppShell } from "@/components/layout/app-shell";

/** Visi šios grupės maršrutai (/dashboard, /settings, /admin) reikalauja prisijungimo. */
export default function ProtectedLayout({ children }: LayoutProps<"/">) {
  return (
    <RequireAuth>
      <AppShell>{children}</AppShell>
    </RequireAuth>
  );
}
