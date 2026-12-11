"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { ArrowLeft, Download, Eye, FilePlus2, ShieldCheck } from "lucide-react";

import { ContractStatusBadge } from "@/components/contracts/status-badge";
import { DocumentPreview } from "@/components/documents/document-preview";
import { downloadDocument } from "@/components/documents/document-file";
import { ExtractionBadge } from "@/components/documents/extraction-badge";
import { SwitchStatusBadge } from "@/components/switching/switch-status-badge";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import {
  adminApi,
  adminRecommendationsApi,
  type AdminHousehold,
  type Contract,
  type ContractDocument,
} from "@/lib/api";
import {
  CATEGORY_LABELS,
  DOCUMENT_TYPE_LABELS,
  describeEnd,
  formatDate,
  formatDateTime,
  formatFileSize,
  formatMoney,
} from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { OFFER_CATEGORIES } from "@/lib/offers/format";
import { RECOMMENDATION_ORIGIN_LABELS, RECOMMENDATION_STATUS_LABELS } from "@/lib/recommendations/format";

export function AdminClientDetail({ householdId }: { householdId: string }) {
  const router = useRouter();
  const [data, setData] = useState<AdminHousehold | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [preview, setPreview] = useState<ContractDocument | null>(null);
  const [creatingFor, setCreatingFor] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    adminApi.household(householdId).then(
      (d) => !cancelled && setData(d),
      (e) => !cancelled && setError(errorMessage(e, "Nepavyko įkelti kliento.")),
    );
    return () => {
      cancelled = true;
    };
  }, [householdId]);

  if (error && !data) return <Alert variant="destructive">{error}</Alert>;
  if (!data) return <p className="text-muted-foreground">Kraunama…</p>;

  const contractName = (id: string | null) => {
    const c = data.contracts.find((x) => x.id === id);
    return c ? `${CATEGORY_LABELS[c.category]}: ${c.providerName}` : "—";
  };

  async function prepareRecommendation(contract: Contract) {
    setCreatingFor(contract.id);
    setError(null);
    try {
      const draft = await adminRecommendationsApi.create(householdId, contract.id);
      router.push(`/admin/recommendations/${draft.recommendation.id}`);
    } catch (e) {
      setError(errorMessage(e, "Nepavyko paruošti rekomendacijos."));
      setCreatingFor(null);
    }
  }

  async function download(document: ContractDocument) {
    try {
      await downloadDocument(householdId, document, true);
    } catch (e) {
      setError(errorMessage(e, "Nepavyko atsisiųsti dokumento."));
    }
  }

  return (
    <div className="grid gap-6">
      <div className="grid gap-2">
        <Link
          href="/admin/clients"
          className="inline-flex w-fit items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="size-4" />
          Klientai
        </Link>
        <h2 className="text-xl font-semibold tracking-tight">{data.name}</h2>
        <p className="text-sm text-muted-foreground">
          {data.city ?? "Miestas nenurodytas"}
          {data.residentCount ? ` · ${data.residentCount} gyv.` : ""} · priminimas prieš {data.renewalReminderDays} d. ·
          užsiregistravo {formatDateTime(data.createdAt)}
        </p>
        <p className="inline-flex items-center gap-1.5 text-xs text-muted-foreground">
          <ShieldCheck className="size-3.5" />
          Kliento duomenys matomi tik administratoriams; ši peržiūra ir dokumentų atidarymai registruojami žurnale.
        </p>
      </div>
      {error && <Alert variant="destructive">{error}</Alert>}

      <Card>
        <CardHeader>
          <CardTitle>Nariai</CardTitle>
        </CardHeader>
        <CardContent>
          <Table head={["Vardas", "El. paštas", "Vaidmuo", "Paskutinis prisijungimas"]}>
            {data.members.map((m) => (
              <tr key={m.id}>
                <td className="py-2 pr-4 font-medium">{m.fullName}</td>
                <td className="py-2 pr-4">{m.email}</td>
                <td className="py-2 pr-4">
                  {m.householdRole === "Owner" ? "Savininkas" : "Narys"}
                  {m.role === "Admin" ? " · administratorius" : ""}
                </td>
                <td className="py-2 whitespace-nowrap">{m.lastLoginAt ? formatDateTime(m.lastLoginAt) : "—"}</td>
              </tr>
            ))}
          </Table>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Sutartys ({data.contracts.length})</CardTitle>
          <CardDescription>
            „Paruošti rekomendaciją“ sukuria juodraštį – klientas jį pamatys tik jums patvirtinus.
          </CardDescription>
        </CardHeader>
        <CardContent>
          <Table head={["Sutartis", "Sutarties nr.", "Kaina", "Pabaiga", "Būsena", ""]} empty="Sutarčių nėra.">
            {data.contracts.map((c) => (
              <tr key={c.id}>
                <td className="py-2 pr-4">
                  <div className="font-medium">{c.providerName}</div>
                  <div className="text-muted-foreground">
                    {CATEGORY_LABELS[c.category]}
                    {c.planName ? ` · ${c.planName}` : ""}
                  </div>
                </td>
                <td className="py-2 pr-4">{c.contractNumber ?? "—"}</td>
                <td className="py-2 pr-4 whitespace-nowrap tabular-nums">
                  {formatMoney(c.currentMonthlyCost)}/mėn.
                  {c.terminationFee ? (
                    <div className="text-xs text-muted-foreground">nutraukimas {formatMoney(c.terminationFee)}</div>
                  ) : null}
                </td>
                <td className="py-2 pr-4 whitespace-nowrap">
                  {formatDate(c.endDate)}
                  <div className="text-xs text-muted-foreground">{describeEnd(c)}</div>
                </td>
                <td className="py-2 pr-4">
                  <ContractStatusBadge status={c.status} />
                </td>
                <td className="py-2 text-right">
                  {OFFER_CATEGORIES.includes(c.category) && (
                    <Button
                      size="sm"
                      variant="outline"
                      disabled={creatingFor !== null}
                      onClick={() => void prepareRecommendation(c)}
                    >
                      <FilePlus2 />
                      {creatingFor === c.id ? "Skaičiuojama…" : "Paruošti rekomendaciją"}
                    </Button>
                  )}
                </td>
              </tr>
            ))}
          </Table>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Dokumentai ({data.documents.length})</CardTitle>
        </CardHeader>
        <CardContent>
          <Table head={["Failas", "Sutartis", "Įkelta", "AI duomenys", ""]} empty="Dokumentų nėra.">
            {data.documents.map((d) => (
              <tr key={d.id}>
                <td className="py-2 pr-4">
                  <div className="font-medium break-all">{d.fileName}</div>
                  <div className="text-muted-foreground">
                    {DOCUMENT_TYPE_LABELS[d.type]} · {formatFileSize(d.sizeBytes)}
                  </div>
                </td>
                <td className="py-2 pr-4">{contractName(d.contractId)}</td>
                <td className="py-2 pr-4 whitespace-nowrap">{formatDateTime(d.createdAt)}</td>
                <td className="py-2 pr-4">
                  {d.extractionStatus ? (
                    <ExtractionBadge
                      status={d.extractionStatus}
                      verificationStatus={d.verificationStatus}
                      error={null}
                    />
                  ) : (
                    "—"
                  )}
                </td>
                <td className="py-2 text-right whitespace-nowrap">
                  <Button size="sm" variant="ghost" onClick={() => setPreview(d)} aria-label="Peržiūrėti">
                    <Eye />
                  </Button>
                  <Button size="sm" variant="ghost" onClick={() => void download(d)} aria-label="Atsisiųsti">
                    <Download />
                  </Button>
                </td>
              </tr>
            ))}
          </Table>
        </CardContent>
      </Card>

      <div className="grid gap-6 lg:grid-cols-2">
        <Card>
          <CardHeader>
            <CardTitle>Keitimo užklausos ({data.switchRequests.length})</CardTitle>
          </CardHeader>
          <CardContent>
            <Table head={["Pateikta", "Keitimas", "Būsena"]} empty="Užklausų nėra.">
              {data.switchRequests.map((r) => (
                <tr key={r.id}>
                  <td className="py-2 pr-4 whitespace-nowrap">
                    <Link href={`/admin/switch-requests/${r.id}`} className="font-medium hover:underline">
                      {formatDateTime(r.createdAt)}
                    </Link>
                  </td>
                  <td className="py-2 pr-4">
                    {r.currentProviderName} → {r.newProviderName}
                  </td>
                  <td className="py-2">
                    <SwitchStatusBadge status={r.status} admin />
                  </td>
                </tr>
              ))}
            </Table>
          </CardContent>
        </Card>
        <Card>
          <CardHeader>
            <CardTitle>Rekomendacijos ({data.recommendations.length})</CardTitle>
          </CardHeader>
          <CardContent>
            <Table head={["Sukurta", "Sutartis", "Kas", "Būsena"]} empty="Palyginimų nėra.">
              {data.recommendations.map((r) => (
                <tr key={r.id}>
                  <td className="py-2 pr-4 whitespace-nowrap">
                    <Link href={`/admin/recommendations/${r.id}`} className="font-medium hover:underline">
                      {formatDateTime(r.createdAt)}
                    </Link>
                  </td>
                  <td className="py-2 pr-4">{r.currentProviderName}</td>
                  <td className="py-2 pr-4">{RECOMMENDATION_ORIGIN_LABELS[r.origin]}</td>
                  <td className="py-2">{RECOMMENDATION_STATUS_LABELS[r.status]}</td>
                </tr>
              ))}
            </Table>
          </CardContent>
        </Card>
      </div>

      <DocumentPreview
        householdId={householdId}
        admin
        document={preview}
        onOpenChange={(open) => !open && setPreview(null)}
        onDownload={(d) => void download(d)}
      />
    </div>
  );
}

function Table({ head, empty, children }: { head: string[]; empty?: string; children: React.ReactNode[] }) {
  if (children.length === 0 && empty) return <p className="text-sm text-muted-foreground">{empty}</p>;
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-sm">
        <thead className="text-left text-muted-foreground">
          <tr className="border-b">
            {head.map((h, i) => (
              <th key={i} className="py-2 pr-4 font-medium">
                {h}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y">{children}</tbody>
      </table>
    </div>
  );
}
