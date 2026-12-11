import type { Metadata } from "next";
import { Suspense } from "react";

import { AdminClientDetail } from "./admin-client-detail";

export const metadata: Metadata = { title: "Klientas" };

export default function AdminClientPage({ params }: PageProps<"/admin/clients/[householdId]">) {
  return (
    <Suspense fallback={<p className="text-muted-foreground">Kraunama…</p>}>
      {params.then(({ householdId }) => (
        <AdminClientDetail householdId={householdId} />
      ))}
    </Suspense>
  );
}
