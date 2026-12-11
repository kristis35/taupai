"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { ArrowLeft } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { AuthorizationList, SwitchTimeline } from "@/components/switching/switch-history";
import { SwitchStatusBadge } from "@/components/switching/switch-status-badge";
import { SwitchSummaryView } from "@/components/switching/switch-summary";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { ApiError, switchRequestsApi, type SwitchRequest } from "@/lib/api";
import { formatDateTime } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { SWITCH_STATUS_HINTS, isOpenSwitchStatus } from "@/lib/switching/format";

export function SwitchRequestDetail({ requestId }: { requestId: string }) {
  const { user } = useAuth();
  const householdId = user?.householdId;
  const isOwner = user?.householdRole === "Owner";
  const [request, setRequest] = useState<SwitchRequest | null>(null);
  const [state, setState] = useState<"loading" | "ready" | "notFound" | "error">("loading");
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!householdId) return;
    let cancelled = false;
    switchRequestsApi.get(householdId, requestId).then(
      (r) => {
        if (cancelled) return;
        setRequest(r);
        setState("ready");
      },
      (e) => {
        if (cancelled) return;
        setState(e instanceof ApiError && e.status === 404 ? "notFound" : "error");
        setError(errorMessage(e, "Nepavyko įkelti užklausos."));
      },
    );
    return () => {
      cancelled = true;
    };
  }, [householdId, requestId]);

  if (state === "loading") return <p className="text-muted-foreground">Kraunama…</p>;
  if (state === "notFound")
    return (
      <Alert>
        Užklausa nerasta.{" "}
        <Link href="/switch-requests" className="font-medium underline-offset-4 hover:underline">
          Visos užklausos
        </Link>
      </Alert>
    );
  if (state === "error" || !request) return <Alert variant="destructive">{error}</Alert>;

  const s = request.summary;
  return (
    <div className="grid gap-6">
      <div className="grid gap-2">
        <Link
          href="/switch-requests"
          className="inline-flex w-fit items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="size-4" />
          Keitimo užklausos
        </Link>
        <div className="flex flex-wrap items-center gap-3">
          <h1 className="text-2xl font-semibold tracking-tight">
            {s.currentProviderName} → {s.newProviderName}
          </h1>
          <SwitchStatusBadge status={request.status} />
        </div>
        <p className="text-muted-foreground">
          {SWITCH_STATUS_HINTS[request.status]} Pateikta {formatDateTime(request.createdAt)}.
        </p>
      </div>

      {householdId && isOwner && (request.canReply || request.canCancel) && (
        <CustomerActions householdId={householdId} request={request} onChange={setRequest} />
      )}

      <div className="grid gap-6 lg:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
        <Card>
          <CardHeader>
            <CardTitle>Patvirtinta suvestinė</CardTitle>
            <CardDescription>
              Tokia, kokią patvirtinote {formatDateTime(request.summaryConfirmedAt)}. Jei teikėjo sąlygos skirsis,
              paklausime prieš tęsdami.
            </CardDescription>
          </CardHeader>
          <CardContent className="grid gap-4">
            <SwitchSummaryView summary={s} />
            {(request.contactPhone || request.customerNote) && (
              <dl className="grid gap-1 border-t pt-4 text-sm">
                {request.contactPhone && (
                  <div>
                    <dt className="inline text-muted-foreground">Telefonas: </dt>
                    <dd className="inline">{request.contactPhone}</dd>
                  </div>
                )}
                {request.customerNote && (
                  <div>
                    <dt className="inline text-muted-foreground">Pastaba: </dt>
                    <dd className="inline">{request.customerNote}</dd>
                  </div>
                )}
              </dl>
            )}
          </CardContent>
        </Card>
        <div className="grid content-start gap-6">
          <Card>
            <CardHeader>
              <CardTitle>Eiga</CardTitle>
            </CardHeader>
            <CardContent>
              <SwitchTimeline history={request.history} />
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle>Sutikimai ir įgaliojimas</CardTitle>
              <CardDescription>Kiekvienas sutikimas užregistruotas atskirai su tiksliu tekstu.</CardDescription>
            </CardHeader>
            <CardContent>
              <AuthorizationList
                authorizations={request.authorizations}
                requestOpen={isOpenSwitchStatus(request.status)}
              />
            </CardContent>
          </Card>
        </div>
      </div>
    </div>
  );
}

function CustomerActions({
  householdId,
  request,
  onChange,
}: {
  householdId: string;
  request: SwitchRequest;
  onChange: (r: SwitchRequest) => void;
}) {
  const [text, setText] = useState("");
  const [busy, setBusy] = useState<"reply" | "cancel" | null>(null);
  const [confirmCancel, setConfirmCancel] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const lastAdminNote = [...request.history].reverse().find((h) => h.actor === "Admin" && h.note)?.note;

  async function run(kind: "reply" | "cancel") {
    setBusy(kind);
    setError(null);
    try {
      const updated =
        kind === "reply"
          ? await switchRequestsApi.reply(householdId, request.id, text.trim())
          : await switchRequestsApi.cancel(householdId, request.id, text.trim() || null);
      onChange(updated);
      setText("");
      setConfirmCancel(false);
    } catch (e) {
      setError(errorMessage(e, kind === "reply" ? "Nepavyko išsiųsti atsakymo." : "Nepavyko atšaukti užklausos."));
    } finally {
      setBusy(null);
    }
  }

  return (
    <Card className={request.canReply ? "border-amber-500/50" : undefined}>
      <CardHeader>
        <CardTitle>{request.canReply ? "Laukiame jūsų atsakymo" : "Užklausos veiksmai"}</CardTitle>
        {request.canReply && lastAdminNote && (
          <CardDescription className="whitespace-pre-line text-foreground">{lastAdminNote}</CardDescription>
        )}
      </CardHeader>
      <CardContent className="grid gap-3">
        <div className="grid gap-2">
          <Label htmlFor="switch-action-text">
            {request.canReply ? "Atsakymas" : "Atšaukimo priežastis (neprivaloma)"}
          </Label>
          <Textarea
            id="switch-action-text"
            value={text}
            onChange={(e) => setText(e.target.value)}
            maxLength={2000}
            disabled={busy !== null}
          />
        </div>
        {error && <Alert variant="destructive">{error}</Alert>}
        <div className="flex flex-wrap justify-end gap-2">
          {request.canCancel &&
            (confirmCancel ? (
              <>
                <span className="self-center text-sm text-muted-foreground">
                  Atšaukus užklausą atšaukiami ir jūsų sutikimai.
                </span>
                <Button variant="ghost" onClick={() => setConfirmCancel(false)} disabled={busy !== null}>
                  Ne
                </Button>
                <Button variant="destructive" onClick={() => void run("cancel")} disabled={busy !== null}>
                  {busy === "cancel" ? "Atšaukiama…" : "Taip, atšaukti"}
                </Button>
              </>
            ) : (
              <Button variant="outline" onClick={() => setConfirmCancel(true)} disabled={busy !== null}>
                Atšaukti užklausą
              </Button>
            ))}
          {request.canReply && !confirmCancel && (
            <Button onClick={() => void run("reply")} disabled={busy !== null || text.trim() === ""}>
              {busy === "reply" ? "Siunčiama…" : "Atsakyti"}
            </Button>
          )}
        </div>
      </CardContent>
    </Card>
  );
}
