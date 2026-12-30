"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { ArrowLeft, Printer } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { ApiError, analyticsApi, type MonthlyReport, type ReportContractDate } from "@/lib/api";
import { CATEGORY_LABELS, formatDate, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { formatMonth } from "@/lib/next/format";

/** Mėnesio ataskaita (`month` – „2026-11“ arba „current“). */
export function ReportView({ month }: { month: string }) {
  const { user } = useAuth();
  const householdId = user?.householdId;
  const [report, setReport] = useState<MonthlyReport | null>(null);
  const [notFound, setNotFound] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!householdId) return;
    const load = month === "current" ? analyticsApi.current(householdId) : analyticsApi.report(householdId, month);
    load.then(setReport, (e) => {
      if (e instanceof ApiError && e.status === 404) setNotFound(true);
      else setError(errorMessage(e, "Nepavyko įkelti ataskaitos."));
    });
  }, [householdId, month]);

  const r = report;
  const spendChange = r && r.previousMonthlySpend !== null ? r.monthlySpend - r.previousMonthlySpend : null;

  return (
    <div className="grid gap-6">
      <div className="flex flex-wrap items-center justify-between gap-3 print:hidden">
        <Link
          href="/reports"
          className="inline-flex items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="size-4" /> Ataskaitos
        </Link>
        {r && (
          <Button variant="outline" size="sm" onClick={() => window.print()}>
            <Printer /> Spausdinti / PDF
          </Button>
        )}
      </div>
      {error && <Alert variant="destructive">{error}</Alert>}
      {notFound && <p className="text-muted-foreground">Šio mėnesio ataskaitos nėra.</p>}
      {r && (
        <>
          <div className="grid gap-1">
            <h1 className="text-2xl font-semibold tracking-tight capitalize">{formatMonth(r.month)}</h1>
            <p className="text-muted-foreground">
              {r.householdName}
              {month === "current" ? " · mėnuo dar nesibaigė, skaičiai gali keistis" : ""}
            </p>
          </div>
          <div className="grid gap-4 sm:grid-cols-3">
            <Tile
              label="Išlaidos per mėnesį"
              value={formatMoney(r.monthlySpend)}
              hint={
                spendChange === null
                  ? `${r.contractCount} sutartys`
                  : spendChange === 0
                    ? "kaip ir praėjusį mėnesį"
                    : `${spendChange < 0 ? "−" : "+"}${formatMoney(Math.abs(spendChange))} nei praėjusį mėnesį`
              }
            />
            <Tile
              label="Sutaupyta šį mėnesį"
              value={formatMoney(r.savings.total)}
              hint={`iš viso ${formatMoney(r.savingsToDate)}`}
            />
            <Tile label="Sutaupoma per metus" value={formatMoney(r.savingsAnnualRate)} />
          </div>

          {r.newActions.length > 0 && (
            <Section title="Nauji sutaupymai">
              {r.newActions.map((a) => (
                <Row key={a.id} left={a.title} right={`${formatMoney(a.monthlySaving)} / mėn.`} />
              ))}
            </Section>
          )}
          {r.opportunities.length > 0 && (
            <Section title="Galimybės sutaupyti">
              {r.opportunities.map((o) => (
                <Row
                  key={o.recommendationId}
                  left={
                    <Link href={`/contracts/${o.contractId}/offers`} className="underline-offset-4 hover:underline">
                      {CATEGORY_LABELS[o.category]}: {o.name}
                    </Link>
                  }
                  right={`${formatMoney(o.savings)} per ${o.months} mėn.`}
                />
              ))}
            </Section>
          )}
          {r.subscriptionInsightCount > 0 && (
            <Alert>
              Prenumeratose radome {r.subscriptionInsightCount} pastebėjimų – galima sutaupyti iki{" "}
              {formatMoney(r.subscriptionPotentialMonthly)} per mėnesį.{" "}
              <Link href="/subscriptions" className="font-medium underline-offset-4 hover:underline">
                Peržiūrėti
              </Link>
            </Alert>
          )}
          <DateSection title="Baigiasi sutartys" items={r.upcomingRenewals} />
          <DateSection title="Baigiasi nuolaidos" items={r.discountsEnding} />
          <Section title="Išlaidos pagal paslaugas">
            {r.spendByCategory.map((c) => (
              <Row
                key={c.category}
                left={`${CATEGORY_LABELS[c.category]} (${c.count})`}
                right={formatMoney(c.monthlyCost)}
              />
            ))}
          </Section>
          {(r.feesPaidInMonth > 0 || r.outstandingInvoices > 0) && (
            <p className="text-sm text-muted-foreground">
              Mūsų paslaugos mokestis šį mėnesį: {formatMoney(r.feesPaidInMonth)}
              {r.outstandingInvoices > 0 && (
                <>
                  {" "}
                  · neapmokėta {formatMoney(r.outstandingInvoices)} –{" "}
                  <Link href="/billing" className="font-medium text-foreground underline-offset-4 hover:underline">
                    mokėjimai
                  </Link>
                </>
              )}
            </p>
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

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>{title}</CardTitle>
      </CardHeader>
      <CardContent className="grid divide-y text-sm">{children}</CardContent>
    </Card>
  );
}

function Row({ left, right }: { left: React.ReactNode; right: string }) {
  return (
    <div className="flex flex-wrap justify-between gap-2 py-2 first:pt-0 last:pb-0">
      <span>{left}</span>
      <span className="font-medium tabular-nums">{right}</span>
    </div>
  );
}

function DateSection({ title, items }: { title: string; items: ReportContractDate[] }) {
  if (items.length === 0) return null;
  return (
    <Section title={title}>
      {items.map((c) => (
        <Row
          key={c.contractId}
          left={
            <Link href={`/contracts/${c.contractId}`} className="underline-offset-4 hover:underline">
              {CATEGORY_LABELS[c.category]}: {c.name} – {formatDate(c.date)}
            </Link>
          }
          right={`${formatMoney(c.monthlyCost)} / mėn.`}
        />
      ))}
    </Section>
  );
}
