import { Suspense } from "react";

import { FullPageSpinner, RequireAuth } from "@/components/auth/route-guards";
import { AppShell } from "@/components/layout/app-shell";

/**
 * Visi šios grupės maršrutai (/dashboard, /contracts, /settings, /admin) reikalauja prisijungimo.
 * `Suspense` reikalingas dinaminiams maršrutams (pvz. /contracts/[contractId]): ten `usePathname()` žinomas tik
 * užklausos metu. Statinis apvalkalas vis tiek būtų tik krovimo indikatorius, nes sesija tikrinama naršyklėje.
 */
export default function ProtectedLayout({ children }: LayoutProps<"/">) {
  return (
    <Suspense fallback={<FullPageSpinner />}>
      <RequireAuth>
        <AppShell>{children}</AppShell>
      </RequireAuth>
    </Suspense>
  );
}
