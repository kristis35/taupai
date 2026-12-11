"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

import { SwitchStatusBadge } from "@/components/switching/switch-status-badge";
import { Alert } from "@/components/ui/alert";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Select } from "@/components/ui/select";
import { adminSwitchRequestsApi, type SwitchRequestListItem, type SwitchRequestStatus } from "@/lib/api";
import { CATEGORY_LABELS, formatDate, formatDateTime, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { SWITCH_STATUSES, SWITCH_STATUS_LABELS } from "@/lib/switching/format";

export function AdminSwitchRequests({ initialStatus }: { initialStatus?: SwitchRequestStatus }) {
  const [status, setStatus] = useState<SwitchRequestStatus | "">(initialStatus ?? "");
  const [data, setData] = useState<{ status: string; list: SwitchRequestListItem[] } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const loading = data?.status !== status;

  useEffect(() => {
    let cancelled = false;
    adminSwitchRequestsApi.list(status || undefined).then(
      (list) => {
        if (cancelled) return;
        setData({ status, list });
        setError(null);
      },
      (e) => {
        if (cancelled) return;
        setData({ status, list: [] });
        setError(errorMessage(e, "Nepavyko įkelti užklausų."));
      },
    );
    return () => {
      cancelled = true;
    };
  }, [status]);

  return (
    <Card>
      <CardHeader>
        <CardTitle>Keitimo užklausos</CardTitle>
        <CardDescription>
          Klientų „Sutvarkyk už mane“ užklausos. Atviros rodomos pirmos, seniausios viršuje.
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-4">
        <div className="max-w-xs">
          <Select
            aria-label="Būsena"
            value={status}
            onChange={(e) => setStatus(e.target.value as SwitchRequestStatus | "")}
          >
            <option value="">Visos būsenos</option>
            {SWITCH_STATUSES.map((s) => (
              <option key={s} value={s}>
                {SWITCH_STATUS_LABELS[s]}
              </option>
            ))}
          </Select>
        </div>
        {error && <Alert variant="destructive">{error}</Alert>}
        {loading ? (
          <p className="text-sm text-muted-foreground">Kraunama…</p>
        ) : data!.list.length === 0 ? (
          <p className="text-sm text-muted-foreground">Užklausų nėra.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead className="text-left text-muted-foreground">
                <tr className="border-b">
                  <th className="py-2 pr-4 font-medium">Pateikta</th>
                  <th className="py-2 pr-4 font-medium">Namų ūkis</th>
                  <th className="py-2 pr-4 font-medium">Keitimas</th>
                  <th className="py-2 pr-4 font-medium">Nuo</th>
                  <th className="py-2 pr-4 text-right font-medium">Sutaupymas</th>
                  <th className="py-2 font-medium">Būsena</th>
                </tr>
              </thead>
              <tbody className="divide-y">
                {data!.list.map((r) => (
                  <tr key={r.id}>
                    <td className="py-2 pr-4 whitespace-nowrap">
                      <Link href={`/admin/switch-requests/${r.id}`} className="font-medium hover:underline">
                        {formatDateTime(r.createdAt)}
                      </Link>
                    </td>
                    <td className="py-2 pr-4">{r.householdName}</td>
                    <td className="py-2 pr-4">
                      <span className="text-muted-foreground">{CATEGORY_LABELS[r.category]}: </span>
                      {r.currentProviderName} → {r.newProviderName} – {r.newPlanName}
                    </td>
                    <td className="py-2 pr-4 whitespace-nowrap">{formatDate(r.switchDate)}</td>
                    <td className="py-2 pr-4 text-right tabular-nums">{formatMoney(r.savings)}</td>
                    <td className="py-2">
                      <SwitchStatusBadge status={r.status} admin />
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
