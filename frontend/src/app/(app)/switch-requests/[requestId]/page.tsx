import type { Metadata } from "next";
import { Suspense } from "react";

import { SwitchRequestDetail } from "./switch-request-detail";

export const metadata: Metadata = { title: "Keitimo užklausa" };

export default function SwitchRequestPage({ params }: PageProps<"/switch-requests/[requestId]">) {
  return (
    <Suspense fallback={<p className="text-muted-foreground">Kraunama…</p>}>
      {params.then(({ requestId }) => (
        <SwitchRequestDetail requestId={requestId} />
      ))}
    </Suspense>
  );
}
