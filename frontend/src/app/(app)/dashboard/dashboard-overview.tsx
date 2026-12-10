"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { ExpenseSummaryCard } from "@/components/dashboard/expense-summary";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { contractsApi, documentsApi, householdsApi, type ExpenseSummary, type Household } from "@/lib/api";
import { formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

export function DashboardOverview() {
  const { user } = useAuth();
  const [household, setHousehold] = useState<Household | null>(null);
  const [summary, setSummary] = useState<ExpenseSummary | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [toReview, setToReview] = useState(0);
  const householdId = user?.householdId;

  useEffect(() => {
    householdsApi.mine().then(setHousehold, (e) => setError(errorMessage(e)));
  }, []);

  useEffect(() => {
    if (!householdId) return;
    contractsApi.summary(householdId).then(setSummary, (e) => setError(errorMessage(e)));
    // AI ištraukti, bet dar nepatikrinti dokumentų duomenys (klaida čia nesvarbi – tiesiog nerodome).
    documentsApi.extractions(householdId).then(
      (jobs) => setToReview(jobs.filter((j) => j.needsReview).length),
      () => setToReview(0),
    );
  }, [householdId]);

  const contractCount = summary?.contractCount ?? 0;
  const expiringSoon = summary?.expiringSoonCount ?? 0;

  const incomplete = household && (!household.city || !household.residentCount);

  return (
    <div className="grid gap-6">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">Sveiki, {user?.fullName.split(" ")[0]}!</h1>
        <p className="text-muted-foreground">Čia matysite savo namų ūkio sutartis ir rastus sutaupymus.</p>
      </div>
      {error && <Alert variant="destructive">{error}</Alert>}
      {toReview > 0 && (
        <Alert className="flex flex-wrap items-center justify-between gap-2">
          <span>AI ištraukė duomenis iš dokumentų, kurie laukia jūsų patikros: {toReview}.</span>
          <Link href="/documents" className="font-medium underline">
            Tikrinti
          </Link>
        </Alert>
      )}
      <Card>
        <CardHeader>
          <CardTitle>{household?.name ?? "Namų ūkis"}</CardTitle>
          <CardDescription>
            {household
              ? [household.city, household.residentCount && `${household.residentCount} gyv.`].filter(Boolean).join(" · ") ||
                "Vietovė ir gyventojų skaičius nenurodyti"
              : "Kraunama…"}
          </CardDescription>
        </CardHeader>
        {incomplete && (
          <CardContent className="flex flex-wrap items-center justify-between gap-4">
            <p className="text-sm text-muted-foreground">
              Užpildykite namų ūkio duomenis – pagal juos parinksime tinkamiausius pasiūlymus.
            </p>
            <Button asChild variant="outline" size="sm">
              <Link href="/settings#household">Papildyti</Link>
            </Button>
          </CardContent>
        )}
      </Card>
      <Card>
        <CardHeader>
          <CardTitle>Sutartys</CardTitle>
          <CardDescription>
            {summary === null
              ? "Kraunama…"
              : contractCount === 0
                ? "Dar nepridėjote nė vienos sutarties."
                : `${contractCount} sut. · ${formatMoney(summary.monthlyTotal)} per mėn.`}
          </CardDescription>
        </CardHeader>
        <CardContent className="flex flex-wrap items-center justify-between gap-4">
          <p className="text-sm text-muted-foreground">
            {expiringSoon > 0
              ? `${expiringSoon} sut. netrukus baigiasi – laikas palyginti pasiūlymus.`
              : "Pridėkite visas sutartis – stebėsime jų pabaigą ir ieškosime pigesnių pasiūlymų."}
          </p>
          <Button asChild variant="outline" size="sm">
            <Link href={contractCount ? "/contracts" : "/contracts/new"}>
              {contractCount ? "Peržiūrėti sutartis" : "Pridėti sutartį"}
            </Link>
          </Button>
        </CardContent>
      </Card>
      {summary && summary.contractCount > 0 && <ExpenseSummaryCard summary={summary} />}
    </div>
  );
}
