"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { ArrowLeft, ExternalLink, Trash2 } from "lucide-react";

import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Label } from "@/components/ui/label";
import { Select } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import {
  ApiError,
  offerAdminApi,
  type AdminProvider,
  type ContractCategory,
  type ElectricityPricing,
  type InternetTechnology,
  type ServicePlanDetail,
  type UpsertServicePlanRequest,
} from "@/lib/api";
import { CATEGORY_LABELS } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { ELECTRICITY_PRICING_LABELS, INTERNET_TECHNOLOGY_LABELS, OFFER_CATEGORIES } from "@/lib/offers/format";
import { PriceVersions } from "./price-versions";

/** Formos laukai – kaip įvesta (tekstas), konvertuojami siunčiant. */
interface PlanForm {
  providerId: string;
  category: ContractCategory;
  name: string;
  description: string;
  sourceUrl: string;
  isActive: boolean;
  availableFrom: string;
  availableUntil: string;
  contractTermMonths: string;
  earlyTerminationFee: string;
  newCustomersOnly: boolean;
  regions: string;
  requiresAvailabilityCheck: boolean;
  electricityPricing: ElectricityPricing | "";
  priceFixedMonths: string;
  maxAnnualConsumptionKwh: string;
  dataGb: string;
  dataUnlimited: boolean;
  minutesUnlimited: boolean;
  downloadMbps: string;
  internetTechnology: InternetTechnology | "";
  notes: string;
}

const EMPTY: PlanForm = {
  providerId: "",
  category: "Electricity",
  name: "",
  description: "",
  sourceUrl: "",
  isActive: true,
  availableFrom: "",
  availableUntil: "",
  contractTermMonths: "",
  earlyTerminationFee: "",
  newCustomersOnly: false,
  regions: "",
  requiresAvailabilityCheck: false,
  electricityPricing: "",
  priceFixedMonths: "",
  maxAnnualConsumptionKwh: "",
  dataGb: "",
  dataUnlimited: false,
  minutesUnlimited: true,
  downloadMbps: "",
  internetTechnology: "",
  notes: "",
};

const str = (v: number | null) => (v === null ? "" : String(v));
const num = (v: string) => (v.trim() === "" ? null : Number(v.replace(",", ".")));

function toForm(detail: ServicePlanDetail): PlanForm {
  const p = detail.plan;
  return {
    providerId: p.providerId,
    category: p.category,
    name: p.name,
    description: p.description ?? "",
    sourceUrl: p.sourceUrl,
    isActive: p.isActive,
    availableFrom: p.availableFrom ?? "",
    availableUntil: p.availableUntil ?? "",
    contractTermMonths: str(p.contractTermMonths),
    earlyTerminationFee: str(p.earlyTerminationFee),
    newCustomersOnly: p.newCustomersOnly,
    regions: p.regions.join(", "),
    requiresAvailabilityCheck: p.requiresAvailabilityCheck,
    electricityPricing: p.electricityPricing ?? "",
    priceFixedMonths: str(p.priceFixedMonths),
    maxAnnualConsumptionKwh: str(p.maxAnnualConsumptionKwh),
    dataGb: str(p.dataGb),
    dataUnlimited: p.dataUnlimited,
    minutesUnlimited: p.minutesUnlimited,
    downloadMbps: str(p.downloadMbps),
    internetTechnology: p.internetTechnology ?? "",
    notes: p.notes ?? "",
  };
}

function toRequest(f: PlanForm): UpsertServicePlanRequest {
  return {
    providerId: f.providerId,
    category: f.category,
    name: f.name.trim(),
    description: f.description.trim() || null,
    sourceUrl: f.sourceUrl.trim(),
    isActive: f.isActive,
    availableFrom: f.availableFrom || null,
    availableUntil: f.availableUntil || null,
    contractTermMonths: num(f.contractTermMonths),
    earlyTerminationFee: num(f.earlyTerminationFee),
    newCustomersOnly: f.newCustomersOnly,
    regions: f.regions
      .split(",")
      .map((r) => r.trim())
      .filter(Boolean),
    requiresAvailabilityCheck: f.requiresAvailabilityCheck,
    electricityPricing: f.electricityPricing || null,
    priceFixedMonths: num(f.priceFixedMonths),
    maxAnnualConsumptionKwh: num(f.maxAnnualConsumptionKwh),
    dataGb: f.dataUnlimited ? null : num(f.dataGb),
    dataUnlimited: f.dataUnlimited,
    minutesUnlimited: f.minutesUnlimited,
    downloadMbps: num(f.downloadMbps),
    internetTechnology: f.internetTechnology || null,
    notes: f.notes.trim() || null,
  };
}

type LoadState = { kind: "loading" } | { kind: "notFound" } | { kind: "error"; message: string } | { kind: "ready" };

export function PlanEditor({ planId }: { planId: string | null }) {
  const router = useRouter();
  const [providers, setProviders] = useState<AdminProvider[]>([]);
  const [detail, setDetail] = useState<ServicePlanDetail | null>(null);
  const [form, setForm] = useState<PlanForm>(EMPTY);
  const [state, setState] = useState<LoadState>({ kind: "loading" });
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);

  useEffect(() => {
    let cancelled = false;
    Promise.all([offerAdminApi.providers(), planId ? offerAdminApi.plan(planId) : Promise.resolve(null)]).then(
      ([providerList, planDetail]) => {
        if (cancelled) return;
        setProviders(providerList);
        if (planDetail) {
          setDetail(planDetail);
          setForm(toForm(planDetail));
        }
        setState({ kind: "ready" });
      },
      (e) => {
        if (cancelled) return;
        setState(
          e instanceof ApiError && e.status === 404
            ? { kind: "notFound" }
            : { kind: "error", message: errorMessage(e, "Nepavyko įkelti pasiūlymo.") },
        );
      },
    );
    return () => {
      cancelled = true;
    };
  }, [planId]);

  const set = <K extends keyof PlanForm>(key: K, value: PlanForm[K]) => {
    setForm((f) => ({ ...f, [key]: value }));
    setSaved(false);
  };

  async function onSubmit(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    setSaveError(null);
    try {
      if (detail) {
        const updated = await offerAdminApi.updatePlan(detail.plan.id, toRequest(form));
        setDetail(updated);
        setForm(toForm(updated));
        setSaved(true);
      } else {
        const created = await offerAdminApi.createPlan(toRequest(form));
        router.replace(`/admin/offers/${created.plan.id}`);
      }
    } catch (err) {
      setSaveError(errorMessage(err, "Nepavyko išsaugoti pasiūlymo."));
    } finally {
      setSaving(false);
    }
  }

  async function onDelete() {
    if (!detail || !window.confirm(`Ištrinti pasiūlymą „${detail.plan.name}“ su visomis kainomis?`)) return;
    try {
      await offerAdminApi.deletePlan(detail.plan.id);
      router.push("/admin/offers");
    } catch (err) {
      setSaveError(errorMessage(err, "Nepavyko ištrinti pasiūlymo."));
    }
  }

  if (state.kind === "loading") return <p className="text-muted-foreground">Kraunama…</p>;
  if (state.kind === "notFound") return <Alert variant="destructive">Pasiūlymas nerastas.</Alert>;
  if (state.kind === "error") return <Alert variant="destructive">{state.message}</Alert>;

  const providerOptions = providers.filter((p) => p.categories.includes(form.category) || p.id === form.providerId);

  return (
    <div className="grid gap-6">
      <div className="grid gap-2">
        <Link
          href="/admin/offers"
          className="inline-flex w-fit items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="size-4" />
          Pasiūlymai
        </Link>
        <div className="flex flex-wrap items-start justify-between gap-4">
          <h1 className="text-2xl font-semibold tracking-tight">
            {detail ? `${detail.plan.providerName} – ${detail.plan.name}` : "Naujas pasiūlymas"}
          </h1>
          {detail && (
            <Button variant="outline" onClick={() => void onDelete()}>
              <Trash2 />
              Ištrinti
            </Button>
          )}
        </div>
      </div>

      <Card>
        <CardHeader>
          <CardTitle>Plano duomenys</CardTitle>
          <CardDescription>
            Paslaugos parametrai ir sutarties sąlygos – pagal jas atrenkami tinkami pasiūlymai.
          </CardDescription>
        </CardHeader>
        <CardContent>
          <form className="grid gap-4 sm:grid-cols-2" onSubmit={(e) => void onSubmit(e)}>
            <div className="grid gap-2">
              <Label htmlFor="category">Paslauga</Label>
              <Select
                id="category"
                value={form.category}
                onChange={(e) => set("category", e.target.value as ContractCategory)}
              >
                {OFFER_CATEGORIES.map((c) => (
                  <option key={c} value={c}>
                    {CATEGORY_LABELS[c]}
                  </option>
                ))}
              </Select>
            </div>
            <div className="grid gap-2">
              <Label htmlFor="provider">Teikėjas</Label>
              <Select
                id="provider"
                required
                value={form.providerId}
                onChange={(e) => set("providerId", e.target.value)}
              >
                <option value="">Pasirinkite…</option>
                {providerOptions.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.name}
                    {p.isActive ? "" : " (išjungtas)"}
                  </option>
                ))}
              </Select>
            </div>
            <FormField
              label="Pavadinimas"
              required
              maxLength={200}
              value={form.name}
              onChange={(e) => set("name", e.target.value)}
            />
            <FormField
              label="Šaltinio nuoroda"
              type="url"
              required
              placeholder="https://"
              maxLength={500}
              value={form.sourceUrl}
              onChange={(e) => set("sourceUrl", e.target.value)}
              labelAside={
                form.sourceUrl.startsWith("http") ? (
                  <a
                    href={form.sourceUrl}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="inline-flex items-center gap-1 text-xs text-muted-foreground hover:underline"
                  >
                    Atidaryti <ExternalLink className="size-3" />
                  </a>
                ) : undefined
              }
            />
            <FormField
              label="Aprašymas"
              className="sm:col-span-2"
              maxLength={1000}
              value={form.description}
              onChange={(e) => set("description", e.target.value)}
            />
            <FormField
              label="Užsakyti galima nuo"
              type="date"
              value={form.availableFrom}
              onChange={(e) => set("availableFrom", e.target.value)}
            />
            <FormField
              label="Užsakyti galima iki"
              type="date"
              hint="Riboto laiko akcijai – paskutinė diena."
              value={form.availableUntil}
              onChange={(e) => set("availableUntil", e.target.value)}
            />
            <FormField
              label="Įsipareigojimas, mėn."
              type="number"
              min={0}
              max={60}
              hint="0 – be įsipareigojimo; tuščia – nežinoma."
              value={form.contractTermMonths}
              onChange={(e) => set("contractTermMonths", e.target.value)}
            />
            <FormField
              label="Išankstinio nutraukimo mokestis, €"
              type="number"
              min={0}
              step="0.01"
              value={form.earlyTerminationFee}
              onChange={(e) => set("earlyTerminationFee", e.target.value)}
            />
            <FormField
              label="Vietovės"
              className="sm:col-span-2"
              hint="Miestai per kablelį; tuščia – visa Lietuva."
              value={form.regions}
              onChange={(e) => set("regions", e.target.value)}
            />

            {form.category === "Electricity" && (
              <>
                <div className="grid gap-2">
                  <Label htmlFor="pricing">Kainodara</Label>
                  <Select
                    id="pricing"
                    value={form.electricityPricing}
                    onChange={(e) => set("electricityPricing", e.target.value as ElectricityPricing | "")}
                  >
                    <option value="">Nenurodyta</option>
                    {Object.entries(ELECTRICITY_PRICING_LABELS).map(([value, label]) => (
                      <option key={value} value={value}>
                        {label}
                      </option>
                    ))}
                  </Select>
                </div>
                <FormField
                  label="Kaina fiksuota, mėn."
                  type="number"
                  min={1}
                  max={60}
                  value={form.priceFixedMonths}
                  onChange={(e) => set("priceFixedMonths", e.target.value)}
                />
                <FormField
                  label="Didžiausias metinis suvartojimas, kWh"
                  type="number"
                  min={1}
                  hint="Pvz. visuomeninis tiekimas – iki 1000 kWh."
                  value={form.maxAnnualConsumptionKwh}
                  onChange={(e) => set("maxAnnualConsumptionKwh", e.target.value)}
                />
              </>
            )}

            {form.category === "Mobile" && (
              <>
                <FormField
                  label="Duomenys, GB/mėn."
                  type="number"
                  min={0}
                  step="0.01"
                  disabled={form.dataUnlimited}
                  value={form.dataUnlimited ? "" : form.dataGb}
                  onChange={(e) => set("dataGb", e.target.value)}
                />
                <div className="grid content-end gap-2 pb-2 text-sm">
                  <label className="flex items-center gap-2">
                    <input
                      type="checkbox"
                      checked={form.dataUnlimited}
                      onChange={(e) => set("dataUnlimited", e.target.checked)}
                    />
                    Neriboti duomenys
                  </label>
                  <label className="flex items-center gap-2">
                    <input
                      type="checkbox"
                      checked={form.minutesUnlimited}
                      onChange={(e) => set("minutesUnlimited", e.target.checked)}
                    />
                    Neribotos minutės ir SMS
                  </label>
                </div>
              </>
            )}

            {form.category === "Internet" && (
              <>
                <FormField
                  label="Sparta, Mb/s"
                  type="number"
                  min={1}
                  value={form.downloadMbps}
                  onChange={(e) => set("downloadMbps", e.target.value)}
                />
                <div className="grid gap-2">
                  <Label htmlFor="technology">Technologija</Label>
                  <Select
                    id="technology"
                    value={form.internetTechnology}
                    onChange={(e) => set("internetTechnology", e.target.value as InternetTechnology | "")}
                  >
                    <option value="">Nenurodyta</option>
                    {Object.entries(INTERNET_TECHNOLOGY_LABELS).map(([value, label]) => (
                      <option key={value} value={value}>
                        {label}
                      </option>
                    ))}
                  </Select>
                </div>
              </>
            )}

            <div className="grid gap-2 text-sm sm:col-span-2">
              <label className="flex items-center gap-2">
                <input
                  type="checkbox"
                  checked={form.newCustomersOnly}
                  onChange={(e) => set("newCustomersOnly", e.target.checked)}
                />
                Tik naujiems teikėjo klientams
              </label>
              <label className="flex items-center gap-2">
                <input
                  type="checkbox"
                  checked={form.requiresAvailabilityCheck}
                  onChange={(e) => set("requiresAvailabilityCheck", e.target.checked)}
                />
                Teikiama esant techninėms galimybėms (reikia pasitikrinti adresą)
              </label>
              <label className="flex items-center gap-2">
                <input type="checkbox" checked={form.isActive} onChange={(e) => set("isActive", e.target.checked)} />
                Aktyvus (rekomenduojamas vartotojams)
              </label>
            </div>
            <div className="grid gap-2 sm:col-span-2">
              <Label htmlFor="notes">Pastabos</Label>
              <Textarea
                id="notes"
                maxLength={2000}
                rows={3}
                value={form.notes}
                onChange={(e) => set("notes", e.target.value)}
              />
            </div>
            {saveError && (
              <Alert variant="destructive" className="sm:col-span-2">
                {saveError}
              </Alert>
            )}
            {saved && (
              <Alert variant="success" className="sm:col-span-2">
                Išsaugota.
              </Alert>
            )}
            <div className="flex justify-end sm:col-span-2">
              <Button type="submit" disabled={saving}>
                {saving ? "Saugoma…" : detail ? "Išsaugoti" : "Sukurti"}
              </Button>
            </div>
          </form>
        </CardContent>
      </Card>

      {detail ? (
        <PriceVersions
          plan={detail.plan}
          versions={detail.priceVersions}
          onChange={(versions) => setDetail((d) => (d ? { ...d, priceVersions: versions } : d))}
        />
      ) : (
        <p className="text-sm text-muted-foreground">Kainas galėsite pridėti sukūrę pasiūlymą.</p>
      )}
    </div>
  );
}
