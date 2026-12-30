"use client";

import { useRouter, useSearchParams } from "next/navigation";
import { useEffect, useState } from "react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { billingApi, type TestCheckout } from "@/lib/api";
import { formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

/** Bandomasis mokėjimų puslapis (Payments:Provider=Test) – vietoje Paysera kūrimo ir E2E aplinkoje. */
export function TestCheckoutView() {
  const paymentId = useSearchParams().get("payment");
  const [checkout, setCheckout] = useState<TestCheckout | null>(null);
  const router = useRouter();
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!paymentId) return;
    billingApi.testCheckout(paymentId).then(setCheckout, (e) => setError(errorMessage(e, "Mokėjimas nerastas.")));
  }, [paymentId]);

  async function complete(success: boolean) {
    if (!paymentId || !checkout) return;
    setBusy(true);
    try {
      await billingApi.completeTestCheckout(paymentId, success);
      router.replace(`/billing/invoices/${checkout.invoiceId}?payment=${success ? "success" : "cancelled"}`);
    } catch (e) {
      setError(errorMessage(e, "Nepavyko užbaigti mokėjimo."));
      setBusy(false);
    }
  }

  return (
    <div className="mx-auto grid w-full max-w-md gap-4">
      <Alert>Bandomoji aplinka: tikri pinigai nenuskaitomi.</Alert>
      {error && <Alert variant="destructive">{error}</Alert>}
      {checkout && (
        <Card>
          <CardHeader>
            <CardTitle>Bandomasis mokėjimas</CardTitle>
            <CardDescription>Sąskaita {checkout.invoiceNumber}</CardDescription>
          </CardHeader>
          <CardContent className="grid gap-4">
            <p className="text-3xl font-semibold tabular-nums">{formatMoney(checkout.amount)}</p>
            {checkout.status === "Pending" ? (
              <div className="flex gap-2">
                <Button disabled={busy} onClick={() => void complete(true)}>
                  Apmokėti
                </Button>
                <Button variant="outline" disabled={busy} onClick={() => void complete(false)}>
                  Atšaukti
                </Button>
              </div>
            ) : (
              <p className="text-sm text-muted-foreground">Šis mokėjimas jau užbaigtas.</p>
            )}
          </CardContent>
        </Card>
      )}
    </div>
  );
}
