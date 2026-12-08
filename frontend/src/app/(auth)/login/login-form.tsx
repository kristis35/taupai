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
import { errorMessage } from "@/lib/errors";

export function LoginForm() {
  const { login } = useAuth();
  const searchParams = useSearchParams();
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const passwordReset = searchParams.get("reset") === "1";
  const next = searchParams.get("next");

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setError(null);
    setPending(true);
    try {
      // Sėkmės atveju GuestOnly nukreipia į ?next= arba į pradžią.
      await login({ email: String(form.get("email")), password: String(form.get("password")) });
    } catch (e) {
      setError(errorMessage(e, "Nepavyko prisijungti."));
    } finally {
      // Next.js gali išlaikyti paslėpto puslapio būseną (grįžus po atsijungimo), todėl visada atstatome.
      setPending(false);
    }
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
            {passwordReset && <Alert variant="success">Slaptažodis pakeistas. Prisijunkite su nauju slaptažodžiu.</Alert>}
            {error && <Alert variant="destructive">{error}</Alert>}
            <FormField label="El. paštas" name="email" type="email" autoComplete="email" required autoFocus />
            <FormField
              label="Slaptažodis"
              name="password"
              type="password"
              autoComplete="current-password"
              required
              labelAside={
                <Link href="/forgot-password" className="text-sm text-muted-foreground underline-offset-4 hover:underline">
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
