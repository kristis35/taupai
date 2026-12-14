"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useEffect, useState } from "react";
import { ArrowLeft, Printer } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { InvoiceDocument } from "@/components/billing/invoice-document";
import { InvoiceStatusBadge } from "@/components/billing/invoice-status-badge";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { ApiError, billingApi, type Invoice } from "@/lib/api";
import { formatDateTime } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

export function InvoiceView({ invoiceId }: { invoiceId: string }) {
  const { user } = useAuth();
  const canPay = user?.householdRole !== "Viewer";
  const payment = useSearchParams().get("payment");
  const [invoice, setInvoice] = useState<Invoice | null>(null);
  const [state, setState] = useState<"loading" | "ready" | "notFound">("loading");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let cancelled = false;
    billingApi.invoice(invoiceId).then(
      (i) => {
        if (cancelled) return;
        setInvoice(i);
        setState("ready");
      },
      (e) => {
        if (cancelled) return;
        if (e instanceof ApiError && e.status === 404) setState("notFound");
        else setError(errorMessage(e, "Nepavyko įkelti sąskaitos."));
      },
    );
    return () => {
      cancelled = true;
    };
  }, [invoiceId]);

  async function pay() {
    setBusy(true);
    setError(null);
    try {
      const { redirectUrl } = await billingApi.pay(invoiceId);
      window.location.href = redirectUrl;
    } catch (e) {
      setError(errorMessage(e, "Nepavyko pradėti mokėjimo."));
      setBusy(false);
    }
  }

  return (
    <div className="grid gap-6">
      <div className="flex flex-wrap items-center justify-between gap-3 print:hidden">
        <Link
          href="/billing"
          className="inline-flex items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="size-4" /> Mokėjimai
        </Link>
        {invoice && (
          <div className="flex items-center gap-2">
            <InvoiceStatusBadge status={invoice.status} overdue={invoice.overdue} />
            <Button variant="outline" size="sm" onClick={() => window.print()}>
              <Printer /> Spausdinti / PDF
            </Button>
            {invoice.canPayOnline && canPay && (
              <Button size="sm" disabled={busy} onClick={() => void pay()}>
                Apmokėti
              </Button>
            )}
          </div>
        )}
      </div>
      {payment === "success" && invoice?.status === "Paid" && (
        <Alert variant="success" className="print:hidden">
          Ačiū, sąskaita apmokėta.
        </Alert>
      )}
      {payment === "success" && invoice?.status === "Issued" && (
        <Alert className="print:hidden">
          Mokėjimas apdorojamas. Kai bankas patvirtins, sąskaita bus pažymėta apmokėta – tai gali užtrukti kelias
          minutes.
        </Alert>
      )}
      {payment === "cancelled" && invoice?.status === "Issued" && (
        <Alert className="print:hidden">Mokėjimas nutrauktas. Galite bandyti dar kartą.</Alert>
      )}
      {error && <Alert variant="destructive">{error}</Alert>}
      {state === "notFound" ? (
        <p className="text-muted-foreground">Sąskaita nerasta.</p>
      ) : invoice === null ? (
        !error && <p className="text-muted-foreground">Kraunama…</p>
      ) : (
        <>
          {invoice.status === "Issued" && !invoice.canPayOnline && (
            <Alert className="print:hidden">
              Apmokėkite pavedimu: gavėjas {invoice.seller.name}
              {invoice.seller.bankAccount ? `, sąskaita ${invoice.seller.bankAccount}` : ""}, mokėjimo paskirtis{" "}
              <span className="font-medium">{invoice.number}</span>.
            </Alert>
          )}
          <InvoiceDocument invoice={invoice} />
          {invoice.status === "Paid" && invoice.paidAt && (
            <p className="text-sm text-muted-foreground">
              Apmokėta {formatDateTime(invoice.paidAt)}
              {invoice.paidVia ? ` · ${invoice.paidVia}` : ""}
            </p>
          )}
          {invoice.status === "Cancelled" && (
            <p className="text-sm text-muted-foreground">
              Sąskaita anuliuota{invoice.cancellationReason ? `: ${invoice.cancellationReason}` : ""}.
            </p>
          )}
        </>
      )}
    </div>
  );
}
