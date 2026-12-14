"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { ArrowLeft } from "lucide-react";

import { AuthorizationList, SwitchTimeline } from "@/components/switching/switch-history";
import { SwitchStatusBadge } from "@/components/switching/switch-status-badge";
import { SwitchSummaryView } from "@/components/switching/switch-summary";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Label } from "@/components/ui/label";
import { Select } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import { adminSwitchRequestsApi, type AdminSwitchRequest, type SwitchRequestStatus } from "@/lib/api";
import { formatDateTime } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { SWITCH_STATUS_LABELS, isOpenSwitchStatus } from "@/lib/switching/format";
import { InternalNotes } from "./internal-notes";
import { OutcomeForm } from "./outcome-form";
import { SavingsInvoiceCard } from "./savings-invoice-card";

const NOTE_REQUIRED: SwitchRequestStatus[] = ["AwaitingCustomer", "Cancelled"];

export function AdminSwitchRequestDetail({ requestId }: { requestId: string }) {
  const [data, setData] = useState<AdminSwitchRequest | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    adminSwitchRequestsApi.get(requestId).then(
      (d) => !cancelled && setData(d),
      (e) => !cancelled && setError(errorMessage(e, "Nepavyko įkelti užklausos.")),
    );
    return () => {
      cancelled = true;
    };
  }, [requestId]);

  if (error && !data) return <Alert variant="destructive">{error}</Alert>;
  if (!data) return <p className="text-muted-foreground">Kraunama…</p>;

  const r = data.request;
  const s = r.summary;
  return (
    <div className="grid gap-6">
      <div className="grid gap-2">
        <Link
          href="/admin/switch-requests"
          className="inline-flex w-fit items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="size-4" />
          Keitimo užklausos
        </Link>
        <div className="flex flex-wrap items-center gap-3">
          <h2 className="text-xl font-semibold tracking-tight">
            {s.currentProviderName} → {s.newProviderName} – {s.newPlanName}
          </h2>
          <SwitchStatusBadge status={r.status} admin />
        </div>
        <p className="text-sm text-muted-foreground">
          <Link href={`/admin/clients/${data.householdId}`} className="hover:underline">
            {data.householdName}
          </Link>
          {data.householdCity ? `, ${data.householdCity}` : ""} · pateikė {data.createdByName ?? "—"}
          {data.createdByEmail ? ` (${data.createdByEmail})` : ""} · {formatDateTime(r.createdAt)}
          {r.contactPhone ? ` · tel. ${r.contactPhone}` : ""}
          {s.contractNumber ? ` · sutarties nr. ${s.contractNumber}` : ""}
        </p>
      </div>

      {data.nextStatuses.length > 0 && <StatusForm data={data} onChange={setData} />}

      <div className="grid gap-6 lg:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
        <Card>
          <CardHeader>
            <CardTitle>Kliento patvirtinta suvestinė</CardTitle>
            <CardDescription>Patvirtinta {formatDateTime(r.summaryConfirmedAt)}.</CardDescription>
          </CardHeader>
          <CardContent className="grid gap-4">
            <SwitchSummaryView summary={s} />
            {r.customerNote && (
              <p className="border-t pt-4 text-sm">
                <span className="text-muted-foreground">Kliento pastaba: </span>
                {r.customerNote}
              </p>
            )}
          </CardContent>
        </Card>
        <div className="grid content-start gap-6">
          <OutcomeForm
            key={`${data.request.status}-${data.outcome.serviceFee}-${data.outcome.serviceFeePaidOn}`}
            data={data}
            onChange={setData}
          />
          <SavingsInvoiceCard
            requestId={data.request.id}
            version={data}
            onIssued={() => adminSwitchRequestsApi.get(requestId).then(setData, () => undefined)}
          />
          <InternalNotes data={data} onChange={setData} />
          <Card>
            <CardHeader>
              <CardTitle>Eiga</CardTitle>
            </CardHeader>
            <CardContent>
              <SwitchTimeline history={r.history} admin />
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle>Sutikimai</CardTitle>
            </CardHeader>
            <CardContent>
              <AuthorizationList authorizations={r.authorizations} requestOpen={isOpenSwitchStatus(r.status)} />
            </CardContent>
          </Card>
        </div>
      </div>
    </div>
  );
}

function StatusForm({ data, onChange }: { data: AdminSwitchRequest; onChange: (d: AdminSwitchRequest) => void }) {
  const [status, setStatus] = useState<SwitchRequestStatus>(data.nextStatuses[0]);
  const [note, setNote] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const noteRequired = NOTE_REQUIRED.includes(status);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError(null);
    try {
      const updated = await adminSwitchRequestsApi.changeStatus(data.request.id, status, note.trim() || null);
      onChange(updated);
      setStatus(updated.nextStatuses[0]);
      setNote("");
    } catch (err) {
      setError(errorMessage(err, "Nepavyko pakeisti būsenos."));
    } finally {
      setSaving(false);
    }
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Keisti būseną</CardTitle>
        <CardDescription>Komentarą klientas matys užklausos eigoje.</CardDescription>
      </CardHeader>
      <CardContent>
        <form onSubmit={submit} className="grid gap-3 sm:grid-cols-[14rem_1fr_auto] sm:items-end">
          <div className="grid gap-2">
            <Label htmlFor="admin-switch-status">Nauja būsena</Label>
            <Select
              id="admin-switch-status"
              value={status}
              onChange={(e) => setStatus(e.target.value as SwitchRequestStatus)}
            >
              {data.nextStatuses.map((s) => (
                <option key={s} value={s}>
                  {SWITCH_STATUS_LABELS[s]}
                </option>
              ))}
            </Select>
          </div>
          <div className="grid gap-2">
            <Label htmlFor="admin-switch-note">Komentaras klientui{noteRequired ? " (privalomas)" : ""}</Label>
            <Textarea
              id="admin-switch-note"
              value={note}
              onChange={(e) => setNote(e.target.value)}
              maxLength={2000}
              className="min-h-9"
              required={noteRequired}
            />
          </div>
          <Button type="submit" disabled={saving || (noteRequired && note.trim() === "")}>
            {saving ? "Saugoma…" : "Išsaugoti"}
          </Button>
          {error && (
            <Alert variant="destructive" className="sm:col-span-3">
              {error}
            </Alert>
          )}
        </form>
      </CardContent>
    </Card>
  );
}
