"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { Plus } from "lucide-react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Select } from "@/components/ui/select";
import { offerAdminApi, type ContractCategory, type ServicePlan } from "@/lib/api";
import { CATEGORY_LABELS, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { OFFER_CATEGORIES, describePlanParams, describeTerm, formatKwhPrice } from "@/lib/offers/format";
import { isStale } from "./plan-dates";

export function AdminOffers() {
  const [category, setCategory] = useState<ContractCategory | "">("");
  const [plans, setPlans] = useState<{ category: string; list: ServicePlan[] } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const loading = plans?.category !== category;

  useEffect(() => {
    let cancelled = false;
    offerAdminApi.plans({ category: category || undefined }).then(
      (list) => {
        if (cancelled) return;
        setPlans({ category, list });
        setError(null);
      },
      (e) => {
        if (cancelled) return;
        setPlans({ category, list: [] });
        setError(errorMessage(e, "Nepavyko įkelti pasiūlymų."));
      },
    );
    return () => {
      cancelled = true;
    };
  }, [category]);

  return (
    <Card>
      <CardHeader className="flex flex-row flex-wrap items-start justify-between gap-4">
        <div className="grid gap-1.5">
          <CardTitle>Pasiūlymai</CardTitle>
          <CardDescription>
            Teikėjų planai ir jų kainų versijos. Rekomendacijose naudojami tik aktyvūs, šiuo metu užsakomi planai.
          </CardDescription>
        </div>
        <Button asChild>
          <Link href="/admin/offers/new">
            <Plus />
            Naujas pasiūlymas
          </Link>
        </Button>
      </CardHeader>
      <CardContent className="grid gap-4">
        <div className="max-w-xs">
          <Select
            aria-label="Paslauga"
            value={category}
            onChange={(e) => setCategory(e.target.value as ContractCategory | "")}
          >
            <option value="">Visos paslaugos</option>
            {OFFER_CATEGORIES.map((c) => (
              <option key={c} value={c}>
                {CATEGORY_LABELS[c]}
              </option>
            ))}
          </Select>
        </div>
        {error && <Alert variant="destructive">{error}</Alert>}
        {loading ? (
          <p className="text-sm text-muted-foreground">Kraunama…</p>
        ) : plans!.list.length === 0 ? (
          <p className="text-sm text-muted-foreground">Pasiūlymų nėra.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead className="text-left text-muted-foreground">
                <tr className="border-b">
                  <th className="py-2 pr-4 font-medium">Pasiūlymas</th>
                  <th className="py-2 pr-4 font-medium">Sąlygos</th>
                  <th className="py-2 pr-4 font-medium">Dabartinė kaina</th>
                  <th className="py-2 pr-4 font-medium">Patikrinta</th>
                  <th className="py-2 font-medium">Būsena</th>
                </tr>
              </thead>
              <tbody className="divide-y">
                {plans!.list.map((p) => (
                  <tr key={p.id} className="align-top">
                    <td className="py-2 pr-4">
                      <Link href={`/admin/offers/${p.id}`} className="font-medium hover:underline">
                        {p.providerName} – {p.name}
                      </Link>
                      <div className="text-xs text-muted-foreground">
                        {[CATEGORY_LABELS[p.category], ...describePlanParams(p)].join(" · ")}
                      </div>
                    </td>
                    <td className="py-2 pr-4 text-xs">
                      {describeTerm(p.contractTermMonths)}
                      {p.newCustomersOnly && <div>Tik naujiems klientams</div>}
                      {p.availableUntil && <div>Užsakyti iki {p.availableUntil}</div>}
                    </td>
                    <td className="py-2 pr-4 tabular-nums">
                      {p.currentPrice ? (
                        <>
                          {formatMoney(p.currentPrice.monthlyFee)}/mėn.
                          {p.currentPrice.energyPricePerKwh !== null && (
                            <div className="text-xs">{formatKwhPrice(p.currentPrice.energyPricePerKwh)}</div>
                          )}
                          <div className="text-xs text-muted-foreground">nuo {p.currentPrice.validFrom}</div>
                        </>
                      ) : (
                        <span className="text-destructive">Nėra kainos</span>
                      )}
                    </td>
                    <td className="py-2 pr-4 text-xs whitespace-nowrap">
                      {p.lastCheckedAt ?? "—"}
                      {isStale(p.lastCheckedAt) && <div className="text-amber-700">Senesnė nei 30 d.</div>}
                    </td>
                    <td className="py-2 text-xs">{p.isActive ? "Aktyvus" : "Išjungtas"}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </CardContent>
    </Card>
  );
}
