"use client";

import { useState } from "react";
import { Search } from "lucide-react";

import { FormField } from "@/components/forms/form-field";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Label } from "@/components/ui/label";
import { Select } from "@/components/ui/select";
import type { Contract, ElectricityPricing, RecommendationCriteria } from "@/lib/api";
import { formatMoney } from "@/lib/contracts/format";
import { ELECTRICITY_PRICING_LABELS } from "@/lib/offers/format";

const DEFAULT_KWH = 150;

type SwitchWhen = "next" | "end" | "date";

const str = (v: number | null | undefined) => (v === null || v === undefined ? "" : String(v));
const num = (v: string) => (v.trim() === "" ? null : Number(v.replace(",", ".")));

function addDays(iso: string, days: number): string {
  const d = new Date(`${iso}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + days);
  return d.toISOString().slice(0, 10);
}

function nextMonthStart(): string {
  const d = new Date();
  return new Date(Date.UTC(d.getFullYear(), d.getMonth() + 1, 1)).toISOString().slice(0, 10);
}

/** Ankstesnio palyginimo keitimo data → pasirinkimas formoje. */
function initialWhen(previous: string | null | undefined, afterEnd: string | null): SwitchWhen {
  if (!previous || previous === nextMonthStart()) return "next";
  return previous === afterEnd ? "end" : "date";
}

interface Props {
  contract: Contract;
  /** Ankstesnio palyginimo kriterijai – forma užpildoma jais. */
  initial?: RecommendationCriteria;
  running: boolean;
  onSubmit: (criteria: RecommendationCriteria) => void;
  /** Administratoriaus puslapyje – kitas antraštės ir mygtuko tekstas. */
  title?: string;
  description?: string;
  submitLabel?: string;
}

export function CriteriaForm({ contract, initial, running, onSubmit, title, description, submitLabel }: Props) {
  const endsInFuture = contract.endDate !== null && (contract.daysUntilEnd ?? -1) >= 0;
  const afterEnd = endsInFuture ? addDays(contract.endDate!, 1) : null;

  const [monthlyKwh, setMonthlyKwh] = useState(str(initial?.monthlyKwh));
  const [pricing, setPricing] = useState<ElectricityPricing[]>(initial?.electricityPricing ?? []);
  const [minDataGb, setMinDataGb] = useState(str(initial?.minDataGb));
  const [unlimitedData, setUnlimitedData] = useState(initial?.requireUnlimitedData ?? false);
  const [minMbps, setMinMbps] = useState(str(initial?.minDownloadMbps));
  const [maxTerm, setMaxTerm] = useState(str(initial?.maxContractTermMonths));
  const [when, setWhen] = useState<SwitchWhen>(() => initialWhen(initial?.switchDate, afterEnd));
  const [switchDate, setSwitchDate] = useState(initial?.switchDate ?? "");

  function togglePricing(value: ElectricityPricing) {
    setPricing((list) => (list.includes(value) ? list.filter((p) => p !== value) : [...list, value]));
  }

  function submit(e: React.FormEvent) {
    e.preventDefault();
    onSubmit({
      monthlyKwh: contract.category === "Electricity" ? num(monthlyKwh) : null,
      electricityPricing: contract.category === "Electricity" && pricing.length > 0 ? pricing : null,
      minDataGb: contract.category === "Mobile" && !unlimitedData ? num(minDataGb) : null,
      requireUnlimitedData: contract.category === "Mobile" && unlimitedData,
      minDownloadMbps: contract.category === "Internet" ? num(minMbps) : null,
      maxContractTermMonths: num(maxTerm),
      switchDate: when === "end" ? afterEnd : when === "date" && switchDate ? switchDate : null,
    });
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>{title ?? "Jūsų poreikiai"}</CardTitle>
        <CardDescription>
          {description ?? "Pagal juos atrenkami tinkami pasiūlymai. Visi laukai neprivalomi."}
        </CardDescription>
      </CardHeader>
      <CardContent>
        <form className="grid gap-4 sm:grid-cols-2" onSubmit={submit}>
          {contract.category === "Electricity" && (
            <>
              <FormField
                label="Suvartojimas per mėnesį, kWh"
                type="number"
                min={1}
                step="1"
                placeholder={String(DEFAULT_KWH)}
                hint={`Rasite sąskaitoje. Nenurodžius – ${DEFAULT_KWH} kWh (vidutinis būstas pagal LEA).`}
                value={monthlyKwh}
                onChange={(e) => setMonthlyKwh(e.target.value)}
              />
              <fieldset className="grid content-start gap-2">
                <legend className="mb-2 text-sm font-medium">Tinkama kainodara</legend>
                {(Object.keys(ELECTRICITY_PRICING_LABELS) as ElectricityPricing[]).map((p) => (
                  <label key={p} className="flex items-center gap-2 text-sm">
                    <input type="checkbox" checked={pricing.includes(p)} onChange={() => togglePricing(p)} />
                    {ELECTRICITY_PRICING_LABELS[p]}
                  </label>
                ))}
                <span className="text-sm text-muted-foreground">Nieko nepažymėjus – visos.</span>
              </fieldset>
            </>
          )}
          {contract.category === "Mobile" && (
            <>
              <FormField
                label="Reikia duomenų, GB/mėn."
                type="number"
                min={0}
                step="1"
                disabled={unlimitedData}
                value={unlimitedData ? "" : minDataGb}
                onChange={(e) => setMinDataGb(e.target.value)}
              />
              <label className="flex items-center gap-2 self-end pb-2 text-sm">
                <input type="checkbox" checked={unlimitedData} onChange={(e) => setUnlimitedData(e.target.checked)} />
                Reikia neribotų duomenų
              </label>
            </>
          )}
          {contract.category === "Internet" && (
            <FormField
              label="Mažiausia sparta, Mb/s"
              type="number"
              min={1}
              step="1"
              value={minMbps}
              onChange={(e) => setMinMbps(e.target.value)}
            />
          )}
          <div className="grid content-start gap-2">
            <Label htmlFor="max-term">Naujo plano įsipareigojimas</Label>
            <Select id="max-term" value={maxTerm} onChange={(e) => setMaxTerm(e.target.value)}>
              <option value="">Nesvarbu</option>
              <option value="0">Tik be įsipareigojimo</option>
              <option value="12">Iki 12 mėn.</option>
              <option value="24">Iki 24 mėn.</option>
            </Select>
          </div>
          <fieldset className="grid content-start gap-2 sm:col-span-2">
            <legend className="mb-2 text-sm font-medium">Kada keistumėte teikėją</legend>
            <label className="flex items-center gap-2 text-sm">
              <input type="radio" name="when" checked={when === "next"} onChange={() => setWhen("next")} />
              Nuo kito mėnesio
              {endsInFuture && contract.terminationFee !== null && contract.terminationFee > 0 && (
                <span className="text-muted-foreground">
                  (bus pridėtas nutraukimo mokestis {formatMoney(contract.terminationFee)})
                </span>
              )}
            </label>
            {afterEnd && (
              <label className="flex items-center gap-2 text-sm">
                <input type="radio" name="when" checked={when === "end"} onChange={() => setWhen("end")} />
                Pasibaigus sutarčiai ({afterEnd})
              </label>
            )}
            <label className="flex flex-wrap items-center gap-2 text-sm">
              <input type="radio" name="when" checked={when === "date"} onChange={() => setWhen("date")} />
              Nurodyta data
              {when === "date" && (
                <input
                  type="date"
                  aria-label="Keitimo data"
                  className="h-8 rounded-md border px-2"
                  value={switchDate}
                  onChange={(e) => setSwitchDate(e.target.value)}
                />
              )}
            </label>
          </fieldset>
          <div className="flex justify-end sm:col-span-2">
            <Button type="submit" disabled={running}>
              <Search />
              {running ? "Skaičiuojama…" : (submitLabel ?? "Palyginti")}
            </Button>
          </div>
        </form>
      </CardContent>
    </Card>
  );
}
