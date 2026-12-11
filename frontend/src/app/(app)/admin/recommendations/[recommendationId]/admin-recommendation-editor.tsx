"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { ArrowLeft, Send, Trash2 } from "lucide-react";

import { CriteriaForm } from "@/app/(app)/contracts/[contractId]/offers/criteria-form";
import { OfferCard } from "@/app/(app)/contracts/[contractId]/offers/offer-card";
import { Assumptions, ExcludedOffers } from "@/app/(app)/contracts/[contractId]/offers/recommendation-details";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { adminRecommendationsApi, type AdminRecommendation, type RecommendationCriteria } from "@/lib/api";
import { CATEGORY_LABELS, formatDate, formatDateTime, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { RECOMMENDATION_ORIGIN_LABELS } from "@/lib/recommendations/format";
import { RecommendationStatusBadge } from "../status-badge";

interface Draft {
  hidden: string[];
  recommended: string | null;
  note: string;
}

const toDraft = (d: AdminRecommendation): Draft => ({
  hidden: d.hiddenPlanIds,
  recommended: d.recommendation.recommendedPlanId,
  note: d.recommendation.adminNote ?? "",
});

export function AdminRecommendationEditor({ recommendationId }: { recommendationId: string }) {
  const router = useRouter();
  const [data, setData] = useState<AdminRecommendation | null>(null);
  const [draft, setDraft] = useState<Draft>({ hidden: [], recommended: null, note: "" });
  const [busy, setBusy] = useState<"recalc" | "save" | "send" | "delete" | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);

  function load(d: AdminRecommendation) {
    setData(d);
    setDraft(toDraft(d));
  }

  useEffect(() => {
    let cancelled = false;
    adminRecommendationsApi.get(recommendationId).then(
      (d) => {
        if (cancelled) return;
        setData(d);
        setDraft(toDraft(d));
      },
      (e) => !cancelled && setError(errorMessage(e, "Nepavyko įkelti rekomendacijos.")),
    );
    return () => {
      cancelled = true;
    };
  }, [recommendationId]);

  if (error && !data) return <Alert variant="destructive">{error}</Alert>;
  if (!data) return <p className="text-muted-foreground">Kraunama…</p>;

  const r = data.recommendation;
  const saved = toDraft(data);
  const dirty =
    draft.note.trim() !== saved.note.trim() ||
    draft.recommended !== saved.recommended ||
    [...draft.hidden].sort().join() !== [...saved.hidden].sort().join();
  const visible = r.offers.filter((o) => !draft.hidden.includes(o.planId));
  const best = visible[0];

  async function run<T>(kind: NonNullable<typeof busy>, action: () => Promise<T>, fallback: string): Promise<T | null> {
    setBusy(kind);
    setError(null);
    setMessage(null);
    try {
      return await action();
    } catch (e) {
      setError(errorMessage(e, fallback));
      return null;
    } finally {
      setBusy(null);
    }
  }

  const update = () =>
    adminRecommendationsApi.update(r.id, {
      hiddenPlanIds: draft.hidden,
      recommendedPlanId: draft.recommended,
      adminNote: draft.note.trim() || null,
    });

  async function recalculate(criteria: RecommendationCriteria) {
    // Pirma išsaugome pakeitimus, kad perskaičiavus jie neprapultų.
    const result = await run(
      "recalc",
      async () => {
        if (dirty) await update();
        return adminRecommendationsApi.recalculate(r.id, criteria);
      },
      "Nepavyko perskaičiuoti.",
    );
    if (result) {
      load(result);
      setMessage("Perskaičiuota pagal naujus kriterijus.");
    }
  }

  async function save() {
    const result = await run("save", update, "Nepavyko išsaugoti.");
    if (result) {
      load(result);
      setMessage("Juodraštis išsaugotas.");
    }
  }

  async function send() {
    if (!window.confirm(`Išsiųsti rekomendaciją klientui „${data!.householdName}“? Po to jos keisti nebebus galima.`))
      return;
    const result = await run(
      "send",
      async () => {
        if (dirty) await update();
        return adminRecommendationsApi.send(r.id);
      },
      "Nepavyko išsiųsti.",
    );
    if (result) {
      load(result);
      setMessage("Rekomendacija patvirtinta ir išsiųsta klientui.");
    }
  }

  async function remove() {
    if (!window.confirm("Ištrinti šį juodraštį?")) return;
    const ok = await run("delete", () => adminRecommendationsApi.delete(r.id), "Nepavyko ištrinti.");
    if (ok !== null) router.push(`/admin/clients/${data!.householdId}`);
  }

  function toggleHidden(planId: string) {
    setDraft((d) => {
      const hide = !d.hidden.includes(planId);
      return {
        ...d,
        hidden: hide ? [...d.hidden, planId] : d.hidden.filter((h) => h !== planId),
        recommended: hide && d.recommended === planId ? null : d.recommended,
      };
    });
  }

  const editable = data.canEdit;

  return (
    <div className="grid gap-6">
      <div className="grid gap-2">
        <Link
          href={`/admin/clients/${data.householdId}`}
          className="inline-flex w-fit items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="size-4" />
          {data.householdName}
        </Link>
        <div className="flex flex-wrap items-center gap-3">
          <h2 className="text-xl font-semibold tracking-tight">
            {CATEGORY_LABELS[r.category]}: {r.currentProviderName}
            {r.currentPlanName ? ` (${r.currentPlanName})` : ""}
          </h2>
          <RecommendationStatusBadge status={r.status} />
        </div>
        <p className="text-sm text-muted-foreground">
          {RECOMMENDATION_ORIGIN_LABELS[r.origin]}
          {data.createdByName ? ` (${data.createdByName})` : ""} · apskaičiuota {formatDateTime(r.createdAt)}
          {r.sentAt
            ? ` · išsiųsta ${formatDateTime(r.sentAt)}${data.reviewedByName ? `, patvirtino ${data.reviewedByName}` : ""}`
            : ` · skaičiavimas galioja iki ${formatDate(data.validUntil)}`}
        </p>
      </div>

      {editable && data.contract && (
        <CriteriaForm
          key={`${r.id}-${r.assumptions.calculatedOn}-${r.createdAt}`}
          contract={data.contract}
          initial={r.criteria}
          running={busy === "recalc"}
          onSubmit={(c) => void recalculate(c)}
          title="Kriterijai"
          description="Pataisykite kliento poreikius (pvz. suvartojimą) ir perskaičiuokite. Pasirinkimai žemiau išlieka."
          submitLabel="Perskaičiuoti"
        />
      )}

      <Card>
        <CardHeader>
          <CardTitle>Ką matys klientas</CardTitle>
          <CardDescription>
            {editable
              ? "Paslėpkite netinkamus pasiūlymus, pažymėkite rekomenduojamą ir parašykite komentarą. Klientas nieko nemato, kol nepatvirtinsite."
              : r.status === "Sent"
                ? "Rekomendacija jau matoma klientui – keisti negalima."
                : ""}
          </CardDescription>
        </CardHeader>
        <CardContent className="grid gap-4">
          <div className="grid gap-4 sm:grid-cols-3">
            <Figure label={`Dabartinė sutartis per ${r.months} mėn.`} value={formatMoney(r.currentCost)} />
            <Figure
              label="Pigiausias rodomas pasiūlymas"
              value={best ? formatMoney(best.cost.total) : "—"}
              hint={best ? `${best.providerName} – ${best.planName}` : "Nerodomas nė vienas"}
            />
            <Figure
              label="Galimas sutaupymas"
              value={best && best.savings > 0 ? formatMoney(best.savings) : "—"}
              hint={`Rodoma ${visible.length} iš ${r.offers.length}`}
            />
          </div>
          <div className="grid gap-2">
            <Label htmlFor="admin-note">Komentaras klientui</Label>
            {editable ? (
              <Textarea
                id="admin-note"
                value={draft.note}
                onChange={(e) => setDraft((d) => ({ ...d, note: e.target.value }))}
                maxLength={2000}
                placeholder="Pvz. „Rekomenduojame fiksuotą kainą – jūsų suvartojimas žiemą didesnis.“"
              />
            ) : (
              <p className="text-sm">{r.adminNote ?? "—"}</p>
            )}
          </div>
          {error && <Alert variant="destructive">{error}</Alert>}
          {message && <Alert>{message}</Alert>}
          {editable && (
            <div className="flex flex-wrap gap-2">
              <Button onClick={() => void send()} disabled={busy !== null}>
                <Send />
                {busy === "send" ? "Siunčiama…" : "Patvirtinti ir išsiųsti klientui"}
              </Button>
              <Button variant="outline" onClick={() => void save()} disabled={busy !== null || !dirty}>
                {busy === "save" ? "Saugoma…" : "Išsaugoti juodraštį"}
              </Button>
              <Button variant="ghost" onClick={() => void remove()} disabled={busy !== null} className="ml-auto">
                <Trash2 />
                Ištrinti juodraštį
              </Button>
            </div>
          )}
        </CardContent>
      </Card>

      <div className="grid gap-3">
        <h3 className="text-lg font-semibold">Pasiūlymai ({r.offers.length})</h3>
        {r.offers.length === 0 && <Alert>Pagal kriterijus tinkamų pasiūlymų nėra.</Alert>}
        {r.offers.map((offer, i) => {
          const hidden = draft.hidden.includes(offer.planId);
          const recommended = draft.recommended === offer.planId;
          return (
            <OfferCard
              key={offer.planId}
              offer={offer}
              category={r.category}
              current={r.current}
              rank={i + 1}
              hidden={hidden}
              recommended={recommended}
              action={
                editable ? (
                  <div className="flex flex-wrap items-center gap-4 text-sm">
                    <label className="inline-flex items-center gap-2">
                      <input type="checkbox" checked={!hidden} onChange={() => toggleHidden(offer.planId)} />
                      Rodyti klientui
                    </label>
                    <label className="inline-flex items-center gap-2">
                      <input
                        type="radio"
                        name="recommended"
                        checked={recommended}
                        disabled={hidden}
                        onChange={() => setDraft((d) => ({ ...d, recommended: offer.planId }))}
                      />
                      Rekomenduoti
                    </label>
                    {recommended && (
                      <Button size="sm" variant="ghost" onClick={() => setDraft((d) => ({ ...d, recommended: null }))}>
                        Nerekomenduoti
                      </Button>
                    )}
                  </div>
                ) : undefined
              }
            />
          );
        })}
      </div>

      <ExcludedOffers excluded={r.excluded} />
      <Assumptions assumptions={r.assumptions} />
    </div>
  );
}

function Figure({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <div className="grid gap-1 rounded-lg border p-3">
      <span className="text-sm text-muted-foreground">{label}</span>
      <span className="text-xl font-semibold tabular-nums">{value}</span>
      {hint && <span className="text-xs text-muted-foreground">{hint}</span>}
    </div>
  );
}
