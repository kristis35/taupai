"use client";

import { useState } from "react";
import { AlertTriangle, ChevronDown, ExternalLink } from "lucide-react";

import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import type { ContractCategory, MonthCost, OfferComparison } from "@/lib/api";
import { formatMoney } from "@/lib/contracts/format";
import { cn } from "@/lib/utils";
import { describePlanParams, describeTerm, formatKwhPrice, formatMonth } from "@/lib/offers/format";

interface Props {
  offer: OfferComparison;
  category: ContractCategory;
  current: { months: MonthCost[]; total: number };
  rank: number;
  /** Veiksmas kortelės apačioje, pvz. „Sutvarkyk už mane“. */
  action?: React.ReactNode;
  /** Administratoriaus rekomenduojamas pasiūlymas. */
  recommended?: boolean;
  /** Administratoriaus paslėptas (klientas nemato) – rodomas blankiau. */
  hidden?: boolean;
}

export function OfferCard({ offer, category, current, rank, action, recommended, hidden }: Props) {
  const [open, setOpen] = useState(false);
  const cheaper = offer.savings > 0;
  const params = describePlanParams({ ...offer, category });

  return (
    <Card
      className={cn(
        "gap-0 py-0",
        recommended && "border-emerald-600/60 ring-1 ring-emerald-600/30",
        hidden && "opacity-60",
      )}
    >
      <CardContent className="grid gap-3 py-4">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div className="grid gap-1">
            <div className="flex flex-wrap items-center gap-2">
              <span className="text-xs text-muted-foreground tabular-nums">#{rank}</span>
              <h3 className="font-semibold">{offer.providerName}</h3>
              <span className="text-muted-foreground">{offer.planName}</span>
              {recommended && (
                <span className="rounded-full border border-emerald-600/40 bg-emerald-600/10 px-2 py-0.5 text-xs font-medium text-emerald-700 dark:text-emerald-400">
                  Rekomenduojame
                </span>
              )}
              {hidden && (
                <span className="rounded-full border px-2 py-0.5 text-xs text-muted-foreground">Klientui nerodoma</span>
              )}
            </div>
            <div className="flex flex-wrap gap-1.5 text-xs">
              {[...params, describeTerm(offer.contractTermMonths)].map((p) => (
                <span key={p} className="rounded-full border px-2 py-0.5">
                  {p}
                </span>
              ))}
              {offer.newCustomersOnly && <span className="rounded-full border px-2 py-0.5">Naujiems klientams</span>}
            </div>
            <div className="text-sm text-muted-foreground tabular-nums">
              {formatMoney(offer.monthlyFee)}/mėn.
              {offer.energyPricePerKwh !== null && ` + ${formatKwhPrice(offer.energyPricePerKwh)}`}
              {offer.oneTimeFee ? ` · vienkartinis ${formatMoney(offer.oneTimeFee)}` : ""}
            </div>
          </div>
          <div className="grid justify-items-end gap-1 text-right">
            <span className="text-xs text-muted-foreground">Per 12 mėn.</span>
            <span className="text-xl font-semibold tabular-nums">{formatMoney(offer.cost.total)}</span>
            <span
              className={cn(
                "rounded-full border px-2 py-0.5 text-xs font-medium tabular-nums",
                cheaper
                  ? "border-emerald-600/30 bg-emerald-600/5 text-emerald-700 dark:text-emerald-400"
                  : "border-destructive/30 bg-destructive/5 text-destructive",
              )}
            >
              {cheaper
                ? `Sutaupote ${formatMoney(offer.savings)} (${offer.savingsPercent.toLocaleString("lt-LT")} %)`
                : `Brangiau ${formatMoney(-offer.savings)}`}
            </span>
          </div>
        </div>

        {offer.warnings.length > 0 && (
          <ul className="grid gap-1 text-xs text-amber-700 dark:text-amber-400">
            {offer.warnings.map((w) => (
              <li key={w} className="flex items-start gap-1.5">
                <AlertTriangle className="mt-0.5 size-3.5 shrink-0" />
                {w}
              </li>
            ))}
          </ul>
        )}

        <div className="flex flex-wrap items-center justify-between gap-2">
          <a
            href={offer.sourceUrl}
            target="_blank"
            rel="noopener noreferrer"
            className="inline-flex items-center gap-1 text-xs text-muted-foreground hover:underline"
          >
            Teikėjo pasiūlymas · kaina patikrinta {offer.priceCheckedAt}
            <ExternalLink className="size-3" />
          </a>
          <div className="flex flex-wrap items-center gap-2">
            <Button variant="ghost" size="sm" onClick={() => setOpen((o) => !o)} aria-expanded={open}>
              Detalus palyginimas
              <ChevronDown className={cn("transition-transform", open && "rotate-180")} />
            </Button>
            {action}
          </div>
        </div>

        {open && <Details offer={offer} current={current} />}
      </CardContent>
    </Card>
  );
}

function Details({ offer, current }: { offer: OfferComparison; current: Props["current"] }) {
  const cost = offer.cost;
  const rows = cost.months.map((m, i) => ({
    month: m.month,
    offer: m.amount,
    current: current.months[i]?.amount ?? 0,
  }));
  const extrapolated = new Set(cost.extrapolatedMonths);

  return (
    <div className="grid gap-4 border-t pt-4 text-sm">
      <div className="grid gap-4 md:grid-cols-2">
        <dl className="grid content-start gap-1.5">
          <Line label="Mėnesio mokesčiai" value={cost.monthlyFees} />
          {cost.energy > 0 && <Line label="Elektros energija" value={cost.energy} />}
          {cost.discounts > 0 && <Line label="Iš jų nuolaidos" value={-cost.discounts} muted />}
          {cost.oneTimeFees > 0 && <Line label="Vienkartinis mokestis (aktyvacija)" value={cost.oneTimeFees} />}
          {cost.switchingFee > 0 && <Line label="Dabartinės sutarties nutraukimo mokestis" value={cost.switchingFee} />}
          <Line label="Iš viso per 12 mėn." value={cost.total} strong />
          <Line label="Dabartinė sutartis per 12 mėn." value={current.total} />
          <Line label={offer.savings >= 0 ? "Sutaupymas" : "Permoka"} value={Math.abs(offer.savings)} strong />
        </dl>
        <div className="grid content-start gap-2 text-xs text-muted-foreground">
          {offer.description && <p>{offer.description}</p>}
          {offer.notes && <p className="whitespace-pre-line">{offer.notes}</p>}
          {offer.earlyTerminationFee !== null && (
            <p>Šio plano išankstinio nutraukimo mokestis: {formatMoney(offer.earlyTerminationFee)}.</p>
          )}
          {offer.priceSourceUrl !== offer.sourceUrl && (
            <a
              href={offer.priceSourceUrl}
              target="_blank"
              rel="noopener noreferrer"
              className="inline-flex items-center gap-1 hover:underline"
            >
              Kainos šaltinis <ExternalLink className="size-3" />
            </a>
          )}
        </div>
      </div>
      <div className="overflow-x-auto">
        <table className="w-full text-xs tabular-nums">
          <thead className="text-left text-muted-foreground">
            <tr className="border-b">
              <th className="py-1.5 pr-4 font-medium">Mėnuo</th>
              <th className="py-1.5 pr-4 text-right font-medium">Dabar</th>
              <th className="py-1.5 pr-4 text-right font-medium">Pasiūlymas</th>
              <th className="py-1.5 text-right font-medium">Skirtumas</th>
            </tr>
          </thead>
          <tbody className="divide-y">
            {rows.map((r) => {
              const diff = r.current - r.offer;
              return (
                <tr key={r.month}>
                  <td className="py-1.5 pr-4">
                    {formatMonth(r.month)}
                    {extrapolated.has(r.month) && (
                      <span className="text-muted-foreground" title="Kaina dar nepaskelbta – imta paskutinė žinoma">
                        {" "}
                        *
                      </span>
                    )}
                  </td>
                  <td className="py-1.5 pr-4 text-right">{formatMoney(r.current)}</td>
                  <td className="py-1.5 pr-4 text-right">{formatMoney(r.offer)}</td>
                  <td
                    className={cn(
                      "py-1.5 text-right",
                      diff > 0 ? "text-emerald-700 dark:text-emerald-400" : diff < 0 ? "text-destructive" : "",
                    )}
                  >
                    {diff > 0 ? "+" : ""}
                    {formatMoney(diff)}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
        {extrapolated.size > 0 && (
          <p className="mt-2 text-xs text-muted-foreground">* Kaina dar nepaskelbta – imta paskutinė žinoma.</p>
        )}
      </div>
    </div>
  );
}

function Line({ label, value, strong, muted }: { label: string; value: number; strong?: boolean; muted?: boolean }) {
  return (
    <div className={cn("flex justify-between gap-4", strong && "font-semibold", muted && "text-muted-foreground")}>
      <dt>{label}</dt>
      <dd className="tabular-nums">{formatMoney(value)}</dd>
    </div>
  );
}
