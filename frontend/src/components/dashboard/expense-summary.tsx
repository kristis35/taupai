import Link from "next/link";
import { TrendingUp } from "lucide-react";

import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import type { ExpenseSummary } from "@/lib/api";
import { CATEGORY_LABELS, formatMoney } from "@/lib/contracts/format";

const monthLabel = new Intl.DateTimeFormat("lt-LT", { month: "short" });
const monthLongLabel = new Intl.DateTimeFormat("lt-LT", { month: "long", year: "numeric" });

/** ISO data (YYYY-MM-DD) → Date vietos laiku (be laiko juostų poslinkio). */
function parseMonth(value: string): Date {
  const [y, m] = value.split("-").map(Number);
  return new Date(y, m - 1, 1);
}

/** Mėnesinių išlaidų suvestinė (CON-07): sumos, kategorijos, 12 mėn. prognozė, besibaigiančios nuolaidos. */
export function ExpenseSummaryCard({ summary }: { summary: ExpenseSummary }) {
  const increase = summary.monthlyTotalAfterDiscounts - summary.monthlyTotal;
  const maxCategory = Math.max(...summary.byCategory.map((c) => c.monthlyTotal), 0);
  const maxMonth = Math.max(...summary.months.map((m) => m.total), 0);

  return (
    <Card>
      <CardHeader>
        <CardTitle>Mėnesinės išlaidos</CardTitle>
        <CardDescription>
          {summary.contractCount} sut. · prognozė pagal žinomas kainas ir nuolaidų pabaigas
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-8">
        <div className="grid gap-4 sm:grid-cols-3">
          <Stat label="Per mėnesį dabar" value={formatMoney(summary.monthlyTotal)} />
          <Stat
            label="Baigusis nuolaidoms"
            value={formatMoney(summary.monthlyTotalAfterDiscounts)}
            hint={increase > 0 ? `+${formatMoney(increase)} per mėn.` : "Kaina nepasikeis"}
          />
          <Stat label="Per artimiausius 12 mėn." value={formatMoney(summary.nextYearTotal)} />
        </div>

        <div className="grid gap-8 lg:grid-cols-2">
          <section className="grid content-start gap-3">
            <h3 className="text-sm font-medium">Pagal paslaugą</h3>
            <ul className="grid gap-3">
              {summary.byCategory.map((c) => (
                <li key={c.category} className="grid gap-1">
                  <div className="flex justify-between gap-2 text-sm">
                    <span>
                      {CATEGORY_LABELS[c.category]}
                      <span className="text-muted-foreground"> · {c.contractCount} sut.</span>
                    </span>
                    <span className="font-medium tabular-nums">{formatMoney(c.monthlyTotal)}</span>
                  </div>
                  <div className="h-2 rounded-full bg-muted" aria-hidden>
                    <div
                      className="h-full rounded-full bg-primary"
                      style={{ width: `${maxCategory ? (c.monthlyTotal / maxCategory) * 100 : 0}%` }}
                    />
                  </div>
                </li>
              ))}
            </ul>
          </section>

          <section className="grid content-start gap-3">
            <h3 className="text-sm font-medium">Prognozė 12 mėn.</h3>
            <div className="flex h-36 items-end gap-0.5" role="list" aria-label="Išlaidų prognozė pagal mėnesius">
              {summary.months.map((m) => {
                const date = parseMonth(m.month);
                const label = `${monthLongLabel.format(date)}: ${formatMoney(m.total)}`;
                return (
                  <div
                    key={m.month}
                    role="listitem"
                    aria-label={label}
                    title={label}
                    className="group relative flex h-full flex-1 flex-col justify-end"
                  >
                    <span className="pointer-events-none absolute bottom-full left-1/2 z-10 mb-1 hidden -translate-x-1/2 rounded-md border bg-popover px-2 py-1 text-xs whitespace-nowrap shadow-sm group-hover:block">
                      {label}
                    </span>
                    <div
                      className="rounded-t-[4px] bg-primary/80 group-hover:bg-primary"
                      style={{ height: `${maxMonth ? Math.max((m.total / maxMonth) * 100, 1) : 0}%` }}
                    />
                  </div>
                );
              })}
            </div>
            <div className="flex gap-0.5 text-[11px] text-muted-foreground" aria-hidden>
              {summary.months.map((m) => (
                <span key={m.month} className="flex-1 text-center">
                  {monthLabel.format(parseMonth(m.month)).replace(".", "")}
                </span>
              ))}
            </div>
          </section>
        </div>

        {summary.upcomingPriceChanges.length > 0 && (
          <section className="grid gap-3">
            <h3 className="flex items-center gap-2 text-sm font-medium">
              <TrendingUp className="size-4" aria-hidden />
              Besibaigiančios nuolaidos
            </h3>
            <ul className="divide-y rounded-md border text-sm">
              {summary.upcomingPriceChanges.map((p) => (
                <li key={p.contractId} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2">
                  <Link href={`/contracts/${p.contractId}`} className="hover:underline">
                    {p.providerName}
                    <span className="text-muted-foreground"> · {CATEGORY_LABELS[p.category]}</span>
                  </Link>
                  <span className="text-muted-foreground tabular-nums">
                    {p.discountEndDate} ({p.daysUntilDiscountEnd === 0 ? "šiandien" : `po ${p.daysUntilDiscountEnd} d.`})
                    {" · "}
                    <span className="text-foreground">
                      {formatMoney(p.currentMonthlyCost)} →{" "}
                      {p.newMonthlyCost !== null ? formatMoney(p.newMonthlyCost) : "kaina nenurodyta"}
                    </span>
                  </span>
                </li>
              ))}
            </ul>
          </section>
        )}
      </CardContent>
    </Card>
  );
}

function Stat({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <div className="grid gap-1 rounded-md border p-4">
      <span className="text-sm text-muted-foreground">{label}</span>
      <span className="text-2xl font-semibold tabular-nums">{value}</span>
      {hint && <span className="text-xs text-muted-foreground">{hint}</span>}
    </div>
  );
}
