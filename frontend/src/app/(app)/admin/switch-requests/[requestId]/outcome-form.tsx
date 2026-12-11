"use client";

import { useState } from "react";

import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { adminSwitchRequestsApi, type AdminSwitchRequest, type SwitchOutcome } from "@/lib/api";
import { formatDateTime, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

const str = (v: number | null) => (v === null ? "" : String(v));
const num = (v: string) => (v.trim() === "" ? null : Number(v.replace(",", ".")));

/**
 * Faktinis sutaupymas ir paslaugos mokestis (ADM-06). Mokestis įvedamas rankiniu būdu – kainodara dar nenuspręsta.
 * Klientas šių duomenų nemato.
 */
export function OutcomeForm({
  data,
  onChange,
}: {
  data: AdminSwitchRequest;
  onChange: (d: AdminSwitchRequest) => void;
}) {
  const o = data.outcome;
  const [savings, setSavings] = useState(str(o.actualSavings));
  const [months, setMonths] = useState(
    str(o.actualSavingsMonths ?? (o.actualSavings === null ? o.expectedMonths : null)),
  );
  const [savingsNote, setSavingsNote] = useState(o.actualSavingsNote ?? "");
  const [fee, setFee] = useState(str(o.serviceFee));
  const [feeNote, setFeeNote] = useState(o.serviceFeeNote ?? "");
  const [paidOn, setPaidOn] = useState(o.serviceFeePaidOn ?? "");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError(null);
    setSaved(false);
    const actualSavings = num(savings);
    try {
      const updated = await adminSwitchRequestsApi.recordOutcome(data.request.id, {
        actualSavings,
        actualSavingsMonths: actualSavings === null ? null : num(months),
        actualSavingsNote: savingsNote.trim() || null,
        serviceFee: num(fee),
        serviceFeeNote: feeNote.trim() || null,
        serviceFeePaidOn: num(fee) === null ? null : paidOn || null,
      });
      onChange(updated);
      setSaved(true);
    } catch (err) {
      setError(errorMessage(err, "Nepavyko išsaugoti."));
    } finally {
      setSaving(false);
    }
  }

  if (!o.canRecord)
    return (
      <Card>
        <CardHeader>
          <CardTitle>Rezultatas</CardTitle>
          <CardDescription>
            Faktinį sutaupymą ir paslaugos mokestį galėsite užregistruoti, kai užklausa bus užbaigta.
          </CardDescription>
        </CardHeader>
        <CardContent>
          <Expected outcome={o} />
        </CardContent>
      </Card>
    );

  return (
    <Card>
      <CardHeader>
        <CardTitle>Rezultatas</CardTitle>
        <CardDescription>Klientas šių duomenų nemato. Pakeitimai įrašomi į vidines pastabas.</CardDescription>
      </CardHeader>
      <CardContent>
        <form onSubmit={submit} className="grid gap-4">
          <Expected outcome={o} />
          <fieldset className="grid gap-3">
            <legend className="mb-2 text-sm font-medium">Faktinis sutaupymas</legend>
            <div className="grid gap-3 sm:grid-cols-2">
              <FormField
                id="actual-savings"
                label="Sutaupyta, €"
                inputMode="decimal"
                value={savings}
                onChange={(e) => setSavings(e.target.value)}
                placeholder="Neigiamas – kainavo daugiau"
              />
              <FormField
                id="actual-months"
                label="Per kiek mėnesių"
                type="number"
                min={1}
                max={60}
                value={months}
                onChange={(e) => setMonths(e.target.value)}
                required={savings.trim() !== ""}
              />
            </div>
            <div className="grid gap-2">
              <Label htmlFor="actual-note">Kaip nustatyta</Label>
              <Textarea
                id="actual-note"
                value={savingsNote}
                onChange={(e) => setSavingsNote(e.target.value)}
                maxLength={1000}
                className="min-h-9"
                placeholder="Pvz. pagal 3 naujas sąskaitas"
              />
            </div>
            {o.actualAnnualSavings !== null && (
              <p className="text-xs text-muted-foreground">
                Per metus: {formatMoney(o.actualAnnualSavings)}
                {o.actualSavingsRecordedAt ? ` · užregistruota ${formatDateTime(o.actualSavingsRecordedAt)}` : ""}
              </p>
            )}
          </fieldset>
          <fieldset className="grid gap-3 border-t pt-4">
            <legend className="mb-2 pt-4 text-sm font-medium">Paslaugos mokestis</legend>
            <div className="grid gap-3 sm:grid-cols-2">
              <FormField
                id="service-fee"
                label="Suma, €"
                inputMode="decimal"
                value={fee}
                onChange={(e) => setFee(e.target.value)}
              />
              <FormField
                id="fee-paid"
                label="Apmokėta (data)"
                type="date"
                value={paidOn}
                onChange={(e) => setPaidOn(e.target.value)}
                disabled={fee.trim() === ""}
              />
            </div>
            <div className="grid gap-2">
              <Label htmlFor="fee-note">Pastaba</Label>
              <Textarea
                id="fee-note"
                value={feeNote}
                onChange={(e) => setFeeNote(e.target.value)}
                maxLength={1000}
                className="min-h-9"
                placeholder="Pvz. sąskaitos numeris, sutartas dydis"
              />
            </div>
            {o.serviceFeeRecordedAt && (
              <p className="text-xs text-muted-foreground">Užregistruota {formatDateTime(o.serviceFeeRecordedAt)}</p>
            )}
          </fieldset>
          {error && <Alert variant="destructive">{error}</Alert>}
          {saved && <Alert>Išsaugota.</Alert>}
          <Button type="submit" className="w-fit" disabled={saving}>
            {saving ? "Saugoma…" : "Išsaugoti rezultatą"}
          </Button>
        </form>
      </CardContent>
    </Card>
  );
}

function Expected({ outcome }: { outcome: SwitchOutcome }) {
  return (
    <p className="text-sm">
      <span className="text-muted-foreground">Numatytas sutaupymas pagal kliento patvirtintą suvestinę: </span>
      <span className="font-medium tabular-nums">{formatMoney(outcome.expectedSavings)}</span>
      <span className="text-muted-foreground"> per {outcome.expectedMonths} mėn.</span>
    </p>
  );
}
