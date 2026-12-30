"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { billingApi, type BillingOverview } from "@/lib/api";
import { formatDate, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { InvoiceStatusBadge } from "@/components/billing/invoice-status-badge";
import { SUBSCRIPTION_STATUS_LABELS } from "@/lib/next/format";

/** NEXT-01: kliento mokėjimai – kaip skaičiuojamas mokestis, sąskaitos, prenumerata. */
export function BillingView() {
  const { user } = useAuth();
  const isOwner = user?.householdRole === "Owner";
  const [data, setData] = useState<BillingOverview | null>(null);
  const router = useRouter();
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(() => {
    billingApi.overview().then(setData, (e) => setError(errorMessage(e, "Nepavyko įkelti mokėjimų.")));
  }, []);

  useEffect(load, [load]);

  async function subscribe() {
    setBusy(true);
    setError(null);
    try {
      const invoice = await billingApi.subscribe();
      router.push(`/billing/invoices/${invoice.id}`);
    } catch (e) {
      setError(errorMessage(e, "Nepavyko užsakyti prenumeratos."));
      setBusy(false);
    }
  }

  async function unsubscribe() {
    if (!window.confirm("Atšaukti prenumeratą? Ji galios iki apmokėto laikotarpio pabaigos.")) return;
    setBusy(true);
    setError(null);
    try {
      await billingApi.unsubscribe();
      load();
    } catch (e) {
      setError(errorMessage(e, "Nepavyko atšaukti prenumeratos."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="grid gap-6">
      <div className="grid gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">Mokėjimai</h1>
        <p className="text-muted-foreground">Mūsų paslaugos sąskaitos ir jų apmokėjimas.</p>
      </div>
      {error && <Alert variant="destructive">{error}</Alert>}
      {data === null ? (
        !error && <p className="text-muted-foreground">Kraunama…</p>
      ) : (
        <>
          {data.outstanding > 0 && (
            <Alert>
              Turite neapmokėtų sąskaitų už{" "}
              <span className="font-medium tabular-nums">{formatMoney(data.outstanding)}</span>.
            </Alert>
          )}
          <Card>
            <CardHeader>
              <CardTitle>Kiek kainuoja mūsų paslauga</CardTitle>
              <CardDescription>Mokate tik tada, kai realiai sutaupote.</CardDescription>
            </CardHeader>
            <CardContent className="grid gap-3 text-sm">
              {data.savingsShareEnabled && (
                <p>
                  Kai sutvarkome teikėjo keitimą ir patikriname naujas sąskaitas, išrašome sąskaitą už{" "}
                  <span className="font-medium">{data.savingsSharePercent}% pirmųjų metų sutaupymo</span>. Pavyzdžiui,
                  jei per metus sutaupote {formatMoney(100)}, mokestis – {formatMoney(data.savingsSharePercent)}. Jei
                  nesutaupote, nemokate nieko.
                </p>
              )}
              <p className="text-muted-foreground">
                Patikrintas metinis sutaupymas iki šiol:{" "}
                <span className="font-medium text-foreground tabular-nums">
                  {formatMoney(data.verifiedAnnualSavings)}
                </span>
                .{" "}
                <Link href="/analytics" className="font-medium text-foreground underline-offset-4 hover:underline">
                  Sutaupymų analitika
                </Link>
              </p>
            </CardContent>
          </Card>

          {(data.subscriptionEnabled || data.subscription) && (
            <Card>
              <CardHeader>
                <CardTitle>Prenumerata</CardTitle>
                <CardDescription>
                  Fiksuotas mėnesinis mokestis vietoje dalies nuo sutaupymų –{" "}
                  {formatMoney(data.subscriptionMonthlyPrice)} per mėnesį.
                </CardDescription>
              </CardHeader>
              <CardContent className="grid gap-3 text-sm">
                {data.subscription && data.subscription.status !== "Cancelled" ? (
                  <>
                    <p>
                      Būsena:{" "}
                      <span className="font-medium">{SUBSCRIPTION_STATUS_LABELS[data.subscription.status]}</span> ·
                      dabartinis laikotarpis {formatDate(data.subscription.currentPeriodStart)} –{" "}
                      {formatDate(data.subscription.currentPeriodEnd)}
                    </p>
                    {data.subscription.cancelAtPeriodEnd ? (
                      <p className="text-muted-foreground">
                        Atšaukta: baigsis {formatDate(data.subscription.currentPeriodEnd)}.
                      </p>
                    ) : (
                      isOwner && (
                        <div>
                          <Button variant="outline" size="sm" disabled={busy} onClick={() => void unsubscribe()}>
                            Atšaukti prenumeratą
                          </Button>
                        </div>
                      )
                    )}
                  </>
                ) : isOwner ? (
                  <div>
                    <Button size="sm" disabled={busy} onClick={() => void subscribe()}>
                      Užsakyti prenumeratą
                    </Button>
                  </div>
                ) : (
                  <p className="text-muted-foreground">Prenumeratą gali užsakyti namų ūkio savininkas.</p>
                )}
              </CardContent>
            </Card>
          )}

          <Card>
            <CardHeader>
              <CardTitle>Sąskaitos</CardTitle>
              <CardDescription>Visos jūsų namų ūkiui išrašytos sąskaitos faktūros.</CardDescription>
            </CardHeader>
            <CardContent className="p-0">
              {data.invoices.length === 0 ? (
                <p className="px-6 pb-2 text-sm text-muted-foreground">Sąskaitų dar nėra.</p>
              ) : (
                <ul className="grid divide-y">
                  {data.invoices.map((i) => (
                    <li key={i.id}>
                      <Link
                        href={`/billing/invoices/${i.id}`}
                        className="flex flex-wrap items-center justify-between gap-2 px-6 py-3 text-sm transition-colors hover:bg-muted/50"
                      >
                        <span className="grid gap-0.5">
                          <span className="font-medium">{i.number}</span>
                          <span className="text-muted-foreground">
                            Išrašyta {formatDate(i.issueDate)} · apmokėti iki {formatDate(i.dueDate)}
                          </span>
                        </span>
                        <span className="flex items-center gap-3">
                          <span className="font-medium tabular-nums">{formatMoney(i.total)}</span>
                          <InvoiceStatusBadge status={i.status} overdue={i.overdue} />
                        </span>
                      </Link>
                    </li>
                  ))}
                </ul>
              )}
            </CardContent>
          </Card>
        </>
      )}
    </div>
  );
}
