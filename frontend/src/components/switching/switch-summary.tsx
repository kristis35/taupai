import { AlertTriangle, ArrowRight, ExternalLink } from "lucide-react";

import type { SwitchSummary } from "@/lib/api";
import { CATEGORY_LABELS, formatDate, formatMoney } from "@/lib/contracts/format";
import { formatKwhPrice } from "@/lib/offers/format";
import { cn } from "@/lib/utils";

/** Galutinė kaina, sutaupymas, mokesčiai ir sąlygos – rodoma prieš patvirtinimą ir užklausos puslapyje. */
export function SwitchSummaryView({ summary: s }: { summary: SwitchSummary }) {
  const cheaper = s.savings > 0;
  return (
    <div className="grid gap-5 text-sm">
      <div className="flex flex-wrap items-center gap-2">
        <span className="text-muted-foreground">{CATEGORY_LABELS[s.category]}:</span>
        <span className="font-medium">
          {s.currentProviderName}
          {s.currentPlanName ? ` (${s.currentPlanName})` : ""}
        </span>
        <ArrowRight className="size-4 text-muted-foreground" />
        <span className="font-semibold">
          {s.newProviderName} – {s.newPlanName}
        </span>
      </div>

      <div className="grid gap-3 sm:grid-cols-3">
        <Figure
          label={`Galutinė kaina per ${s.months} mėn.`}
          value={formatMoney(s.newCost)}
          hint="su visais mokesčiais"
        />
        <Figure
          label="Sutaupymas"
          value={cheaper ? formatMoney(s.savings) : `−${formatMoney(-s.savings)}`}
          hint={
            cheaper
              ? `${s.savingsPercent.toLocaleString("lt-LT")} % mažiau nei ${formatMoney(s.currentCost)}`
              : `dabar ${formatMoney(s.currentCost)}`
          }
          tone={cheaper ? "good" : "bad"}
        />
        <Figure
          label="Mėnesio kaina"
          value={formatMoney(s.firstMonthCost)}
          hint={
            s.energyPricePerKwh !== null
              ? `${formatMoney(s.monthlyFee)}/mėn. + ${formatKwhPrice(s.energyPricePerKwh)}${s.monthlyKwh ? ` × ${s.monthlyKwh} kWh` : ""}`
              : `pirmas mėnuo nuo ${formatDate(s.periodStart)}`
          }
        />
      </div>

      <section className="grid gap-2">
        <h3 className="font-medium">Mokesčiai</h3>
        {s.fees.length === 0 ? (
          <p className="text-muted-foreground">Vienkartinių keitimo mokesčių nėra.</p>
        ) : (
          <dl className="grid gap-1.5">
            {s.fees.map((f) => (
              <div key={f.label} className="flex justify-between gap-4">
                <dt>
                  {f.label}
                  <span className="text-xs text-muted-foreground">
                    {f.includedInTotal ? " · įskaičiuota į kainą" : " · tik informacijai"}
                    {f.note ? ` · ${f.note}` : ""}
                  </span>
                </dt>
                <dd className="tabular-nums">{formatMoney(f.amount)}</dd>
              </div>
            ))}
            {s.oneTimeFeesTotal > 0 && (
              <div className="flex justify-between gap-4 border-t pt-1.5 font-medium">
                <dt>Vienkartiniai mokesčiai iš viso</dt>
                <dd className="tabular-nums">{formatMoney(s.oneTimeFeesTotal)}</dd>
              </div>
            )}
          </dl>
        )}
      </section>

      <section className="grid gap-2">
        <h3 className="font-medium">Keitimo sąlygos</h3>
        <ul className="grid list-disc gap-1 pl-5">
          {s.terms.map((t) => (
            <li key={t}>{t}</li>
          ))}
        </ul>
      </section>

      {s.warnings.length > 0 && (
        <ul className="grid gap-1 text-xs text-amber-700 dark:text-amber-400">
          {s.warnings.map((w) => (
            <li key={w} className="flex items-start gap-1.5">
              <AlertTriangle className="mt-0.5 size-3.5 shrink-0" />
              {w}
            </li>
          ))}
        </ul>
      )}

      <a
        href={s.sourceUrl}
        target="_blank"
        rel="noopener noreferrer"
        className="inline-flex w-fit items-center gap-1 text-xs text-muted-foreground hover:underline"
      >
        Teikėjo pasiūlymas · kaina patikrinta {s.priceCheckedAt}
        <ExternalLink className="size-3" />
      </a>
    </div>
  );
}

function Figure({ label, value, hint, tone }: { label: string; value: string; hint?: string; tone?: "good" | "bad" }) {
  return (
    <div className="grid gap-0.5 rounded-lg border p-3">
      <span className="text-xs text-muted-foreground">{label}</span>
      <span
        className={cn(
          "text-lg font-semibold tabular-nums",
          tone === "good" && "text-emerald-700 dark:text-emerald-400",
          tone === "bad" && "text-destructive",
        )}
      >
        {value}
      </span>
      {hint && <span className="text-xs text-muted-foreground">{hint}</span>}
    </div>
  );
}
