"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

import { SavingsChart } from "@/components/analytics/savings-chart";
import { useAuth } from "@/components/auth/auth-provider";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { analyticsApi, type HouseholdAnalytics } from "@/lib/api";
import { CATEGORY_LABELS, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { CONFIDENCE_HINTS, CONFIDENCE_LABELS, formatMonth } from "@/lib/next/format";

/** NEXT-05: realių sutaupymų analitika. */
export function AnalyticsView() {
  const { user } = useAuth();
  const householdId = user?.householdId;
  const [data, setData] = useState<HouseholdAnalytics | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!householdId) return;
    analyticsApi.household(householdId).then(setData, (e) => setError(errorMessage(e, "Nepavyko įkelti analitikos.")));
  }, [householdId]);

  const s = data?.savings;
  return (
    <div className="grid gap-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="grid gap-1">
          <h1 className="text-2xl font-semibold tracking-tight">Sutaupymai</h1>
          <p className="text-muted-foreground">
            Kiek realiai sutaupėte pakeitę teikėjus ir atsisakę nereikalingų paslaugų.
          </p>
        </div>
        <Button asChild variant="outline" size="sm">
          <Link href="/reports">Mėnesio ataskaitos</Link>
        </Button>
      </div>
      {error && <Alert variant="destructive">{error}</Alert>}
      {!data || !s ? (
        !error && <p className="text-muted-foreground">Kraunama…</p>
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <Tile
              label="Sutaupyta iki šiol"
              value={formatMoney(s.toDate)}
              hint={`iš jų patikrinta ${formatMoney(s.verifiedToDate)}`}
            />
            <Tile label="Sutaupoma per metus" value={formatMoney(s.annualRate)} hint="dabartiniu tempu" />
            <Tile label="Dar sutaupysite" value={formatMoney(s.remaining)} hint="iki galiojančių veiksmų pabaigos" />
            <Tile
              label="Grynoji nauda"
              value={formatMoney(data.netBenefit)}
              hint={`sutaupyta minus mūsų mokestis ${formatMoney(data.feesPaid)}`}
            />
          </div>

          <Card>
            <CardHeader>
              <CardTitle>Sutaupymai pagal mėnesius</CardTitle>
              <CardDescription>
                Skaičiuojama nuo mėnesio, kai pradėjo galioti nauja kaina ar atsisakymas.
              </CardDescription>
            </CardHeader>
            <CardContent>
              <SavingsChart months={s.months} />
            </CardContent>
          </Card>

          <div className="grid gap-6 lg:grid-cols-2">
            <Card>
              <CardHeader>
                <CardTitle>Veiksmai, kurie taupo</CardTitle>
                <CardDescription>Kiekvienas keitimas ar atsisakymas skaičiuojamas 12 mėnesių.</CardDescription>
              </CardHeader>
              <CardContent className="grid gap-3 text-sm">
                {s.actions.length === 0 ? (
                  <p className="text-muted-foreground">
                    Dar nėra.{" "}
                    <Link href="/contracts" className="font-medium text-foreground underline-offset-4 hover:underline">
                      Palyginkite pasiūlymus
                    </Link>{" "}
                    arba peržiūrėkite{" "}
                    <Link
                      href="/subscriptions"
                      className="font-medium text-foreground underline-offset-4 hover:underline"
                    >
                      prenumeratas
                    </Link>
                    .
                  </p>
                ) : (
                  s.actions.map((a) => (
                    <div key={a.id} className="grid gap-0.5 border-b pb-3 last:border-0 last:pb-0">
                      <div className="flex flex-wrap justify-between gap-2">
                        <span className="font-medium">{a.title}</span>
                        <span className="font-medium tabular-nums">{formatMoney(a.monthlySaving)} / mėn.</span>
                      </div>
                      <span className="text-muted-foreground" title={CONFIDENCE_HINTS[a.confidence]}>
                        {CATEGORY_LABELS[a.category]} · nuo {formatMonth(a.startMonth)} ·{" "}
                        {CONFIDENCE_LABELS[a.confidence]}
                      </span>
                    </div>
                  ))
                )}
                <p className="text-xs text-muted-foreground">
                  {(["Verified", "Estimated", "SelfReported"] as const)
                    .map((c) => `${CONFIDENCE_LABELS[c]} – ${CONFIDENCE_HINTS[c].toLowerCase()}`)
                    .join(" ")}
                </p>
              </CardContent>
            </Card>
            <Card>
              <CardHeader>
                <CardTitle>Dabartinės išlaidos</CardTitle>
                <CardDescription>
                  {formatMoney(data.currentMonthlySpend)} per mėnesį už visas paslaugas.
                </CardDescription>
              </CardHeader>
              <CardContent>
                <table className="w-full text-left text-sm">
                  <thead className="border-b text-muted-foreground">
                    <tr>
                      <th className="py-1 font-medium">Paslauga</th>
                      <th className="py-1 text-right font-medium">Sutarčių</th>
                      <th className="py-1 text-right font-medium">Per mėnesį</th>
                      <th className="py-1 text-right font-medium">Sutaupyta</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.spendByCategory.map((c) => (
                      <tr key={c.category} className="border-b last:border-0">
                        <td className="py-1.5">{CATEGORY_LABELS[c.category]}</td>
                        <td className="py-1.5 text-right tabular-nums">{c.count}</td>
                        <td className="py-1.5 text-right tabular-nums">{formatMoney(c.monthlyCost)}</td>
                        <td className="py-1.5 text-right tabular-nums">
                          {formatMoney(s.byCategory.find((b) => b.category === c.category)?.toDate ?? 0)}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </CardContent>
            </Card>
          </div>
        </>
      )}
    </div>
  );
}

function Tile({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <Card className="gap-1 py-4">
      <CardContent className="grid gap-1">
        <span className="text-sm text-muted-foreground">{label}</span>
        <span className="text-2xl font-semibold tabular-nums">{value}</span>
        {hint && <span className="text-xs text-muted-foreground">{hint}</span>}
      </CardContent>
    </Card>
  );
}
