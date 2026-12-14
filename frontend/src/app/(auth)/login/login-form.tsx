"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { GuestOnly } from "@/components/auth/route-guards";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { ApiError } from "@/lib/api";
import { errorMessage } from "@/lib/errors";

export function LoginForm() {
  const { login, verifyMfa } = useAuth();
  const searchParams = useSearchParams();
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  /** Slaptažodis teisingas, laukiama kodo iš autentifikavimo programėlės. */
  const [mfaStep, setMfaStep] = useState(false);
  const passwordReset = searchParams.get("reset") === "1";
  const accountDeleted = searchParams.get("deleted") === "1";
  const next = searchParams.get("next");

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setError(null);
    setPending(true);
    try {
      // Sėkmės atveju GuestOnly nukreipia į ?next= arba į pradžią.
      const result = await login({ email: String(form.get("email")), password: String(form.get("password")) });
      if (result === "mfa") setMfaStep(true);
    } catch (e) {
      setError(errorMessage(e, "Nepavyko prisijungti."));
    } finally {
      // Next.js gali išlaikyti paslėpto puslapio būseną (grįžus po atsijungimo), todėl visada atstatome.
      setPending(false);
    }
  }

  async function onSubmitCode(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setError(null);
    setPending(true);
    try {
      await verifyMfa(String(form.get("code")).trim());
      setMfaStep(false); // Next.js gali išlaikyti puslapio būseną, kad po atsijungimo vėl rodytų slaptažodžio formą
    } catch (e) {
      if (e instanceof ApiError && e.status === 401) setMfaStep(false); // iššūkis pasibaigė – iš naujo
      setError(errorMessage(e, "Nepavyko patvirtinti kodo."));
    } finally {
      setPending(false);
    }
  }

  if (mfaStep) {
    return (
      <GuestOnly>
        <Card>
          <CardHeader>
            <CardTitle className="text-2xl">Patvirtinimo kodas</CardTitle>
            <CardDescription>
              Įveskite 6 skaitmenų kodą iš autentifikavimo programėlės. Jei telefono neturite, įveskite vieną iš
              atsarginių kodų.
            </CardDescription>
          </CardHeader>
          <form onSubmit={onSubmitCode}>
            <CardContent className="grid gap-4">
              {error && <Alert variant="destructive">{error}</Alert>}
              <FormField
                label="Kodas"
                name="code"
                inputMode="text"
                autoComplete="one-time-code"
                required
                minLength={6}
                maxLength={32}
                autoFocus
                placeholder="123456"
              />
            </CardContent>
            <CardFooter className="mt-6 flex-col gap-4">
              <Button type="submit" className="w-full" disabled={pending}>
                {pending ? "Tikrinama…" : "Patvirtinti"}
              </Button>
              <Button
                type="button"
                variant="ghost"
                className="w-full"
                onClick={() => {
                  setMfaStep(false);
                  setError(null);
                }}
              >
                Atgal
              </Button>
            </CardFooter>
          </form>
        </Card>
      </GuestOnly>
    );
  }

  return (
    <GuestOnly>
      <Card>
        <CardHeader>
          <CardTitle className="text-2xl">Prisijungimas</CardTitle>
          <CardDescription>Prisijunkite prie savo namų ūkio paskyros.</CardDescription>
        </CardHeader>
        <form onSubmit={onSubmit}>
          <CardContent className="grid gap-4">
            {passwordReset && (
              <Alert variant="success">Slaptažodis pakeistas. Prisijunkite su nauju slaptažodžiu.</Alert>
            )}
            {accountDeleted && <Alert variant="success">Paskyra ir jos duomenys ištrinti.</Alert>}
            {error && <Alert variant="destructive">{error}</Alert>}
            <FormField label="El. paštas" name="email" type="email" autoComplete="email" required autoFocus />
            <FormField
              label="Slaptažodis"
              name="password"
              type="password"
              autoComplete="current-password"
              required
              labelAside={
                <Link
                  href="/forgot-password"
                  className="text-sm text-muted-foreground underline-offset-4 hover:underline"
                >
                  Pamiršote slaptažodį?
                </Link>
              }
            />
          </CardContent>
          <CardFooter className="mt-6 flex-col gap-4">
            <Button type="submit" className="w-full" disabled={pending}>
              {pending ? "Jungiamasi…" : "Prisijungti"}
            </Button>
            <p className="text-sm text-muted-foreground">
              Neturite paskyros?{" "}
              <Link
                href={next ? `/register?next=${encodeURIComponent(next)}` : "/register"}
                className="font-medium text-foreground underline-offset-4 hover:underline"
              >
                Registruokitės
              </Link>
            </p>
          </CardFooter>
        </form>
      </Card>
    </GuestOnly>
  );
}
