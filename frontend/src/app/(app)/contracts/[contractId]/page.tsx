import type { Metadata } from "next";
import { Suspense } from "react";

import { ContractDetailView } from "./contract-detail";

export const metadata: Metadata = { title: "Sutartis" };

export default function ContractPage({ params }: PageProps<"/contracts/[contractId]">) {
  return (
    <Suspense fallback={<p className="text-muted-foreground">Kraunama…</p>}>
      {params.then(({ contractId }) => (
        <ContractDetailView contractId={contractId} />
      ))}
    </Suspense>
  );
}
