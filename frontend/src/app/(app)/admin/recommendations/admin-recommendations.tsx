"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

import { Alert } from "@/components/ui/alert";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Select } from "@/components/ui/select";
import {
  adminRecommendationsApi,
  type AdminRecommendationListItem,
  type RecommendationOrigin,
  type RecommendationStatus,
} from "@/lib/api";
import { CATEGORY_LABELS, formatDateTime, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { RECOMMENDATION_ORIGIN_LABELS, RECOMMENDATION_STATUS_LABELS } from "@/lib/recommendations/format";
import { RecommendationStatusBadge } from "./status-badge";

interface Props {
  initialStatus?: RecommendationStatus;
  initialOrigin?: RecommendationOrigin;
}

export function AdminRecommendations({ initialStatus, initialOrigin }: Props) {
  const [status, setStatus] = useState<RecommendationStatus | "">(initialStatus ?? "");
  const [origin, setOrigin] = useState<RecommendationOrigin | "">(initialOrigin ?? "");
  const key = `${status}|${origin}`;
  const [data, setData] = useState<{ key: string; list: AdminRecommendationListItem[] } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const loading = data?.key !== key;

  useEffect(() => {
    let cancelled = false;
    adminRecommendationsApi.list({ status: status || undefined, origin: origin || undefined }).then(
      (list) => {
        if (cancelled) return;
        setData({ key: `${status}|${origin}`, list });
        setError(null);
      },
      (e) => {
        if (cancelled) return;
        setData({ key: `${status}|${origin}`, list: [] });
        setError(errorMessage(e, "Nepavyko įkelti rekomendacijų."));
      },
    );
    return () => {
      cancelled = true;
    };
  }, [status, origin]);

  return (
    <Card>
      <CardHeader>
        <CardTitle>Rekomendacijos</CardTitle>
        <CardDescription>
          Administratoriaus paruošti juodraščiai klientas nemato, kol jų nepatvirtinate. Naują rekomendaciją ruoškite iš
          kliento kortelės (Klientai → sutartis → „Paruošti rekomendaciją“).
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-4">
        <div className="flex flex-wrap gap-2">
          <Select
            aria-label="Būsena"
            className="w-48"
            value={status}
            onChange={(e) => setStatus(e.target.value as RecommendationStatus | "")}
          >
            <option value="">Visos būsenos</option>
            {(Object.keys(RECOMMENDATION_STATUS_LABELS) as RecommendationStatus[]).map((s) => (
              <option key={s} value={s}>
                {RECOMMENDATION_STATUS_LABELS[s]}
              </option>
            ))}
          </Select>
          <Select
            aria-label="Kas paruošė"
            className="w-48"
            value={origin}
            onChange={(e) => setOrigin(e.target.value as RecommendationOrigin | "")}
          >
            <option value="">Paruošė bet kas</option>
            {(Object.keys(RECOMMENDATION_ORIGIN_LABELS) as RecommendationOrigin[]).map((o) => (
              <option key={o} value={o}>
                {RECOMMENDATION_ORIGIN_LABELS[o]}
              </option>
            ))}
          </Select>
        </div>
        {error && <Alert variant="destructive">{error}</Alert>}
        {loading ? (
          <p className="text-sm text-muted-foreground">Kraunama…</p>
        ) : data!.list.length === 0 ? (
          <p className="text-sm text-muted-foreground">Rekomendacijų nėra.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead className="text-left text-muted-foreground">
                <tr className="border-b">
                  <th className="py-2 pr-4 font-medium">Sukurta</th>
                  <th className="py-2 pr-4 font-medium">Klientas</th>
                  <th className="py-2 pr-4 font-medium">Sutartis</th>
                  <th className="py-2 pr-4 font-medium">Rekomenduojama</th>
                  <th className="py-2 pr-4 text-right font-medium">Sutaupymas</th>
                  <th className="py-2 pr-4 font-medium">Paruošė</th>
                  <th className="py-2 font-medium">Būsena</th>
                </tr>
              </thead>
              <tbody className="divide-y">
                {data!.list.map((r) => (
                  <tr key={r.id}>
                    <td className="py-2 pr-4 whitespace-nowrap">
                      <Link href={`/admin/recommendations/${r.id}`} className="font-medium hover:underline">
                        {formatDateTime(r.createdAt)}
                      </Link>
                    </td>
                    <td className="py-2 pr-4">
                      <Link href={`/admin/clients/${r.householdId}`} className="hover:underline">
                        {r.householdName}
                      </Link>
                    </td>
                    <td className="py-2 pr-4">
                      <span className="text-muted-foreground">{CATEGORY_LABELS[r.category]}: </span>
                      {r.currentProviderName}
                    </td>
                    <td className="py-2 pr-4">{r.recommendedOffer ?? "—"}</td>
                    <td className="py-2 pr-4 text-right tabular-nums">
                      {r.bestSavings !== null ? formatMoney(r.bestSavings) : "—"}
                    </td>
                    <td className="py-2 pr-4">{RECOMMENDATION_ORIGIN_LABELS[r.origin]}</td>
                    <td className="py-2">
                      <RecommendationStatusBadge status={r.status} />
                    </td>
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
