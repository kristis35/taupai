"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { Plus } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Select } from "@/components/ui/select";
import {
  contractsApi,
  subscriptionsApi,
  type Contract,
  type SubscriptionAnalysisResponse,
  type UsageFrequency,
} from "@/lib/api";
import { CATEGORY_LABELS, formatDate, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { BILLING_CYCLE_LABELS, INSIGHT_LABELS, SUBSCRIPTION_KIND_LABELS, USAGE_LABELS } from "@/lib/next/format";

const USAGES = Object.keys(USAGE_LABELS) as UsageFrequency[];

/** NEXT-03: TV ir prenumeratų analizė – kiek kainuoja, kas nenaudojama, kas persidengia. */
export function SubscriptionsView() {
  const { user } = useAuth();
  const householdId = user?.householdId;
  const canEdit = user?.householdRole !== "Viewer";
  const [data, setData] = useState<SubscriptionAnalysisResponse | null>(null);
  const [contracts, setContracts] = useState<Contract[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState<string | null>(null);

  const [version, setVersion] = useState(0);
  const load = useCallback(() => setVersion((v) => v + 1), []);

  useEffect(() => {
    if (!householdId) return;
    let active = true;
    Promise.all([
      subscriptionsApi.analysis(householdId),
      contractsApi.list(householdId, { category: "Tv" }),
      contractsApi.list(householdId, { category: "Subscription" }),
    ]).then(
      ([analysis, tv, subs]) => {
        if (!active) return;
        setData(analysis);
        setContracts([...tv, ...subs]);
      },
      (e) => active && setError(errorMessage(e, "Nepavyko įkelti prenumeratų.")),
    );
    return () => {
      active = false;
    };
  }, [householdId, version]);

  async function run(key: string, action: () => Promise<unknown>, fallback: string) {
    setBusy(key);
    setError(null);
    try {
      await action();
      load();
    } catch (e) {
      setError(errorMessage(e, fallback));
    } finally {
      setBusy(null);
    }
  }

  function cancel(c: Contract) {
    if (!householdId) return;
    const reason = window.prompt(
      `Pažymėti, kad „${c.providerName}${c.planName ? ` ${c.planName}` : ""}“ atsisakėte? Sutaupymas bus skaičiuojamas nuo kito mėnesio. Priežastis (nebūtina):`,
    );
    if (reason === null) return;
    void run(
      c.id,
      () => subscriptionsApi.cancel(householdId, c.id, reason.trim() || null),
      "Nepavyko pažymėti atsisakymo.",
    );
  }

  const a = data?.analysis;
  const name = (id: string) => {
    const c = contracts.find((x) => x.id === id);
    return c ? `${c.providerName}${c.planName ? ` ${c.planName}` : ""}` : "";
  };

  return (
    <div className="grid gap-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="grid gap-1">
          <h1 className="text-2xl font-semibold tracking-tight">TV ir prenumeratos</h1>
          <p className="text-muted-foreground">
            Televizija, filmai, muzika ir kitos prenumeratos: kiek kainuoja ir ko galima atsisakyti.
          </p>
        </div>
        {canEdit && (
          <Button asChild size="sm">
            <Link href="/contracts/new">
              <Plus /> Pridėti prenumeratą
            </Link>
          </Button>
        )}
      </div>
      {error && <Alert variant="destructive">{error}</Alert>}
      {!a ? (
        !error && <p className="text-muted-foreground">Kraunama…</p>
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-3">
            <Tile label="Per mėnesį" value={formatMoney(a.monthlyTotal)} hint={`paslaugų: ${a.contractCount}`} />
            <Tile label="Per metus" value={formatMoney(a.annualTotal)} />
            <Tile
              label="Galima sutaupyti"
              value={`${formatMoney(a.potentialMonthlySaving)} / mėn.`}
              hint={
                a.potentialMonthlySaving > 0 ? `${formatMoney(a.potentialMonthlySaving * 12)} per metus` : undefined
              }
            />
          </div>

          {a.usageUnknownCount > 0 && (
            <Alert>
              Nenurodėte, kaip dažnai naudojatės kai kuriomis paslaugomis ({a.usageUnknownCount}). Pažymėkite žemiau –
              tada galėsime pasakyti, ko verta atsisakyti.
            </Alert>
          )}

          <Card>
            <CardHeader>
              <CardTitle>Pastebėjimai</CardTitle>
              <CardDescription>Kiekviena paslauga į bendrą sutaupymą įskaičiuota vieną kartą.</CardDescription>
            </CardHeader>
            <CardContent className="grid gap-3">
              {a.insights.length === 0 ? (
                <p className="text-sm text-muted-foreground">
                  Kol kas nieko nerandame – jūsų prenumeratos atrodo tvarkingos.
                </p>
              ) : (
                a.insights.map((i, n) => (
                  <div key={n} className="grid gap-1 rounded-lg border p-4 text-sm">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="flex items-center gap-2">
                        <span className="rounded-full border px-2 py-0.5 text-xs text-muted-foreground">
                          {INSIGHT_LABELS[i.type]}
                        </span>
                        <span className="font-medium">{i.title}</span>
                      </span>
                      {i.monthlySaving > 0 && (
                        <span className="font-medium text-emerald-700 tabular-nums dark:text-emerald-400">
                          −{formatMoney(i.monthlySaving)} / mėn.
                        </span>
                      )}
                    </div>
                    <p className="text-muted-foreground">{i.description}</p>
                    {i.sourceUrl && (
                      <a
                        href={i.sourceUrl}
                        target="_blank"
                        rel="noreferrer"
                        className="w-fit text-xs underline-offset-4 hover:underline"
                      >
                        Kainos šaltinis
                      </a>
                    )}
                    {i.contractIds.length > 0 && (
                      <p className="text-xs text-muted-foreground">Susiję: {i.contractIds.map(name).join(", ")}</p>
                    )}
                  </div>
                ))
              )}
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>Jūsų paslaugos</CardTitle>
              <CardDescription>Pažymėkite, kaip dažnai naudojatės – nuo to priklauso pastebėjimai.</CardDescription>
            </CardHeader>
            <CardContent className="p-0">
              {contracts.length === 0 ? (
                <p className="px-6 pb-2 text-sm text-muted-foreground">
                  TV ar prenumeratų dar neįvedėte. Įkelkite sąskaitą ar pridėkite paslaugą ranka.
                </p>
              ) : (
                <ul className="grid divide-y">
                  {contracts.map((c) => (
                    <li key={c.id} className="flex flex-wrap items-center justify-between gap-3 px-6 py-3 text-sm">
                      <span className="grid gap-0.5">
                        <Link href={`/contracts/${c.id}`} className="font-medium underline-offset-4 hover:underline">
                          {c.providerName}
                          {c.planName ? ` ${c.planName}` : ""}
                        </Link>
                        <span className="text-muted-foreground">
                          {c.subscriptionKind
                            ? SUBSCRIPTION_KIND_LABELS[c.subscriptionKind]
                            : CATEGORY_LABELS[c.category]}{" "}
                          · {formatMoney(c.currentMonthlyCost)} / mėn. ·{" "}
                          {BILLING_CYCLE_LABELS[c.billingCycle].toLowerCase()}
                        </span>
                      </span>
                      <span className="flex items-center gap-2">
                        <Select
                          aria-label={`Naudojimas: ${c.providerName}`}
                          value={c.usage}
                          disabled={!canEdit || busy === c.id}
                          onChange={(e) =>
                            householdId &&
                            void run(
                              c.id,
                              () => subscriptionsApi.setUsage(householdId, c.id, e.target.value as UsageFrequency),
                              "Nepavyko išsaugoti.",
                            )
                          }
                          className="h-8 w-56"
                        >
                          {USAGES.map((u) => (
                            <option key={u} value={u}>
                              {USAGE_LABELS[u]}
                            </option>
                          ))}
                        </Select>
                        {canEdit && (
                          <Button variant="outline" size="sm" disabled={busy === c.id} onClick={() => cancel(c)}>
                            Atsisakiau
                          </Button>
                        )}
                      </span>
                    </li>
                  ))}
                </ul>
              )}
            </CardContent>
          </Card>

          {data.cancelled.length > 0 && (
            <Card>
              <CardHeader>
                <CardTitle>Atsisakytos paslaugos</CardTitle>
                <CardDescription>Jų kaina įskaičiuojama į sutaupymus 12 mėnesių.</CardDescription>
              </CardHeader>
              <CardContent className="p-0">
                <ul className="grid divide-y">
                  {data.cancelled.map((c) => (
                    <li key={c.id} className="flex flex-wrap items-center justify-between gap-3 px-6 py-3 text-sm">
                      <span className="grid gap-0.5">
                        <span className="font-medium">
                          {c.providerName}
                          {c.planName ? ` ${c.planName}` : ""}
                        </span>
                        <span className="text-muted-foreground">
                          Atsisakyta {formatDate(c.cancelledOn)} · {formatMoney(c.monthlyCost)} / mėn.
                          {c.reason ? ` · ${c.reason}` : ""}
                        </span>
                      </span>
                      {canEdit && (
                        <Button
                          variant="ghost"
                          size="sm"
                          disabled={busy === c.id}
                          onClick={() =>
                            householdId &&
                            void run(
                              c.id,
                              () => subscriptionsApi.undoCancellation(householdId, c.id),
                              "Nepavyko atkurti.",
                            )
                          }
                        >
                          Atkurti
                        </Button>
                      )}
                    </li>
                  ))}
                </ul>
              </CardContent>
            </Card>
          )}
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
