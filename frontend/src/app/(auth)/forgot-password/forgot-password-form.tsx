"use client";

import Link from "next/link";
import { useState } from "react";

import { GuestOnly } from "@/components/auth/route-guards";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { authApi } from "@/lib/api";
import { errorMessage } from "@/lib/errors";

export function ForgotPasswordForm() {
  const [sentTo, setSentTo] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const email = String(new FormData(event.currentTarget).get("email")).trim();
    setError(null);
    setPending(true);
    try {
      await authApi.forgotPassword(email);
      setSentTo(email);
    } catch (e) {
      setError(errorMessage(e));
    } finally {
      setPending(false);
    }
  }

  return (
    <GuestOnly>
      <Card>
        <CardHeader>
          <CardTitle className="text-2xl">Pamiršote slaptažodį?</CardTitle>
          <CardDescription>Atsiųsime nuorodą, per kurią galėsite nustatyti naują slaptažodį.</CardDescription>
        </CardHeader>
        {sentTo ? (
          <CardContent className="grid gap-4">
            <Alert variant="success">
              Jei paskyra su adresu <strong>{sentTo}</strong> egzistuoja, netrukus gausite laišką su nuoroda. Nuoroda
              galioja 60 min.
            </Alert>
            <Button asChild variant="outline">
              <Link href="/login">Grįžti į prisijungimą</Link>
            </Button>
          </CardContent>
        ) : (
          <form onSubmit={onSubmit}>
            <CardContent className="grid gap-4">
              {error && <Alert variant="destructive">{error}</Alert>}
              <FormField label="El. paštas" name="email" type="email" autoComplete="email" required autoFocus />
            </CardContent>
            <CardFooter className="mt-6 flex-col gap-4">
              <Button type="submit" className="w-full" disabled={pending}>
                {pending ? "Siunčiama…" : "Siųsti nuorodą"}
              </Button>
              <Link href="/login" className="text-sm text-muted-foreground underline-offset-4 hover:underline">
                Grįžti į prisijungimą
              </Link>
            </CardFooter>
          </form>
        )}
      </Card>
    </GuestOnly>
  );
}
