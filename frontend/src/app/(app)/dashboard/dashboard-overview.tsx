"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { householdsApi, type Household } from "@/lib/api";
import { errorMessage } from "@/lib/errors";

export function DashboardOverview() {
  const { user } = useAuth();
  const [household, setHousehold] = useState<Household | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    householdsApi.mine().then(setHousehold, (e) => setError(errorMessage(e)));
  }, []);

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
    </div>
  );
}
