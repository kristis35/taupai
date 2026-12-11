"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { FormField } from "@/components/forms/form-field";
import { SwitchSummaryView } from "@/components/switching/switch-summary";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { switchRequestsApi, type AuthorizationType, type SwitchSummary } from "@/lib/api";
import { formatDate } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

interface Props {
  recommendationId: string;
  planId: string;
}

/**
 * „Sutvarkyk už mane“: pirma rodoma galutinė suvestinė (kaina, sutaupymas, mokesčiai, sąlygos), tada klientas
 * atskirai pažymi kiekvieną sutikimą ir patvirtina.
 */
export function SwitchDialogContent({ recommendationId, planId }: Props) {
  const { user } = useAuth();
  const householdId = user?.householdId;
  const router = useRouter();
  const [summary, setSummary] = useState<SwitchSummary | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);

  useEffect(() => {
    if (!householdId) return;
    let cancelled = false;
    switchRequestsApi.preview(householdId, { recommendationId, planId }).then(
      (s) => !cancelled && setSummary(s),
      (e) => !cancelled && setLoadError(errorMessage(e, "Nepavyko paruošti suvestinės.")),
    );
    return () => {
      cancelled = true;
    };
  }, [householdId, recommendationId, planId]);

  return (
    <>
      <DialogHeader>
        <DialogTitle>Sutvarkyk už mane</DialogTitle>
        <DialogDescription>
          Peržiūrėkite galutinę kainą ir sąlygas. Teikėją pakeisime tik gavę jūsų patvirtinimą ir sutikimus.
        </DialogDescription>
      </DialogHeader>
      {loadError ? (
        <Alert variant="destructive">{loadError}</Alert>
      ) : !summary ? (
        <p className="text-muted-foreground">Ruošiama suvestinė…</p>
      ) : (
        <ConfirmForm
          summary={summary}
          canSubmit={user?.householdRole === "Owner"}
          onSubmitted={(id) => router.push(`/switch-requests/${id}`)}
        />
      )}
    </>
  );
}

function ConfirmForm({
  summary,
  canSubmit,
  onSubmitted,
}: {
  summary: SwitchSummary;
  canSubmit: boolean;
  onSubmitted: (id: string) => void;
}) {
  const { user } = useAuth();
  const [confirmed, setConfirmed] = useState(false);
  const [consents, setConsents] = useState<AuthorizationType[]>([]);
  const [phone, setPhone] = useState("");
  const [note, setNote] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const allConsents = summary.consents.every((c) => consents.includes(c.type));

  function toggle(type: AuthorizationType, on: boolean) {
    setConsents((list) => (on ? [...list.filter((t) => t !== type), type] : list.filter((t) => t !== type)));
  }

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    if (!user) return;
    setSaving(true);
    setError(null);
    try {
      const created = await switchRequestsApi.create(user.householdId, {
        recommendationId: summary.recommendationId,
        planId: summary.planId,
        summaryConfirmed: confirmed,
        consentVersion: summary.consentVersion,
        consents,
        contactPhone: phone.trim() || null,
        note: note.trim() || null,
      });
      onSubmitted(created.id);
    } catch (err) {
      setError(errorMessage(err, "Nepavyko pateikti užklausos."));
      setSaving(false);
    }
  }

  return (
    <form onSubmit={submit} className="grid gap-5">
      <SwitchSummaryView summary={summary} />
      <p className="text-xs text-muted-foreground">
        Suvestinė galioja iki {formatDate(summary.validUntil)} – vėliau kainas reikės palyginti iš naujo.
      </p>

      <fieldset className="grid gap-3 border-t pt-4" disabled={!canSubmit || saving}>
        <legend className="sr-only">Patvirtinimas ir sutikimai</legend>
        <label className="flex items-start gap-2 text-sm font-medium">
          <input
            type="checkbox"
            className="mt-0.5"
            checked={confirmed}
            onChange={(e) => setConfirmed(e.target.checked)}
          />
          Susipažinau su galutine kaina, sutaupymu, mokesčiais ir keitimo sąlygomis.
        </label>
        {summary.consents.map((c) => (
          <label key={c.type} className="flex items-start gap-2 rounded-lg border p-3 text-sm">
            <input
              type="checkbox"
              className="mt-0.5"
              checked={consents.includes(c.type)}
              onChange={(e) => toggle(c.type, e.target.checked)}
            />
            <span className="grid gap-1">
              <span className="font-medium">{c.title}</span>
              <span className="text-muted-foreground">{c.text}</span>
            </span>
          </label>
        ))}
        <div className="grid gap-3 sm:grid-cols-2">
          <FormField
            label="Kontaktinis telefonas"
            type="tel"
            value={phone}
            onChange={(e) => setPhone(e.target.value)}
            maxLength={32}
            placeholder="+370 6xx xxxxx"
            hint="Jei teikėjui ar mums kiltų klausimų."
          />
          <div className="grid content-start gap-2">
            <Label htmlFor="switch-note">Pastaba (neprivaloma)</Label>
            <Textarea
              id="switch-note"
              value={note}
              onChange={(e) => setNote(e.target.value)}
              maxLength={1000}
              className="min-h-9"
            />
          </div>
        </div>
      </fieldset>

      {!canSubmit && (
        <Alert>Keitimą gali patvirtinti tik namų ūkio savininkas – jis turi duoti įgaliojimą ir sutikimus.</Alert>
      )}
      {error && <Alert variant="destructive">{error}</Alert>}
      <div className="flex justify-end">
        <Button type="submit" disabled={!canSubmit || !confirmed || !allConsents || saving}>
          {saving ? "Pateikiama…" : "Patvirtinti ir pateikti"}
        </Button>
      </div>
    </form>
  );
}
