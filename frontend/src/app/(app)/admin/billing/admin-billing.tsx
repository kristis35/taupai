"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";

import { InvoiceStatusBadge } from "@/components/billing/invoice-status-badge";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select } from "@/components/ui/select";
import {
  adminBillingApi,
  type AdminInvoiceList,
  type BillingSettings,
  type InvoiceStatus,
  type UpdateBillingSettingsRequest,
} from "@/lib/api";
import { formatDate, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { INVOICE_STATUS_LABELS } from "@/lib/next/format";
import { StatTile } from "../stat-tile";

export function AdminBilling() {
  const [list, setList] = useState<AdminInvoiceList | null>(null);
  const [status, setStatus] = useState<InvoiceStatus | "">("");
  const [search, setSearch] = useState("");
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(() => {
    adminBillingApi
      .invoices({ status: status || undefined, search: search.trim() || undefined })
      .then(setList, (e) => setError(errorMessage(e, "Nepavyko įkelti sąskaitų.")));
  }, [status, search]);

  useEffect(() => {
    const t = setTimeout(load, 250);
    return () => clearTimeout(t);
  }, [load]);

  return (
    <div className="grid gap-6">
      {error && <Alert variant="destructive">{error}</Alert>}
      {list && (
        <div className="grid gap-4 sm:grid-cols-3">
          <StatTile label="Sąskaitų" value={list.total} />
          <StatTile label="Neapmokėta" value={formatMoney(list.outstandingTotal)} />
          <StatTile label="Gauta per 30 d." value={formatMoney(list.paidLast30Days)} />
        </div>
      )}
      <Card>
        <CardHeader>
          <CardTitle>Sąskaitos faktūros</CardTitle>
          <CardDescription>
            Sąskaitos už sutaupymą išrašomos iš užbaigtos keitimo užklausos, kai įvestas patikrintas sutaupymas.
          </CardDescription>
        </CardHeader>
        <CardContent className="grid gap-4 p-0">
          <div className="flex flex-wrap gap-2 px-6">
            <Input
              placeholder="Numeris, klientas, el. paštas"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="max-w-xs"
              aria-label="Paieška"
            />
            <Select
              value={status}
              onChange={(e) => setStatus(e.target.value as InvoiceStatus | "")}
              className="w-44"
              aria-label="Būsena"
            >
              <option value="">Visos būsenos</option>
              {(Object.keys(INVOICE_STATUS_LABELS) as InvoiceStatus[]).map((s) => (
                <option key={s} value={s}>
                  {INVOICE_STATUS_LABELS[s]}
                </option>
              ))}
            </Select>
          </div>
          {list === null ? (
            <p className="px-6 pb-2 text-sm text-muted-foreground">Kraunama…</p>
          ) : list.items.length === 0 ? (
            <p className="px-6 pb-2 text-sm text-muted-foreground">Sąskaitų nėra.</p>
          ) : (
            <ul className="grid divide-y border-t">
              {list.items.map((i) => (
                <li key={i.id}>
                  <Link
                    href={`/admin/billing/invoices/${i.id}`}
                    className="flex flex-wrap items-center justify-between gap-2 px-6 py-3 text-sm transition-colors hover:bg-muted/50"
                  >
                    <span className="grid gap-0.5">
                      <span className="font-medium">
                        {i.number} · {i.buyerName}
                      </span>
                      <span className="text-muted-foreground">
                        {i.kind === "SavingsShare" ? "Dalis nuo sutaupymo" : "Prenumerata"} · išrašyta{" "}
                        {formatDate(i.issueDate)} · terminas {formatDate(i.dueDate)}
                      </span>
                    </span>
                    <span className="flex items-center gap-3">
                      <span className="font-medium tabular-nums">{formatMoney(i.total)}</span>
                      <InvoiceStatusBadge status={i.status} overdue={i.overdue} />
                    </span>
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </CardContent>
      </Card>
      <BillingSettingsForm />
    </div>
  );
}

function BillingSettingsForm() {
  const [settings, setSettings] = useState<BillingSettings | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);
  const [pending, setPending] = useState(false);

  useEffect(() => {
    adminBillingApi.settings().then(setSettings, (e) => setError(errorMessage(e, "Nepavyko įkelti nustatymų.")));
  }, []);

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const f = new FormData(event.currentTarget);
    const text = (k: string) => String(f.get(k) ?? "").trim();
    const num = (k: string) => Number.parseFloat(text(k).replace(",", "."));
    const request: UpdateBillingSettingsRequest = {
      savingsShareEnabled: f.get("savingsShareEnabled") === "on",
      savingsSharePercent: num("savingsSharePercent"),
      minimumFee: num("minimumFee"),
      subscriptionEnabled: f.get("subscriptionEnabled") === "on",
      subscriptionMonthlyPrice: num("subscriptionMonthlyPrice"),
      invoiceSeries: text("invoiceSeries"),
      paymentTermDays: Number.parseInt(text("paymentTermDays"), 10),
      vatRatePercent: num("vatRatePercent"),
      sellerName: text("sellerName"),
      sellerCompanyCode: text("sellerCompanyCode"),
      sellerVatCode: text("sellerVatCode") || null,
      sellerAddress: text("sellerAddress"),
      sellerBankAccount: text("sellerBankAccount") || null,
      sellerEmail: text("sellerEmail") || null,
    };
    setPending(true);
    setError(null);
    setSaved(false);
    try {
      setSettings(await adminBillingApi.updateSettings(request));
      setSaved(true);
    } catch (e) {
      setError(errorMessage(e, "Nepavyko išsaugoti."));
    } finally {
      setPending(false);
    }
  }

  if (!settings) return error ? <Alert variant="destructive">{error}</Alert> : null;
  const s = settings;
  return (
    <Card>
      <form onSubmit={onSubmit}>
        <fieldset disabled={pending} className="contents">
          <CardHeader>
            <CardTitle>Kainodara ir rekvizitai</CardTitle>
            <CardDescription>
              Mokėjimų tiekėjas: {s.paymentProvider}
              {s.paymentProviderTestMode ? " (bandomasis režimas)" : ""}. Kita sąskaita: {s.invoiceSeries}-
              {String(s.nextInvoiceNumber).padStart(6, "0")}.
            </CardDescription>
          </CardHeader>
          <CardContent className="grid gap-4 sm:grid-cols-2">
            {error && (
              <Alert variant="destructive" className="sm:col-span-2">
                {error}
              </Alert>
            )}
            {saved && (
              <Alert variant="success" className="sm:col-span-2">
                Išsaugota.
              </Alert>
            )}
            {!s.sellerDetailsComplete && (
              <Alert className="sm:col-span-2">
                Užpildykite pardavėjo rekvizitus – be jų sąskaitų išrašyti negalima.
              </Alert>
            )}
            <Check name="savingsShareEnabled" label="Imti dalį nuo sutaupymo" defaultChecked={s.savingsShareEnabled} />
            <Check
              name="subscriptionEnabled"
              label="Siūlyti mėnesinę prenumeratą"
              defaultChecked={s.subscriptionEnabled}
            />
            <FormField
              label="Dalis nuo pirmųjų metų sutaupymo, %"
              name="savingsSharePercent"
              type="number"
              min={0}
              max={100}
              step={0.1}
              defaultValue={s.savingsSharePercent}
              required
            />
            <FormField
              label="Mažiausias mokestis, €"
              name="minimumFee"
              type="number"
              min={0}
              step={0.01}
              defaultValue={s.minimumFee}
              required
              hint="Jei mokestis mažesnis – sąskaita neišrašoma."
            />
            <FormField
              label="Prenumeratos kaina per mėnesį, €"
              name="subscriptionMonthlyPrice"
              type="number"
              min={0}
              step={0.01}
              defaultValue={s.subscriptionMonthlyPrice}
              required
            />
            <FormField
              label="Sąskaitų serija"
              name="invoiceSeries"
              defaultValue={s.invoiceSeries}
              maxLength={10}
              required
            />
            <FormField
              label="Apmokėjimo terminas, d."
              name="paymentTermDays"
              type="number"
              min={0}
              max={90}
              defaultValue={s.paymentTermDays}
              required
            />
            <FormField
              label="PVM tarifas, %"
              name="vatRatePercent"
              type="number"
              min={0}
              max={100}
              step={0.1}
              defaultValue={s.vatRatePercent}
              required
              hint="Taikomas tik nurodžius PVM mokėtojo kodą."
            />
            <FormField label="Pardavėjas" name="sellerName" defaultValue={s.sellerName} maxLength={200} />
            <FormField
              label="Įmonės kodas"
              name="sellerCompanyCode"
              defaultValue={s.sellerCompanyCode}
              maxLength={20}
            />
            <FormField
              label="PVM mokėtojo kodas"
              name="sellerVatCode"
              defaultValue={s.sellerVatCode ?? ""}
              maxLength={20}
            />
            <FormField label="Adresas" name="sellerAddress" defaultValue={s.sellerAddress} maxLength={300} />
            <FormField
              label="Banko sąskaita"
              name="sellerBankAccount"
              defaultValue={s.sellerBankAccount ?? ""}
              maxLength={34}
            />
            <FormField
              label="El. paštas"
              name="sellerEmail"
              type="email"
              defaultValue={s.sellerEmail ?? ""}
              maxLength={200}
            />
          </CardContent>
          <CardFooter className="mt-6 justify-end">
            <Button type="submit">{pending ? "Saugoma…" : "Išsaugoti"}</Button>
          </CardFooter>
        </fieldset>
      </form>
    </Card>
  );
}

function Check({ name, label, defaultChecked }: { name: string; label: string; defaultChecked: boolean }) {
  return (
    <Label className="flex items-center gap-2 font-normal">
      <input type="checkbox" name={name} defaultChecked={defaultChecked} className="size-4" />
      {label}
    </Label>
  );
}
