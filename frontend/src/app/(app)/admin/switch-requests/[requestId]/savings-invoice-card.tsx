"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { adminBillingApi, type SavingsInvoicePreview } from "@/lib/api";
import { formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

/** NEXT-01: sąskaita už sutaupymą (procentas nuo patikrinto pirmųjų metų sutaupymo). */
export function SavingsInvoiceCard({
  requestId,
  version,
  onIssued,
}: {
  requestId: string;
  version: unknown;
  /** Išrašius – sąskaitos numeris ir mokestis įrašomi į keitimo rezultatą, todėl jį reikia perkrauti. */
  onIssued(): void;
}) {
  const [preview, setPreview] = useState<SavingsInvoicePreview | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    adminBillingApi
      .savingsInvoicePreview(requestId)
      .then(setPreview, (e) => setError(errorMessage(e, "Nepavyko įkelti sąskaitos informacijos.")));
  }, [requestId, version]);

  async function issue() {
    if (!preview?.fee) return;
    if (!window.confirm(`Išrašyti sąskaitą ${formatMoney(preview.fee)} ir išsiųsti klientui?`)) return;
    setBusy(true);
    setError(null);
    try {
      await adminBillingApi.issueSavingsInvoice(requestId);
      onIssued();
    } catch (e) {
      setError(errorMessage(e, "Nepavyko išrašyti sąskaitos."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Sąskaita už sutaupymą</CardTitle>
        <CardDescription>
          {preview ? `${preview.savingsSharePercent}% nuo patikrinto pirmųjų metų sutaupymo.` : "Kraunama…"}
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-3 text-sm">
        {error && <Alert variant="destructive">{error}</Alert>}
        {preview && (
          <>
            {preview.verifiedAnnualSavings !== null && (
              <dl className="grid grid-cols-[1fr_auto] gap-x-4 gap-y-1">
                <dt className="text-muted-foreground">Patikrintas metinis sutaupymas</dt>
                <dd className="text-right tabular-nums">{formatMoney(preview.verifiedAnnualSavings)}</dd>
                {preview.fee !== null && (
                  <>
                    <dt className="text-muted-foreground">Mokestis</dt>
                    <dd className="text-right font-medium tabular-nums">{formatMoney(preview.fee)}</dd>
                  </>
                )}
              </dl>
            )}
            {preview.existingInvoiceId ? (
              <p>
                Išrašyta:{" "}
                <Link
                  href={`/admin/billing/invoices/${preview.existingInvoiceId}`}
                  className="font-medium underline-offset-4 hover:underline"
                >
                  {preview.existingInvoiceNumber}
                </Link>
              </p>
            ) : preview.canIssue ? (
              <div>
                <Button size="sm" disabled={busy} onClick={() => void issue()}>
                  Išrašyti sąskaitą
                </Button>
              </div>
            ) : (
              preview.reason && <p className="text-muted-foreground">{preview.reason}</p>
            )}
          </>
        )}
      </CardContent>
    </Card>
  );
}
