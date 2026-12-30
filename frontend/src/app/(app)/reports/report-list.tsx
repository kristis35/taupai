"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { Alert } from "@/components/ui/alert";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { analyticsApi, type MonthlyReportListItem } from "@/lib/api";
import { formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { formatMonth, monthKey } from "@/lib/next/format";

export function ReportList() {
  const { user } = useAuth();
  const householdId = user?.householdId;
  const [list, setList] = useState<MonthlyReportListItem[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!householdId) return;
    analyticsApi.reports(householdId).then(setList, (e) => setError(errorMessage(e, "Nepavyko įkelti ataskaitų.")));
  }, [householdId]);

  return (
    <div className="grid gap-6">
      <div className="grid gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">Mėnesio ataskaitos</h1>
        <p className="text-muted-foreground">
          Kiekvieno mėnesio pradžioje paruošiame praėjusio mėnesio suvestinę ir atsiunčiame ją el. paštu.
        </p>
      </div>
      {error && <Alert variant="destructive">{error}</Alert>}
      <Card>
        <CardHeader>
          <CardTitle>Ataskaitos</CardTitle>
          <CardDescription>
            <Link href="/reports/current" className="font-medium text-foreground underline-offset-4 hover:underline">
              Šio mėnesio eiga
            </Link>{" "}
            – peržiūra, kol mėnuo nesibaigė.
          </CardDescription>
        </CardHeader>
        <CardContent className="p-0">
          {list === null ? (
            !error && <p className="px-6 pb-2 text-sm text-muted-foreground">Kraunama…</p>
          ) : list.length === 0 ? (
            <p className="px-6 pb-2 text-sm text-muted-foreground">Pirmoji ataskaita bus paruošta mėnesio pradžioje.</p>
          ) : (
            <ul className="grid divide-y">
              {list.map((r) => (
                <li key={r.month}>
                  <Link
                    href={`/reports/${monthKey(r.month)}`}
                    className="flex flex-wrap items-center justify-between gap-2 px-6 py-3 text-sm transition-colors hover:bg-muted/50"
                  >
                    <span className="font-medium capitalize">{formatMonth(r.month)}</span>
                    <span className="text-muted-foreground tabular-nums">
                      išlaidos {formatMoney(r.monthlySpend)} / mėn. · sutaupyta {formatMoney(r.savings)}
                    </span>
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
