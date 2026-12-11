"use client";

import Link from "next/link";
import { useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { GuestOnly } from "@/components/auth/route-guards";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { errorMessage, PASSWORD_MIN_LENGTH } from "@/lib/errors";

export function RegisterForm() {
  const { register } = useAuth();
  const [error, setError] = useState<string | null>(null);
  const [passwordError, setPasswordError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const password = String(form.get("password"));
    setError(null);
    setPasswordError(null);

    if (password !== form.get("confirmPassword")) {
      setPasswordError("Slaptažodžiai nesutampa.");
      return;
    }

    setPending(true);
    try {
      const householdName = String(form.get("householdName") ?? "").trim();
      await register({
        email: String(form.get("email")),
        password,
        fullName: String(form.get("fullName")).trim(),
        householdName: householdName || undefined,
        acceptTerms: form.get("acceptTerms") === "on",
      });
    } catch (e) {
      setError(errorMessage(e, "Nepavyko užsiregistruoti."));
    } finally {
      // Next.js gali išlaikyti paslėpto puslapio būseną (grįžus po atsijungimo), todėl visada atstatome.
      setPending(false);
    }
  }

  return (
    <GuestOnly>
      <Card>
        <CardHeader>
          <CardTitle className="text-2xl">Registracija</CardTitle>
          <CardDescription>Sukurkite paskyrą ir leiskite mums mažinti jūsų sąskaitas.</CardDescription>
        </CardHeader>
        <form onSubmit={onSubmit}>
          <CardContent className="grid gap-4">
            {error && <Alert variant="destructive">{error}</Alert>}
            <FormField label="Vardas ir pavardė" name="fullName" autoComplete="name" required maxLength={200} autoFocus />
            <FormField label="El. paštas" name="email" type="email" autoComplete="email" required maxLength={320} />
            <FormField
              label="Namų ūkio pavadinimas"
              name="householdName"
              maxLength={200}
              placeholder="pvz. Petraičių šeima"
              hint="Neprivaloma – vėliau galėsite pakeisti nustatymuose."
            />
            <FormField
              label="Slaptažodis"
              name="password"
              type="password"
              autoComplete="new-password"
              required
              minLength={PASSWORD_MIN_LENGTH}
              maxLength={128}
              hint={`Bent ${PASSWORD_MIN_LENGTH} simboliai.`}
            />
            <FormField
              label="Pakartokite slaptažodį"
              name="confirmPassword"
              type="password"
              autoComplete="new-password"
              required
              minLength={PASSWORD_MIN_LENGTH}
              error={passwordError}
            />
            <label className="flex items-start gap-2 text-sm">
              <input type="checkbox" name="acceptTerms" required className="mt-0.5 size-4 accent-primary" />
              <span>
                Sutinku su{" "}
                <Link href="/salygos" target="_blank" className="font-medium underline underline-offset-4">
                  paslaugų sąlygomis
                </Link>{" "}
                ir susipažinau su{" "}
                <Link href="/privatumo-politika" target="_blank" className="font-medium underline underline-offset-4">
                  privatumo politika
                </Link>
                .
              </span>
            </label>
          </CardContent>
          <CardFooter className="mt-6 flex-col gap-4">
            <Button type="submit" className="w-full" disabled={pending}>
              {pending ? "Kuriama paskyra…" : "Registruotis"}
            </Button>
            <p className="text-sm text-muted-foreground">
              Jau turite paskyrą?{" "}
              <Link href="/login" className="font-medium text-foreground underline-offset-4 hover:underline">
                Prisijunkite
              </Link>
            </p>
          </CardFooter>
        </form>
      </Card>
    </GuestOnly>
  );
}
