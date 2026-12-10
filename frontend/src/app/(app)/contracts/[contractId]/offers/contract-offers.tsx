"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { ArrowLeft } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { Alert } from "@/components/ui/alert";
import { Card, CardContent } from "@/components/ui/card";
import { recommendationsApi, type Contract, type Recommendation, type RecommendationCriteria } from "@/lib/api";
import { CATEGORY_LABELS, formatDateTime, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { OFFER_CATEGORIES } from "@/lib/offers/format";
import { ContractNotFound } from "../contract-not-found";
import { useContract } from "../use-contract";
import { CriteriaForm } from "./criteria-form";
import { OfferCard } from "./offer-card";
import { Assumptions, ExcludedOffers } from "./recommendation-details";

export function ContractOffers({ contractId }: { contractId: string }) {
  const state = useContract(contractId);

  if (state.kind === "loading") return <p className="text-muted-foreground">Kraunama…</p>;
  if (state.kind === "notFound") return <ContractNotFound />;
  if (state.kind === "error") return <Alert variant="destructive">{state.message}</Alert>;

  const { contract } = state.detail;
  return (
    <div className="grid gap-6">
      <div className="grid gap-2">
        <Link
          href={`/contracts/${contract.id}`}
          className="inline-flex w-fit items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="size-4" />
          {contract.providerName}
        </Link>
        <h1 className="text-2xl font-semibold tracking-tight">Pigesni pasiūlymai</h1>
        <p className="text-muted-foreground">
          {CATEGORY_LABELS[contract.category]} · dabar {contract.providerName}
          {contract.planName ? ` (${contract.planName})` : ""} – {formatMoney(contract.currentMonthlyCost)}/mėn.
        </p>
      </div>
      {OFFER_CATEGORIES.includes(contract.category) ? (
        <Comparison contract={contract} />
      ) : (
        <Alert>Pasiūlymų palyginimas kol kas galimas elektros, mobiliojo ryšio ir interneto sutartims.</Alert>
      )}
    </div>
  );
}

function Comparison({ contract }: { contract: Contract }) {
  const { user } = useAuth();
  const householdId = user?.householdId;
  const [result, setResult] = useState<Recommendation | null>(null);
  const [loaded, setLoaded] = useState(false);
  const [running, setRunning] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Paskutinis išsaugotas palyginimas (jei buvo).
  useEffect(() => {
    if (!householdId) return;
    let cancelled = false;
    recommendationsApi
      .list(householdId, contract.id)
      .then((list) => (list.length > 0 ? recommendationsApi.get(householdId, contract.id, list[0].id) : null))
      .then(
        (latest) => {
          if (cancelled) return;
          setResult(latest);
          setLoaded(true);
        },
        (e) => {
          if (cancelled) return;
          setError(errorMessage(e, "Nepavyko įkelti ankstesnio palyginimo."));
          setLoaded(true);
        },
      );
    return () => {
      cancelled = true;
    };
  }, [householdId, contract.id]);

  async function run(criteria: RecommendationCriteria) {
    if (!householdId) return;
    setRunning(true);
    setError(null);
    try {
      setResult(await recommendationsApi.create(householdId, contract.id, criteria));
    } catch (e) {
      setError(errorMessage(e, "Nepavyko palyginti pasiūlymų."));
    } finally {
      setRunning(false);
    }
  }

  if (!loaded) return <p className="text-muted-foreground">Kraunama…</p>;

  return (
    <>
      <CriteriaForm
        key={result?.id ?? "new"}
        contract={contract}
        initial={result?.criteria}
        running={running}
        onSubmit={(c) => void run(c)}
      />
      {error && <Alert variant="destructive">{error}</Alert>}
      {result ? (
        <Results result={result} />
      ) : (
        <p className="text-sm text-muted-foreground">
          Nurodykite poreikius ir spauskite „Palyginti“ – apskaičiuosime, kiek kainuotų kiekvienas tinkamas pasiūlymas
          per 12 mėnesių.
        </p>
      )}
    </>
  );
}

function Results({ result }: { result: Recommendation }) {
  const best = result.offers[0];
  const saves = result.bestSavings !== null && result.bestSavings > 0;

  return (
    <div className="grid gap-6">
      <div className="grid gap-4 sm:grid-cols-3">
        <Tile
          label={`Dabartinė sutartis per ${result.months} mėn.`}
          value={formatMoney(result.currentCost)}
          hint={`Nuo ${result.periodStart.slice(0, 7)}`}
        />
        <Tile
          label="Pigiausias tinkamas pasiūlymas"
          value={best ? formatMoney(best.cost.total) : "—"}
          hint={best ? `${best.providerName} – ${best.planName}` : "Tinkamų pasiūlymų nerasta"}
        />
        <Tile
          label="Galimas sutaupymas"
          value={saves ? formatMoney(result.bestSavings!) : "—"}
          hint={
            saves
              ? `${best.savingsPercent.toLocaleString("lt-LT")} % per ${result.months} mėn.`
              : best
                ? "Jūsų dabartinė sutartis pigesnė"
                : undefined
          }
          tone={saves ? "good" : undefined}
        />
      </div>

      <div className="grid gap-3">
        <div className="flex flex-wrap items-baseline justify-between gap-2">
          <h2 className="text-lg font-semibold">Pasiūlymai ({result.offers.length})</h2>
          <span className="text-xs text-muted-foreground">Apskaičiuota {formatDateTime(result.createdAt)}</span>
        </div>
        {result.offers.length === 0 ? (
          <Alert>Pagal nurodytus kriterijus tinkamų pasiūlymų nėra. Pabandykite sušvelninti reikalavimus.</Alert>
        ) : (
          result.offers.map((offer, i) => (
            <OfferCard
              key={offer.planId}
              offer={offer}
              category={result.category}
              current={result.current}
              rank={i + 1}
            />
          ))
        )}
      </div>

      <ExcludedOffers excluded={result.excluded} />
      <Assumptions assumptions={result.assumptions} />
    </div>
  );
}

function Tile({ label, value, hint, tone }: { label: string; value: string; hint?: string; tone?: "good" }) {
  return (
    <Card className="gap-1 py-4">
      <CardContent className="grid gap-1">
        <span className="text-sm text-muted-foreground">{label}</span>
        <span
          className={`text-2xl font-semibold tabular-nums ${tone === "good" ? "text-emerald-700 dark:text-emerald-400" : ""}`}
        >
          {value}
        </span>
        {hint && <span className="text-xs text-muted-foreground">{hint}</span>}
      </CardContent>
    </Card>
  );
}
