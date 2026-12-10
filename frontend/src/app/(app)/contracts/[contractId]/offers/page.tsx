import type { Metadata } from "next";
import { Suspense } from "react";

import { ContractOffers } from "./contract-offers";

export const metadata: Metadata = { title: "Pigesni pasiūlymai" };

export default function ContractOffersPage({ params }: PageProps<"/contracts/[contractId]/offers">) {
  return (
    <Suspense fallback={<p className="text-muted-foreground">Kraunama…</p>}>
      {params.then(({ contractId }) => (
        <ContractOffers contractId={contractId} />
      ))}
    </Suspense>
  );
}
