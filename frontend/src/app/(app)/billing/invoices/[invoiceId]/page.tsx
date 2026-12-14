import type { Metadata } from "next";
import { Suspense } from "react";

import { InvoiceView } from "./invoice-view";

export const metadata: Metadata = { title: "Sąskaita faktūra" };

export default function InvoicePage({ params }: PageProps<"/billing/invoices/[invoiceId]">) {
  return (
    <Suspense fallback={<p className="text-muted-foreground">Kraunama…</p>}>
      {params.then(({ invoiceId }) => (
        <InvoiceView invoiceId={invoiceId} />
      ))}
    </Suspense>
  );
}
