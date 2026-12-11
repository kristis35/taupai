import type { Metadata } from "next";
import { Suspense } from "react";

import { AdminSwitchRequestDetail } from "./admin-switch-request-detail";

export const metadata: Metadata = { title: "Keitimo užklausa" };

export default function AdminSwitchRequestPage({ params }: PageProps<"/admin/switch-requests/[requestId]">) {
  return (
    <Suspense fallback={<p className="text-muted-foreground">Kraunama…</p>}>
      {params.then(({ requestId }) => (
        <AdminSwitchRequestDetail requestId={requestId} />
      ))}
    </Suspense>
  );
}
