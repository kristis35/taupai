"use client";

import { useCallback, useEffect, useState } from "react";

import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { Label } from "@/components/ui/label";
import { Select } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import {
  priceSourcesApi,
  providersApi,
  type MarketPrice,
  type PriceImportRun,
  type PriceProposal,
  type PriceSource,
  type PriceSourceKind,
  type PriceSourcePermission,
  type Provider,
  type UpsertPriceSourceRequest,
} from "@/lib/api";
import { CATEGORY_LABELS, formatDateTime, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { IMPORT_STATUS_LABELS, PERMISSION_LABELS, SOURCE_KIND_LABELS, formatMonth } from "@/lib/next/format";

const kwh = new Intl.NumberFormat("lt-LT", { minimumFractionDigits: 4, maximumFractionDigits: 5 });
const mwh = new Intl.NumberFormat("lt-LT", { maximumFractionDigits: 2 });

/** NEXT-04: automatinis kainoraščių gavimas tik iš leidžiamų šaltinių; pokyčiai – pasiūlymai patvirtinimui. */
export function PriceSourcesAdmin() {
  const [sources, setSources] = useState<PriceSource[] | null>(null);
  const [proposals, setProposals] = useState<PriceProposal[]>([]);
  const [market, setMarket] = useState<MarketPrice[]>([]);
  const [providers, setProviders] = useState<Provider[]>([]);
  const [editing, setEditing] = useState<PriceSource | "new" | null>(null);
  const [runsFor, setRunsFor] = useState<{ id: string; runs: PriceImportRun[] } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [busy, setBusy] = useState<string | null>(null);

  const [version, setVersion] = useState(0);
  const load = useCallback(() => setVersion((v) => v + 1), []);

  useEffect(() => {
    let active = true;
    Promise.all([priceSourcesApi.list(), priceSourcesApi.proposals("Pending"), priceSourcesApi.marketPrices()]).then(
      ([s, p, m]) => {
        if (!active) return;
        setSources(s);
        setProposals(p);
        setMarket(m);
      },
      (e) => active && setError(errorMessage(e, "Nepavyko įkelti šaltinių.")),
    );
    return () => {
      active = false;
    };
  }, [version]);

  useEffect(() => {
    providersApi.list().then(setProviders, () => setProviders([]));
  }, []);

  async function act(key: string, action: () => Promise<unknown>, success?: (r: unknown) => string) {
    setBusy(key);
    setError(null);
    setNotice(null);
    try {
      const r = await action();
      if (success) setNotice(success(r));
      load();
    } catch (e) {
      setError(errorMessage(e, "Veiksmas nepavyko."));
    } finally {
      setBusy(null);
    }
  }

  async function showRuns(id: string) {
    if (runsFor?.id === id) return setRunsFor(null);
    try {
      setRunsFor({ id, runs: await priceSourcesApi.runs(id) });
    } catch (e) {
      setError(errorMessage(e, "Nepavyko įkelti istorijos."));
    }
  }

  return (
    <div className="grid gap-6">
      <Alert>
        Naudojame tik šaltinius, kurie leidžia automatinį duomenų gavimą: oficialias API su naudojimo sąlygomis,
        atviruosius duomenis arba tiekėjo pateiktą srautą pagal susitarimą. Prieš kiekvieną užklausą tikriname
        robots.txt. Kainų pokyčiai tampa pasiūlymais – kataloge jie atsiranda tik juos patvirtinus (nebent šaltiniui
        įjungtas automatinis taikymas).
      </Alert>
      {error && <Alert variant="destructive">{error}</Alert>}
      {notice && <Alert variant="success">{notice}</Alert>}

      <Card>
        <CardHeader className="flex flex-row flex-wrap items-start justify-between gap-3">
          <div className="grid gap-1.5">
            <CardTitle>Šaltiniai</CardTitle>
            <CardDescription>Tikrinami automatiškai nurodytu intervalu.</CardDescription>
          </div>
          <Button size="sm" onClick={() => setEditing("new")}>
            Pridėti šaltinį
          </Button>
        </CardHeader>
        <CardContent className="p-0">
          {sources === null ? (
            <p className="px-6 pb-2 text-sm text-muted-foreground">Kraunama…</p>
          ) : sources.length === 0 ? (
            <p className="px-6 pb-2 text-sm text-muted-foreground">Šaltinių dar nėra.</p>
          ) : (
            <ul className="grid divide-y border-t">
              {sources.map((s) => (
                <li key={s.id} className="grid gap-2 px-6 py-3 text-sm">
                  <div className="flex flex-wrap items-start justify-between gap-2">
                    <div className="grid gap-0.5">
                      <span className="font-medium">
                        {s.name}
                        {!s.isEnabled && <span className="text-muted-foreground"> · išjungtas</span>}
                      </span>
                      <span className="text-muted-foreground">
                        {SOURCE_KIND_LABELS[s.kind]}
                        {s.providerName ? ` · ${s.providerName}` : ""} · {PERMISSION_LABELS[s.permission]} · kas{" "}
                        {s.intervalHours} val.{s.autoApply ? " · taikoma automatiškai" : ""}
                      </span>
                      <span className="break-all text-xs text-muted-foreground">{s.url}</span>
                      <span className="text-xs text-muted-foreground">Leidimas: {s.permissionNote}</span>
                      <span className="text-xs">
                        {s.lastRunAt ? (
                          <>
                            Paskutinis: {formatDateTime(s.lastRunAt)} –{" "}
                            <span
                              className={
                                s.lastStatus === "Failed" || s.lastStatus === "BlockedByRobots"
                                  ? "text-destructive"
                                  : ""
                              }
                            >
                              {s.lastStatus ? IMPORT_STATUS_LABELS[s.lastStatus] : ""}
                            </span>
                            {s.lastError ? ` (${s.lastError})` : ""}
                          </>
                        ) : (
                          "Dar netikrinta"
                        )}
                        {s.pendingProposals > 0 && ` · laukia ${s.pendingProposals} pasiūlymų`}
                      </span>
                    </div>
                    <div className="flex flex-wrap gap-2">
                      <Button
                        size="sm"
                        variant="outline"
                        disabled={busy === s.id}
                        onClick={() =>
                          void act(
                            s.id,
                            () => priceSourcesApi.run(s.id),
                            (r) => {
                              const run = r as PriceImportRun;
                              return `${s.name}: ${IMPORT_STATUS_LABELS[run.status]}, įrašų ${run.itemCount}, pasiūlymų ${run.proposalCount}.`;
                            },
                          )
                        }
                      >
                        {busy === s.id ? "Tikrinama…" : "Tikrinti dabar"}
                      </Button>
                      <Button size="sm" variant="ghost" onClick={() => void showRuns(s.id)}>
                        Istorija
                      </Button>
                      <Button size="sm" variant="ghost" onClick={() => setEditing(s)}>
                        Keisti
                      </Button>
                      <Button
                        size="sm"
                        variant="ghost"
                        onClick={() =>
                          window.confirm(`Ištrinti šaltinį „${s.name}“?`) &&
                          void act(s.id, () => priceSourcesApi.remove(s.id))
                        }
                      >
                        Ištrinti
                      </Button>
                    </div>
                  </div>
                  {runsFor?.id === s.id && (
                    <div className="grid gap-1 rounded-md bg-muted/50 p-3 text-xs">
                      {runsFor.runs.length === 0 ? (
                        <p className="text-muted-foreground">Paleidimų nebuvo.</p>
                      ) : (
                        runsFor.runs.map((r) => (
                          <p key={r.id}>
                            {formatDateTime(r.startedAt)} – {IMPORT_STATUS_LABELS[r.status]} · įrašų {r.itemCount} ·
                            pasiūlymų {r.proposalCount}
                            {r.error ? ` · ${r.error}` : ""}
                            {r.warnings.length > 0 ? ` · ${r.warnings.join("; ")}` : ""}
                          </p>
                        ))
                      )}
                    </div>
                  )}
                </li>
              ))}
            </ul>
          )}
        </CardContent>
      </Card>

      {editing && (
        <SourceForm
          key={editing === "new" ? "new" : editing.id}
          source={editing === "new" ? null : editing}
          providers={providers}
          onCancel={() => setEditing(null)}
          onSaved={() => {
            setEditing(null);
            load();
          }}
        />
      )}

      <Card>
        <CardHeader>
          <CardTitle>Kainų pasiūlymai ({proposals.length})</CardTitle>
          <CardDescription>Patvirtinus – kataloge sukuriama nauja kainos versija nuo nurodytos datos.</CardDescription>
        </CardHeader>
        <CardContent className="p-0">
          {proposals.length === 0 ? (
            <p className="px-6 pb-2 text-sm text-muted-foreground">Laukiančių pasiūlymų nėra.</p>
          ) : (
            <ul className="grid divide-y border-t">
              {proposals.map((p) => (
                <li key={p.id} className="flex flex-wrap items-start justify-between gap-3 px-6 py-3 text-sm">
                  <div className="grid gap-0.5">
                    <span className="font-medium">
                      {p.providerName} – {p.planName}
                    </span>
                    <span className="text-muted-foreground">
                      {CATEGORY_LABELS[p.category]} · nuo {p.validFrom} · {p.sourceName}
                    </span>
                    <span className="tabular-nums">
                      {p.energyPricePerKwh !== null ? (
                        <>
                          {p.currentEnergyPricePerKwh !== null ? `${kwh.format(p.currentEnergyPricePerKwh)} → ` : ""}
                          <span className="font-medium">{kwh.format(p.energyPricePerKwh)} €/kWh</span> ·{" "}
                        </>
                      ) : null}
                      {p.currentMonthlyFee !== null ? `${formatMoney(p.currentMonthlyFee)} → ` : ""}
                      <span className="font-medium">{formatMoney(p.monthlyFee)} / mėn.</span>
                    </span>
                    {p.explanation && <span className="text-xs text-muted-foreground">{p.explanation}</span>}
                  </div>
                  <div className="flex gap-2">
                    <Button
                      size="sm"
                      disabled={busy === p.id}
                      onClick={() =>
                        void act(
                          p.id,
                          () => priceSourcesApi.apply(p.id),
                          () => "Kaina pritaikyta.",
                        )
                      }
                    >
                      Patvirtinti
                    </Button>
                    <Button
                      size="sm"
                      variant="outline"
                      disabled={busy === p.id}
                      onClick={() => void act(p.id, () => priceSourcesApi.reject(p.id))}
                    >
                      Atmesti
                    </Button>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </CardContent>
      </Card>

      {market.length > 0 && (
        <Card>
          <CardHeader>
            <CardTitle>Biržos kainos (Nord Pool LT, ENTSO-E)</CardTitle>
            <CardDescription>Mėnesio vidutinė elektros kaina be PVM ir tiekėjo maržos.</CardDescription>
          </CardHeader>
          <CardContent>
            <table className="w-full text-left text-sm">
              <thead className="border-b text-muted-foreground">
                <tr>
                  <th className="py-1 font-medium">Mėnuo</th>
                  <th className="py-1 text-right font-medium">€/MWh</th>
                  <th className="py-1 text-right font-medium">Taškų</th>
                </tr>
              </thead>
              <tbody>
                {market.map((m) => (
                  <tr key={`${m.area}-${m.month}`} className="border-b last:border-0">
                    <td className="py-1 capitalize">
                      {formatMonth(m.month)}
                      {!m.isComplete && <span className="text-muted-foreground"> (dar renkama)</span>}
                    </td>
                    <td className="py-1 text-right tabular-nums">{mwh.format(m.averagePriceEurMwh)}</td>
                    <td className="py-1 text-right tabular-nums">{m.pointCount}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </CardContent>
        </Card>
      )}
    </div>
  );
}

function SourceForm({
  source,
  providers,
  onCancel,
  onSaved,
}: {
  source: PriceSource | null;
  providers: Provider[];
  onCancel(): void;
  onSaved(): void;
}) {
  const [kind, setKind] = useState<PriceSourceKind>(source?.kind ?? "JsonFeed");
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const f = new FormData(event.currentTarget);
    const text = (k: string) => String(f.get(k) ?? "").trim();
    const request: UpsertPriceSourceRequest = {
      name: text("name"),
      kind,
      url: text("url"),
      providerId: text("providerId") || null,
      permission: text("permission") as PriceSourcePermission,
      permissionNote: text("permissionNote"),
      isEnabled: f.get("isEnabled") === "on",
      autoApply: f.get("autoApply") === "on",
      intervalHours: Number.parseInt(text("intervalHours"), 10),
    };
    setPending(true);
    setError(null);
    try {
      if (source) await priceSourcesApi.update(source.id, request);
      else await priceSourcesApi.create(request);
      onSaved();
    } catch (e) {
      setError(errorMessage(e, "Nepavyko išsaugoti šaltinio."));
      setPending(false);
    }
  }

  const entsoe = kind === "EntsoeDayAhead";
  return (
    <Card>
      <form onSubmit={onSubmit}>
        <fieldset disabled={pending} className="contents">
          <CardHeader>
            <CardTitle>{source ? "Keisti šaltinį" : "Naujas šaltinis"}</CardTitle>
            <CardDescription>
              {entsoe
                ? "ENTSO-E Transparency Platform API. Prieigos raktas nurodomas serverio nustatyme PriceSources__EntsoeSecurityToken, ne čia."
                : "Tiekėjo JSON ar CSV srautas pagal formatą, aprašytą docs/kainorasciu-saltiniai.md."}
            </CardDescription>
          </CardHeader>
          <CardContent className="grid gap-4 sm:grid-cols-2">
            {error && (
              <Alert variant="destructive" className="sm:col-span-2">
                {error}
              </Alert>
            )}
            <FormField
              label="Pavadinimas"
              name="name"
              defaultValue={source?.name ?? ""}
              required
              minLength={2}
              maxLength={200}
            />
            <div className="grid content-start gap-2">
              <Label htmlFor="ps-kind">Tipas</Label>
              <Select id="ps-kind" value={kind} onChange={(e) => setKind(e.target.value as PriceSourceKind)}>
                {(Object.keys(SOURCE_KIND_LABELS) as PriceSourceKind[]).map((k) => (
                  <option key={k} value={k}>
                    {SOURCE_KIND_LABELS[k]}
                  </option>
                ))}
              </Select>
            </div>
            <FormField
              label="Adresas (https)"
              name="url"
              type="url"
              defaultValue={source?.url ?? (entsoe ? "https://web-api.tp.entsoe.eu/api" : "")}
              required
              className="sm:col-span-2"
            />
            <div className="grid content-start gap-2">
              <Label htmlFor="ps-provider">Tiekėjas</Label>
              <Select
                key={source ? "saved" : kind}
                id="ps-provider"
                name="providerId"
                defaultValue={source?.providerId ?? ""}
              >
                <option value="">{entsoe ? "Visi biržos planai" : "Pasirinkite"}</option>
                {providers.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.name}
                  </option>
                ))}
              </Select>
            </div>
            <div className="grid content-start gap-2">
              <Label htmlFor="ps-permission">Leidimo pagrindas</Label>
              <Select
                key={source ? "saved" : kind}
                id="ps-permission"
                name="permission"
                defaultValue={source?.permission ?? (entsoe ? "OfficialApi" : "ProviderAgreement")}
              >
                {(Object.keys(PERMISSION_LABELS) as PriceSourcePermission[]).map((k) => (
                  <option key={k} value={k}>
                    {PERMISSION_LABELS[k]}
                  </option>
                ))}
              </Select>
            </div>
            <div className="grid content-start gap-2 sm:col-span-2">
              <Label htmlFor="ps-note">Kuo remiantis leidžiama</Label>
              <Textarea
                id="ps-note"
                name="permissionNote"
                defaultValue={source?.permissionNote ?? ""}
                required
                minLength={10}
                maxLength={1000}
                rows={2}
                placeholder="pvz. sutartis su tiekėju Nr. …, 2026-12-01; arba naudojimo sąlygų nuoroda"
              />
            </div>
            <FormField
              label="Tikrinti kas (val.)"
              name="intervalHours"
              type="number"
              min={1}
              max={744}
              defaultValue={source?.intervalHours ?? 24}
              required
            />
            <div className="grid content-end gap-2">
              <Label className="flex items-center gap-2 font-normal">
                <input type="checkbox" name="isEnabled" defaultChecked={source?.isEnabled ?? true} className="size-4" />
                Įjungtas
              </Label>
              <Label className="flex items-center gap-2 font-normal">
                <input
                  type="checkbox"
                  name="autoApply"
                  defaultChecked={source?.autoApply ?? false}
                  className="size-4"
                />
                Taikyti kainas automatiškai (be patvirtinimo)
              </Label>
            </div>
          </CardContent>
          <CardFooter className="mt-6 justify-end gap-2">
            <Button type="button" variant="ghost" onClick={onCancel}>
              Atšaukti
            </Button>
            <Button type="submit">{pending ? "Saugoma…" : "Išsaugoti"}</Button>
          </CardFooter>
        </fieldset>
      </form>
    </Card>
  );
}
