"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { contractsApi, householdsApi, type Contract, type Household } from "@/lib/api";
import { formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

export function DashboardOverview() {
  const { user } = useAuth();
  const [household, setHousehold] = useState<Household | null>(null);
  const [contracts, setContracts] = useState<Contract[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const householdId = user?.householdId;

  useEffect(() => {
    householdsApi.mine().then(setHousehold, (e) => setError(errorMessage(e)));
  }, []);

  useEffect(() => {
    if (!householdId) return;
    contractsApi.list(householdId).then(setContracts, (e) => setError(errorMessage(e)));
  }, [householdId]);

  const monthlyTotal = contracts?.reduce((sum, c) => sum + c.monthlyCost, 0) ?? 0;
  const expiringSoon = contracts?.filter((c) => c.status === "ExpiringSoon").length ?? 0;

  const incomplete = household && (!household.city || !household.residentCount);

  return (
    <div className="grid gap-6">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">Sveiki, {user?.fullName.split(" ")[0]}!</h1>
        <p className="text-muted-foreground">Čia matysite savo namų ūkio sutartis ir rastus sutaupymus.</p>
      </div>
      {error && <Alert variant="destructive">{error}</Alert>}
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
            {contracts === null
              ? "Kraunama…"
              : contracts.length === 0
                ? "Dar nepridėjote nė vienos sutarties."
                : `${contracts.length} sut. · ${formatMoney(monthlyTotal)} per mėn. · ${formatMoney(monthlyTotal * 12)} per metus`}
          </CardDescription>
        </CardHeader>
        <CardContent className="flex flex-wrap items-center justify-between gap-4">
          <p className="text-sm text-muted-foreground">
            {expiringSoon > 0
              ? `${expiringSoon} sut. netrukus baigiasi – laikas palyginti pasiūlymus.`
              : "Pridėkite visas sutartis – stebėsime jų pabaigą ir ieškosime pigesnių pasiūlymų."}
          </p>
          <Button asChild variant="outline" size="sm">
            <Link href={contracts?.length ? "/contracts" : "/contracts/new"}>
              {contracts?.length ? "Peržiūrėti sutartis" : "Pridėti sutartį"}
            </Link>
          </Button>
        </CardContent>
      </Card>
    </div>
  );
}
