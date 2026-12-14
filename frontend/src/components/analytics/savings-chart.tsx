"use client";

import { useState } from "react";

import type { SavingsConfidence, SavingsMonth } from "@/lib/api";
import { formatMoney } from "@/lib/contracts/format";
import { CONFIDENCE_LABELS, formatMonth } from "@/lib/next/format";

/** Spalvos – patikrintos (dataviz validatorius) 1–3 kategorinės vietos, šviesiam ir tamsiam režimui. */
const SERIES: { key: "verified" | "estimated" | "selfReported"; confidence: SavingsConfidence; swatch: string }[] = [
  { key: "verified", confidence: "Verified", swatch: "bg-[#257de0] dark:bg-[#338ced]" },
  { key: "estimated", confidence: "Estimated", swatch: "bg-[#f47230] dark:bg-[#e76624]" },
  { key: "selfReported", confidence: "SelfReported", swatch: "bg-[#00b894] dark:bg-[#00a888]" },
];

const short = new Intl.DateTimeFormat("lt-LT", { month: "short" });

/** Sutaupymai pagal mėnesius: sudėtinės stulpelinės pagal patikimumą, su paaiškinimu užvedus ir lentele. */
export function SavingsChart({ months }: { months: SavingsMonth[] }) {
  const [hover, setHover] = useState<number | null>(null);
  const max = Math.max(...months.map((m) => m.total), 0);
  if (months.length === 0 || max <= 0)
    return (
      <p className="text-sm text-muted-foreground">Sutaupymų dar nėra – jie atsiras po pirmo keitimo ar atsisakymo.</p>
    );
  const scale = niceMax(max);
  const used = SERIES.filter((s) => months.some((m) => m[s.key] > 0));
  const h = hover !== null ? months[hover] : null;

  return (
    <div className="grid gap-3">
      {used.length > 1 && (
        <ul className="flex flex-wrap gap-4 text-xs text-muted-foreground" aria-label="Legenda">
          {used.map((s) => (
            <li key={s.key} className="flex items-center gap-1.5">
              <span className={`size-2.5 rounded-sm ${s.swatch}`} aria-hidden />
              {CONFIDENCE_LABELS[s.confidence]}
            </li>
          ))}
        </ul>
      )}
      <div className="relative grid grid-cols-[auto_1fr] gap-2" role="img" aria-label="Sutaupymai pagal mėnesius">
        <div className="flex h-48 flex-col justify-between text-right text-xs text-muted-foreground tabular-nums">
          <span>{formatMoney(scale)}</span>
          <span>{formatMoney(scale / 2)}</span>
          <span>0</span>
        </div>
        <div className="relative h-48 border-b">
          <div className="pointer-events-none absolute inset-x-0 top-0 border-t border-dashed border-border/60" />
          <div className="pointer-events-none absolute inset-x-0 top-1/2 border-t border-dashed border-border/60" />
          <div className="absolute inset-0 flex items-end gap-1">
            {months.map((m, i) => (
              <div
                key={m.month}
                className="flex h-full flex-1 cursor-default flex-col justify-end"
                onMouseEnter={() => setHover(i)}
                onMouseLeave={() => setHover(null)}
              >
                <div
                  className={`mx-auto flex w-full max-w-8 flex-col-reverse gap-[2px] overflow-hidden rounded-t-[4px] ${hover === i ? "opacity-100" : hover !== null ? "opacity-60" : ""}`}
                  style={{ height: `${(m.total / scale) * 100}%` }}
                >
                  {SERIES.map((s) =>
                    m[s.key] > 0 ? (
                      <div key={s.key} className={s.swatch} style={{ flexGrow: m[s.key], minHeight: 1 }} />
                    ) : null,
                  )}
                </div>
              </div>
            ))}
          </div>
          {h && hover !== null && (
            <div
              className="pointer-events-none absolute top-0 z-10 w-48 rounded-md border bg-popover p-2 text-xs shadow-md"
              style={{
                left: `${((hover + 0.5) / months.length) * 100}%`,
                transform: `translateX(${hover > months.length / 2 ? "-105%" : "5%"})`,
              }}
            >
              <p className="mb-1 font-medium">{formatMonth(h.month)}</p>
              {SERIES.filter((s) => h[s.key] > 0).map((s) => (
                <p key={s.key} className="flex items-center justify-between gap-2">
                  <span className="flex items-center gap-1.5">
                    <span className={`size-2 rounded-sm ${s.swatch}`} />
                    {CONFIDENCE_LABELS[s.confidence]}
                  </span>
                  <span className="tabular-nums">{formatMoney(h[s.key])}</span>
                </p>
              ))}
              <p className="mt-1 flex justify-between border-t pt-1 font-medium">
                <span>Iš viso</span>
                <span className="tabular-nums">{formatMoney(h.total)}</span>
              </p>
            </div>
          )}
        </div>
        <span />
        <div className="flex gap-1 text-center text-xs text-muted-foreground">
          {months.map((m, i) => (
            <span key={m.month} className="flex-1 truncate">
              {months.length <= 12 || i % 2 === 0 ? short.format(new Date(`${m.month.slice(0, 7)}-15`)) : ""}
            </span>
          ))}
        </div>
      </div>
      <details className="text-sm">
        <summary className="cursor-pointer text-muted-foreground">Rodyti lentele</summary>
        <table className="mt-2 w-full text-left">
          <thead className="border-b text-muted-foreground">
            <tr>
              <th className="py-1 font-medium">Mėnuo</th>
              {SERIES.map((s) => (
                <th key={s.key} className="py-1 text-right font-medium">
                  {CONFIDENCE_LABELS[s.confidence]}
                </th>
              ))}
              <th className="py-1 text-right font-medium">Iš viso</th>
            </tr>
          </thead>
          <tbody>
            {months.map((m) => (
              <tr key={m.month} className="border-b">
                <td className="py-1">{formatMonth(m.month)}</td>
                {SERIES.map((s) => (
                  <td key={s.key} className="py-1 text-right tabular-nums">
                    {formatMoney(m[s.key])}
                  </td>
                ))}
                <td className="py-1 text-right font-medium tabular-nums">{formatMoney(m.total)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </details>
    </div>
  );
}

function niceMax(value: number): number {
  const exp = 10 ** Math.floor(Math.log10(value));
  for (const step of [1, 2, 2.5, 5, 10]) if (step * exp >= value) return step * exp;
  return 10 * exp;
}
