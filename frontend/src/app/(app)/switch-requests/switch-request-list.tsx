"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { ArrowRight } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { SwitchStatusBadge } from "@/components/switching/switch-status-badge";
import { Alert } from "@/components/ui/alert";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { switchRequestsApi, type SwitchRequestListItem } from "@/lib/api";
import { CATEGORY_LABELS, formatDate, formatDateTime, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { SWITCH_STATUS_HINTS, isOpenSwitchStatus } from "@/lib/switching/format";

/** Kliento keitimo užklausų istorija ir būsenos (SW-06). */
export function SwitchRequestList() {
  const { user } = useAuth();
  const householdId = user?.householdId;
  const [list, setList] = useState<SwitchRequestListItem[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!householdId) return;
    let cancelled = false;
    switchRequestsApi.list(householdId).then(
      (l) => !cancelled && setList(l),
      (e) => {
        if (cancelled) return;
        setList([]);
        setError(errorMessage(e, "Nepavyko įkelti užklausų."));
      },
    );
    return () => {
      cancelled = true;
    };
  }, [householdId]);

  const open = list?.filter((r) => isOpenSwitchStatus(r.status)) ?? [];
  const closed = list?.filter((r) => !isOpenSwitchStatus(r.status)) ?? [];

  return (
    <div className="grid gap-6">
      <div className="grid gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">Keitimo užklausos</h1>
        <p className="text-muted-foreground">
          Užklausos „Sutvarkyk už mane“ – teikėjų keitimai, kuriuos tvarkome jūsų vardu.
        </p>
      </div>
      {error && <Alert variant="destructive">{error}</Alert>}
      {list === null ? (
        <p className="text-muted-foreground">Kraunama…</p>
      ) : list.length === 0 ? (
        <Card>
          <CardContent className="grid gap-2 py-6 text-sm">
            <p>Keitimo užklausų dar nėra.</p>
            <p className="text-muted-foreground">
              Atsidarykite sutartį, palyginkite pasiūlymus ir prie tinkamo spauskite „Sutvarkyk už mane“.{" "}
              <Link href="/contracts" className="font-medium text-foreground underline-offset-4 hover:underline">
                Į sutartis
              </Link>
            </p>
          </CardContent>
        </Card>
      ) : (
        <>
          <Section title="Vykdomos" description="Užklausos, kurios dar tvarkomos." items={open} />
          <Section title="Istorija" description="Užbaigtos ir atšauktos užklausos." items={closed} />
        </>
      )}
    </div>
  );
}

function Section({
  title,
  description,
  items,
}: {
  title: string;
  description: string;
  items: SwitchRequestListItem[];
}) {
  if (items.length === 0) return null;
  return (
    <Card>
      <CardHeader>
        <CardTitle>
          {title} ({items.length})
        </CardTitle>
        <CardDescription>{description}</CardDescription>
      </CardHeader>
      <CardContent className="grid divide-y p-0">
        {items.map((r) => (
          <Link
            key={r.id}
            href={`/switch-requests/${r.id}`}
            className="grid gap-1.5 px-6 py-4 transition-colors hover:bg-muted/50"
          >
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex flex-wrap items-center gap-2">
                <span className="text-sm text-muted-foreground">{CATEGORY_LABELS[r.category]}</span>
                <span className="font-medium">{r.currentProviderName}</span>
                <ArrowRight className="size-4 text-muted-foreground" />
                <span className="font-medium">
                  {r.newProviderName} – {r.newPlanName}
                </span>
              </div>
              <SwitchStatusBadge status={r.status} />
            </div>
            <div className="flex flex-wrap justify-between gap-2 text-sm text-muted-foreground">
              <span>
                Pateikta {formatDateTime(r.createdAt)} · keitimas nuo {formatDate(r.switchDate)}
              </span>
              <span className="tabular-nums">
                {formatMoney(r.newCost)} per {r.months} mėn.
                {r.savings > 0 && (
                  <span className="text-emerald-700 dark:text-emerald-400"> · sutaupote {formatMoney(r.savings)}</span>
                )}
              </span>
            </div>
            {isOpenSwitchStatus(r.status) && (
              <p className="text-sm">
                {r.status === "AwaitingCustomer" && r.lastNote ? r.lastNote : SWITCH_STATUS_HINTS[r.status]}
              </p>
            )}
          </Link>
        ))}
      </CardContent>
    </Card>
  );
}
