"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { ArrowLeft, Printer } from "lucide-react";

import { InvoiceDocument } from "@/components/billing/invoice-document";
import { InvoiceStatusBadge } from "@/components/billing/invoice-status-badge";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { adminBillingApi, type Invoice } from "@/lib/api";
import { formatDateTime, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

export function AdminInvoice({ invoiceId }: { invoiceId: string }) {
  const [invoice, setInvoice] = useState<Invoice | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    adminBillingApi.invoice(invoiceId).then(setInvoice, (e) => setError(errorMessage(e, "Nepavyko įkelti sąskaitos.")));
  }, [invoiceId]);

  async function act(action: () => Promise<Invoice>) {
    setBusy(true);
    setError(null);
    try {
      setInvoice(await action());
    } catch (e) {
      setError(errorMessage(e, "Veiksmas nepavyko."));
    } finally {
      setBusy(false);
    }
  }

  function markPaid() {
    const paidOn = window.prompt("Apmokėjimo data (YYYY-MM-DD):", new Date().toISOString().slice(0, 10));
    if (!paidOn) return;
    const via = window.prompt("Kaip apmokėta?", "Banko pavedimas");
    if (via === null) return;
    void act(() => adminBillingApi.markPaid(invoiceId, paidOn, via.trim() || "Banko pavedimas"));
  }

  function cancel() {
    const reason = window.prompt("Anuliavimo priežastis:");
    if (!reason?.trim()) return;
    void act(() => adminBillingApi.cancel(invoiceId, reason.trim()));
  }

  return (
    <div className="grid gap-6">
      <div className="flex flex-wrap items-center justify-between gap-3 print:hidden">
        <Link
          href="/admin/billing"
          className="inline-flex items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="size-4" /> Sąskaitos
        </Link>
        {invoice && (
          <div className="flex flex-wrap items-center gap-2">
            <InvoiceStatusBadge status={invoice.status} overdue={invoice.overdue} />
            <Button variant="outline" size="sm" onClick={() => window.print()}>
              <Printer /> Spausdinti / PDF
            </Button>
            {invoice.status === "Issued" && (
              <>
                <Button size="sm" disabled={busy} onClick={markPaid}>
                  Pažymėti apmokėta
                </Button>
                <Button variant="destructive" size="sm" disabled={busy} onClick={cancel}>
                  Anuliuoti
                </Button>
              </>
            )}
          </div>
        )}
      </div>
      {error && <Alert variant="destructive">{error}</Alert>}
      {invoice && (
        <>
          {invoice.switchRequestId && (
            <p className="text-sm print:hidden">
              Keitimo užklausa:{" "}
              <Link
                href={`/admin/switch-requests/${invoice.switchRequestId}`}
                className="font-medium underline-offset-4 hover:underline"
              >
                atidaryti
              </Link>
            </p>
          )}
          <InvoiceDocument invoice={invoice} />
          <Card className="print:hidden">
            <CardHeader>
              <CardTitle>Mokėjimai</CardTitle>
            </CardHeader>
            <CardContent className="grid gap-2 text-sm">
              {invoice.status === "Paid" && (
                <p>
                  Apmokėta {invoice.paidAt ? formatDateTime(invoice.paidAt) : ""} · {invoice.paidVia}
                </p>
              )}
              {invoice.status === "Cancelled" && <p>Anuliuota: {invoice.cancellationReason}</p>}
              {invoice.payments.length === 0 ? (
                <p className="text-muted-foreground">Mokėjimo bandymų nebuvo.</p>
              ) : (
                invoice.payments.map((p) => (
                  <p key={p.id} className="flex flex-wrap justify-between gap-2">
                    <span>
                      {formatDateTime(p.createdAt)} · {p.provider}
                      {p.isTest ? " (bandomasis)" : ""} · {p.status}
                      {p.method ? ` · ${p.method}` : ""}
                      {p.failureReason ? ` · ${p.failureReason}` : ""}
                    </span>
                    <span className="tabular-nums">{formatMoney(p.amount)}</span>
                  </p>
                ))
              )}
            </CardContent>
          </Card>
        </>
      )}
    </div>
  );
}
