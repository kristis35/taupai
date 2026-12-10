import type { Metadata } from "next";
import { Suspense } from "react";

import { PlanEditor } from "../plan-editor";

export const metadata: Metadata = { title: "Pasiūlymas" };

export default function PlanPage({ params }: PageProps<"/admin/offers/[planId]">) {
  return (
    <Suspense fallback={<p className="text-muted-foreground">Kraunama…</p>}>
      {params.then(({ planId }) => (
        <PlanEditor planId={planId} />
      ))}
    </Suspense>
  );
}
