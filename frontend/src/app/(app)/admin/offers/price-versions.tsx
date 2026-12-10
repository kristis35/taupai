"use client";

import { useState } from "react";
import { ExternalLink, Pencil, Plus, Trash2 } from "lucide-react";

import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { offerAdminApi, type PlanPriceVersion, type ServicePlan } from "@/lib/api";
import { formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { formatKwhPrice } from "@/lib/offers/format";
import { isStale, todayIso } from "./plan-dates";

interface Props {
  plan: ServicePlan;
  /** Naujausios pirmos. */
  versions: PlanPriceVersion[];
  onChange: (versions: PlanPriceVersion[]) => void;
}

const byNewest = (a: PlanPriceVersion, b: PlanPriceVersion) => b.validFrom.localeCompare(a.validFrom);

export function PriceVersions({ plan, versions, onChange }: Props) {
  const [editing, setEditing] = useState<{ version: PlanPriceVersion | null } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const electricity = plan.category === "Electricity";

  function onSaved(saved: PlanPriceVersion) {
    onChange([...versions.filter((v) => v.id !== saved.id), saved].sort(byNewest));
    setEditing(null);
  }

  async function onDelete(version: PlanPriceVersion) {
    if (!window.confirm(`Ištrinti kainą, galiojančią nuo ${version.validFrom}?`)) return;
    setError(null);
    try {
      await offerAdminApi.deletePrice(version.id);
      onChange(versions.filter((v) => v.id !== version.id));
    } catch (e) {
      setError(errorMessage(e, "Nepavyko ištrinti kainos."));
    }
  }

  return (
    <Card>
      <CardHeader className="flex flex-row flex-wrap items-start justify-between gap-4">
        <div className="grid gap-1.5">
          <CardTitle>Kainų versijos</CardTitle>
          <CardDescription>
            Sumos su PVM{electricity ? ", kWh kaina – galutinė su persiuntimu" : ""}. Laikotarpiai negali persidengti;
            pasikeitus kainai nurodykite senosios pabaigą ir pridėkite naują.
          </CardDescription>
        </div>
        <Button onClick={() => setEditing({ version: null })}>
          <Plus />
          Nauja kaina
        </Button>
      </CardHeader>
      <CardContent className="grid gap-4">
        {error && <Alert variant="destructive">{error}</Alert>}
        {versions.length === 0 ? (
          <p className="text-sm text-muted-foreground">Kainų dar nėra – be kainos pasiūlymas nerekomenduojamas.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead className="text-left text-muted-foreground">
                <tr className="border-b">
                  <th className="py-2 pr-4 font-medium">Galioja</th>
                  <th className="py-2 pr-4 font-medium">Mėn. mokestis</th>
                  {electricity && <th className="py-2 pr-4 font-medium">kWh kaina</th>}
                  <th className="py-2 pr-4 font-medium">Nuolaida / vienkartinis</th>
                  <th className="py-2 pr-4 font-medium">Šaltinis</th>
                  <th className="py-2 font-medium" />
                </tr>
              </thead>
              <tbody className="divide-y">
                {versions.map((v) => (
                  <tr key={v.id} className="align-top">
                    <td className="py-2 pr-4 whitespace-nowrap">
                      {v.validFrom} – {v.validTo ?? "…"}
                    </td>
                    <td className="py-2 pr-4 tabular-nums">{formatMoney(v.monthlyFee)}</td>
                    {electricity && (
                      <td className="py-2 pr-4 tabular-nums">
                        {v.energyPricePerKwh !== null ? formatKwhPrice(v.energyPricePerKwh) : "—"}
                      </td>
                    )}
                    <td className="py-2 pr-4 text-xs">
                      {v.discountedMonthlyFee !== null && (
                        <div>
                          {formatMoney(v.discountedMonthlyFee)} pirmus {v.discountMonths} mėn.
                        </div>
                      )}
                      {v.oneTimeFee !== null && <div>Vienkartinis {formatMoney(v.oneTimeFee)}</div>}
                      {v.discountedMonthlyFee === null && v.oneTimeFee === null && "—"}
                    </td>
                    <td className="py-2 pr-4 text-xs">
                      <a
                        href={v.sourceUrl}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="inline-flex items-center gap-1 hover:underline"
                      >
                        Patikrinta {v.checkedAt}
                        <ExternalLink className="size-3" />
                      </a>
                      {isStale(v.checkedAt) && <div className="text-amber-700">Senesnė nei 30 d.</div>}
                      {v.notes && <div className="mt-1 max-w-xs text-muted-foreground">{v.notes}</div>}
                    </td>
                    <td className="py-2 text-right whitespace-nowrap">
                      <Button
                        variant="ghost"
                        size="icon-sm"
                        aria-label={`Redaguoti kainą nuo ${v.validFrom}`}
                        onClick={() => setEditing({ version: v })}
                      >
                        <Pencil />
                      </Button>
                      <Button
                        variant="ghost"
                        size="icon-sm"
                        aria-label={`Ištrinti kainą nuo ${v.validFrom}`}
                        onClick={() => void onDelete(v)}
                      >
                        <Trash2 />
                      </Button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </CardContent>
      <Dialog open={editing !== null} onOpenChange={(open) => !open && setEditing(null)}>
        <DialogContent className="max-w-xl">
          {editing && <PriceForm plan={plan} version={editing.version} onSaved={onSaved} />}
        </DialogContent>
      </Dialog>
    </Card>
  );
}

const str = (v: number | null | undefined) => (v === null || v === undefined ? "" : String(v));
const num = (v: string) => (v.trim() === "" ? null : Number(v.replace(",", ".")));

function PriceForm({
  plan,
  version,
  onSaved,
}: {
  plan: ServicePlan;
  version: PlanPriceVersion | null;
  onSaved: (v: PlanPriceVersion) => void;
}) {
  const electricity = plan.category === "Electricity";
  const [validFrom, setValidFrom] = useState(version?.validFrom ?? todayIso());
  const [validTo, setValidTo] = useState(version?.validTo ?? "");
  const [monthlyFee, setMonthlyFee] = useState(str(version?.monthlyFee));
  const [kwh, setKwh] = useState(str(version?.energyPricePerKwh));
  const [discounted, setDiscounted] = useState(str(version?.discountedMonthlyFee));
  const [discountMonths, setDiscountMonths] = useState(str(version?.discountMonths));
  const [oneTimeFee, setOneTimeFee] = useState(str(version?.oneTimeFee));
  const [sourceUrl, setSourceUrl] = useState(version?.sourceUrl ?? plan.sourceUrl);
  const [checkedAt, setCheckedAt] = useState(version?.checkedAt ?? todayIso());
  const [notes, setNotes] = useState(version?.notes ?? "");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function onSubmit(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError(null);
    const request = {
      validFrom,
      validTo: validTo || null,
      monthlyFee: num(monthlyFee) ?? 0,
      energyPricePerKwh: electricity ? num(kwh) : null,
      discountedMonthlyFee: num(discounted),
      discountMonths: num(discountMonths),
      oneTimeFee: num(oneTimeFee),
      sourceUrl: sourceUrl.trim(),
      checkedAt,
      notes: notes.trim() || null,
    };
    try {
      onSaved(
        version ? await offerAdminApi.updatePrice(version.id, request) : await offerAdminApi.addPrice(plan.id, request),
      );
    } catch (err) {
      setError(errorMessage(err, "Nepavyko išsaugoti kainos."));
      setSaving(false);
    }
  }

  return (
    <form className="grid gap-4 sm:grid-cols-2" onSubmit={(e) => void onSubmit(e)}>
      <DialogHeader className="sm:col-span-2">
        <DialogTitle>{version ? "Redaguoti kainą" : "Nauja kaina"}</DialogTitle>
        <DialogDescription>
          {plan.providerName} – {plan.name}
        </DialogDescription>
      </DialogHeader>
      <FormField
        label="Galioja nuo"
        type="date"
        required
        value={validFrom}
        onChange={(e) => setValidFrom(e.target.value)}
      />
      <FormField
        label="Galioja iki (imtinai)"
        type="date"
        hint="Tuščia – neribotai."
        value={validTo}
        onChange={(e) => setValidTo(e.target.value)}
      />
      <FormField
        label="Mėnesio mokestis, €"
        type="number"
        min={0}
        step="0.01"
        required
        value={monthlyFee}
        onChange={(e) => setMonthlyFee(e.target.value)}
      />
      {electricity ? (
        <FormField
          label="kWh kaina, €"
          type="number"
          min={0}
          step="0.00001"
          required
          hint="Galutinė su persiuntimu ir PVM."
          value={kwh}
          onChange={(e) => setKwh(e.target.value)}
        />
      ) : (
        <div />
      )}
      <FormField
        label="Mokestis su nuolaida, €"
        type="number"
        min={0}
        step="0.01"
        value={discounted}
        onChange={(e) => setDiscounted(e.target.value)}
      />
      <FormField
        label="Nuolaida taikoma, mėn."
        type="number"
        min={1}
        max={60}
        value={discountMonths}
        onChange={(e) => setDiscountMonths(e.target.value)}
      />
      <FormField
        label="Vienkartinis mokestis, €"
        type="number"
        min={0}
        step="0.01"
        hint="Aktyvacija, pajungimas."
        value={oneTimeFee}
        onChange={(e) => setOneTimeFee(e.target.value)}
      />
      <FormField
        label="Patikrinta"
        type="date"
        required
        value={checkedAt}
        onChange={(e) => setCheckedAt(e.target.value)}
      />
      <FormField
        label="Šaltinio nuoroda"
        type="url"
        required
        className="sm:col-span-2"
        value={sourceUrl}
        onChange={(e) => setSourceUrl(e.target.value)}
      />
      <FormField
        label="Pastabos"
        className="sm:col-span-2"
        maxLength={1000}
        value={notes}
        onChange={(e) => setNotes(e.target.value)}
      />
      {error && (
        <Alert variant="destructive" className="sm:col-span-2">
          {error}
        </Alert>
      )}
      <div className="flex justify-end sm:col-span-2">
        <Button type="submit" disabled={saving}>
          {saving ? "Saugoma…" : "Išsaugoti"}
        </Button>
      </div>
    </form>
  );
}
