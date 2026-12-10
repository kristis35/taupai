import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import type { CalculationAssumptions, ExcludedOffer } from "@/lib/api";
import { formatMoney } from "@/lib/contracts/format";

/** Netinkami pasiūlymai su priežastimis (suskleista). */
export function ExcludedOffers({ excluded }: { excluded: ExcludedOffer[] }) {
  if (excluded.length === 0) return null;
  return (
    <details className="rounded-xl border bg-card px-6 py-4 text-sm">
      <summary className="cursor-pointer font-medium">Netinkami pasiūlymai ({excluded.length})</summary>
      <ul className="mt-3 grid gap-2">
        {excluded.map((x) => (
          <li key={x.planId}>
            <span className="font-medium">
              {x.providerName} – {x.planName}
            </span>
            <span className="text-muted-foreground"> · {x.reasons.join(" ")}</span>
          </li>
        ))}
      </ul>
    </details>
  );
}

/** Skaičiavimo prielaidos – išsaugotos kartu su rezultatu. */
export function Assumptions({ assumptions: a }: { assumptions: CalculationAssumptions }) {
  return (
    <Card>
      <CardHeader>
        <CardTitle>Skaičiavimo prielaidos</CardTitle>
        <CardDescription>
          Palyginimas {a.months} mėn. nuo {a.periodStart}, keičiant teikėją {a.switchDate}. Apskaičiuota{" "}
          {a.calculatedOn}.
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-3 text-sm">
        <dl className="grid gap-x-6 gap-y-2 sm:grid-cols-2">
          <Item label="Dabartinė kaina">
            {formatMoney(a.currentMonthlyCost)}/mėn.
            {a.currentDiscountEndDate && a.currentMonthlyCostAfterDiscount !== null
              ? `, nuo ${a.currentDiscountEndDate} – ${formatMoney(a.currentMonthlyCostAfterDiscount)}/mėn.`
              : ""}
          </Item>
          <Item label="Sutarties pabaiga">{a.currentContractEndDate ?? "Neterminuota"}</Item>
          {a.monthlyKwh !== null && (
            <Item label="Suvartojimas">
              {a.monthlyKwh} kWh/mėn. ({a.monthlyKwhSource === "user" ? "nurodėte jūs" : "numatytoji prielaida"})
            </Item>
          )}
          <Item label="Keitimo mokestis">
            {a.terminationFeeApplied ? `${formatMoney(a.switchingFee)} (nutraukiant anksčiau laiko)` : "Netaikomas"}
          </Item>
        </dl>
        <ul className="grid list-disc gap-1 pl-5 text-muted-foreground">
          {a.notes.map((n) => (
            <li key={n}>{n}</li>
          ))}
        </ul>
      </CardContent>
    </Card>
  );
}

function Item({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div>
      <dt className="text-muted-foreground">{label}</dt>
      <dd className="font-medium">{children}</dd>
    </div>
  );
}
