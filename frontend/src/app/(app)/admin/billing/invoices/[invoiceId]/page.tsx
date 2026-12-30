import type { Metadata } from "next";
import { Suspense } from "react";

import { AdminInvoice } from "./admin-invoice";

export const metadata: Metadata = { title: "Sąskaita – administravimas" };

export default function AdminInvoicePage({ params }: PageProps<"/admin/billing/invoices/[invoiceId]">) {
  return (
    <Suspense fallback={<p className="text-muted-foreground">Kraunama…</p>}>
      {params.then(({ invoiceId }) => (
        <AdminInvoice invoiceId={invoiceId} />
      ))}
    </Suspense>
  );
}
