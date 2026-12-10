"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { ArrowLeft, ExternalLink, Pencil, PiggyBank, Trash2 } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { ContractStatusBadge } from "@/components/contracts/status-badge";
import { ContractDocuments } from "@/components/documents/contract-documents";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { contractsApi } from "@/lib/api";
import {
  CATEGORY_LABELS,
  describeDiscount,
  describeEnd,
  formatDate,
  formatDateTime,
  formatMoney,
} from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { OFFER_CATEGORIES } from "@/lib/offers/format";
import { ContractNotFound } from "./contract-not-found";
import { useContract } from "./use-contract";

export function ContractDetailView({ contractId }: { contractId: string }) {
  const { user } = useAuth();
  const router = useRouter();
  const state = useContract(contractId);
  const [deleting, setDeleting] = useState(false);
  const [deleteError, setDeleteError] = useState<string | null>(null);

  if (state.kind === "loading") return <p className="text-muted-foreground">Kraunama…</p>;
  if (state.kind === "notFound") return <ContractNotFound />;
  if (state.kind === "error") return <Alert variant="destructive">{state.message}</Alert>;

  const { contract, provider, documents } = state.detail;
  const discountDays = contract.daysUntilDiscountEnd;
  const discountEndingSoon = discountDays !== null && discountDays >= 0 && discountDays <= 30;
  const priceIncrease =
    contract.monthlyCostAfterDiscount !== null ? contract.monthlyCostAfterDiscount - contract.monthlyCost : null;

  async function onDelete() {
    if (!user) return;
    if (!window.confirm(`Ar tikrai norite ištrinti sutartį su ${contract.providerName}?`)) return;
    setDeleting(true);
    setDeleteError(null);
    try {
      await contractsApi.delete(user.householdId, contract.id);
      router.push("/contracts");
    } catch (e) {
      setDeleteError(errorMessage(e, "Nepavyko ištrinti sutarties."));
      setDeleting(false);
    }
  }

  return (
    <div className="grid gap-6">
      <div className="grid gap-2">
        <Link
          href="/contracts"
          className="inline-flex w-fit items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="size-4" />
          Sutartys
        </Link>
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div className="grid gap-1">
            <div className="flex flex-wrap items-center gap-3">
              <h1 className="text-2xl font-semibold tracking-tight">{contract.providerName}</h1>
              <ContractStatusBadge status={contract.status} />
            </div>
            <p className="text-muted-foreground">
              {[CATEGORY_LABELS[contract.category], contract.planName].filter(Boolean).join(" · ")}
            </p>
          </div>
          <div className="flex flex-wrap gap-2">
            {OFFER_CATEGORIES.includes(contract.category) && (
              <Button asChild>
                <Link href={`/contracts/${contract.id}/offers`}>
                  <PiggyBank />
                  Pigesni pasiūlymai
                </Link>
              </Button>
            )}
            <Button asChild variant="outline">
              <Link href={`/contracts/${contract.id}/edit`}>
                <Pencil />
                Redaguoti
              </Link>
            </Button>
            <Button variant="outline" onClick={() => void onDelete()} disabled={deleting}>
              <Trash2 />
              {deleting ? "Trinama…" : "Ištrinti"}
            </Button>
          </div>
        </div>
      </div>

      {deleteError && <Alert variant="destructive">{deleteError}</Alert>}

      {contract.status !== "Active" && (
        <Alert variant={contract.status === "Expired" ? "destructive" : "default"}>
          {contract.status === "Expired"
            ? "Sutarties terminas pasibaigė. Patikrinkite, ar ji pratęsta, ir atnaujinkite pabaigos datą."
            : `${describeEnd(contract)} iki sutarties pabaigos – pats laikas palyginti pasiūlymus prieš ją pratęsiant.`}
        </Alert>
      )}

      {discountEndingSoon && (
        <Alert>
          {describeDiscount(contract)}
          {priceIncrease !== null && priceIncrease > 0
            ? ` – po to kaina pakils ${formatMoney(priceIncrease)} iki ${formatMoney(contract.monthlyCostAfterDiscount!)} per mėn.`
            : "."}{" "}
          Verta pasitikrinti pasiūlymus dabar.
        </Alert>
      )}

      <div className="grid gap-4 sm:grid-cols-3">
        <Tile
          label="Kaina per mėn."
          value={formatMoney(contract.currentMonthlyCost)}
          hint={describeDiscount(contract) ?? undefined}
        />
        <Tile label="Per metus" value={formatMoney(contract.currentMonthlyCost * 12)} />
        <Tile
          label="Pabaiga"
          value={contract.endDate ? formatDate(contract.endDate) : "Neterminuota"}
          hint={contract.endDate ? describeEnd(contract) : undefined}
        />
      </div>

      <Card>
        <CardHeader>
          <CardTitle>Sutarties duomenys</CardTitle>
        </CardHeader>
        <CardContent>
          <dl className="grid gap-x-6 gap-y-4 text-sm sm:grid-cols-2">
            <Field label="Paslauga">{CATEGORY_LABELS[contract.category]}</Field>
            <Field label="Teikėjas">
              {provider?.website ? (
                <a
                  href={provider.website}
                  target="_blank"
                  rel="noopener noreferrer"
                  className="inline-flex items-center gap-1 hover:underline"
                >
                  {contract.providerName}
                  <ExternalLink className="size-3.5" />
                </a>
              ) : (
                contract.providerName
              )}
            </Field>
            <Field label="Planas">{contract.planName}</Field>
            <Field label="Sutarties nr.">{contract.contractNumber}</Field>
            <Field label="Pradžios data">{contract.startDate}</Field>
            <Field label="Pabaigos data">{contract.endDate}</Field>
            <Field label="Kaina su nuolaida">
              {contract.discountEndDate ? formatMoney(contract.monthlyCost) : null}
            </Field>
            <Field label="Nuolaida galioja iki">{contract.discountEndDate}</Field>
            <Field label="Kaina pasibaigus nuolaidai">
              {contract.monthlyCostAfterDiscount !== null ? formatMoney(contract.monthlyCostAfterDiscount) : null}
            </Field>
            <Field label="Nutraukimo mokestis">
              {contract.terminationFee !== null ? formatMoney(contract.terminationFee) : null}
            </Field>
            <Field label="Nutraukimo sąlygos" className="sm:col-span-2">
              {contract.terminationTerms}
            </Field>
            <Field label="Pastabos" className="sm:col-span-2">
              {contract.notes && <span className="whitespace-pre-line">{contract.notes}</span>}
            </Field>
            <Field label="Pridėta">{formatDateTime(contract.createdAt)}</Field>
            <Field label="Atnaujinta">{formatDateTime(contract.updatedAt)}</Field>
          </dl>
        </CardContent>
      </Card>

      {user && (
        <ContractDocuments
          householdId={user.householdId}
          contractId={contract.id}
          category={contract.category}
          initialDocuments={documents}
        />
      )}
    </div>
  );
}

function Tile({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <Card className="gap-1 py-4">
      <CardContent className="grid gap-1">
        <span className="text-sm text-muted-foreground">{label}</span>
        <span className="text-2xl font-semibold tabular-nums">{value}</span>
        {hint && <span className="text-xs text-muted-foreground">{hint}</span>}
      </CardContent>
    </Card>
  );
}

function Field({ label, children, className }: { label: string; children: React.ReactNode; className?: string }) {
  return (
    <div className={className}>
      <dt className="text-muted-foreground">{label}</dt>
      <dd className="mt-0.5 font-medium">{children || "—"}</dd>
    </div>
  );
}
