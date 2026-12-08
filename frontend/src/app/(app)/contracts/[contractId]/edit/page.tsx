import type { Metadata } from "next";
import { Suspense } from "react";

import { ContractEdit } from "./contract-edit";

export const metadata: Metadata = { title: "Redaguoti sutartį" };

export default function EditContractPage({ params }: PageProps<"/contracts/[contractId]/edit">) {
  return (
    <Suspense fallback={<p className="text-muted-foreground">Kraunama…</p>}>
      {params.then(({ contractId }) => (
        <ContractEdit contractId={contractId} />
      ))}
    </Suspense>
  );
}
