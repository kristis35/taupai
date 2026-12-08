"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { authApi } from "@/lib/api";
import { errorMessage, PASSWORD_MIN_LENGTH } from "@/lib/errors";

/** Pasiekiamas per laiško nuorodą `/reset-password?token=...`. */
export function ResetPasswordForm() {
  const token = useSearchParams().get("token");
  const router = useRouter();
  const { status, logout } = useAuth();
  const [error, setError] = useState<string | null>(null);
  const [mismatch, setMismatch] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!token) return;
    const form = new FormData(event.currentTarget);
    const newPassword = String(form.get("password"));
    setError(null);
    setMismatch(null);
    if (newPassword !== form.get("confirmPassword")) {
      setMismatch("Slaptažodžiai nesutampa.");
      return;
    }

    setPending(true);
    try {
      await authApi.resetPassword({ token, newPassword });
      // Backend'as atjungia visas sesijas, todėl ir čia baigiame esamą (jei buvo).
      if (status === "authenticated") await logout();
      router.replace("/login?reset=1");
    } catch (e) {
      setError(errorMessage(e, "Nepavyko pakeisti slaptažodžio."));
    } finally {
      setPending(false);
    }
  }

  if (!token) {
    return (
      <Card>
        <CardHeader>
          <CardTitle className="text-2xl">Netinkama nuoroda</CardTitle>
          <CardDescription>Atkūrimo nuorodoje nėra žetono. Paprašykite naujos nuorodos.</CardDescription>
        </CardHeader>
        <CardContent>
          <Button asChild className="w-full">
            <Link href="/forgot-password">Gauti naują nuorodą</Link>
          </Button>
        </CardContent>
      </Card>
    );
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle className="text-2xl">Naujas slaptažodis</CardTitle>
        <CardDescription>Pakeitus slaptažodį būsite atjungti visuose įrenginiuose.</CardDescription>
      </CardHeader>
      <form onSubmit={onSubmit}>
        <CardContent className="grid gap-4">
          {error && (
            <Alert variant="destructive">
              {error}{" "}
              <Link href="/forgot-password" className="font-medium underline underline-offset-4">
                Gauti naują nuorodą
              </Link>
            </Alert>
          )}
          <FormField
            label="Naujas slaptažodis"
            name="password"
            type="password"
            autoComplete="new-password"
            required
            minLength={PASSWORD_MIN_LENGTH}
            maxLength={128}
            hint={`Bent ${PASSWORD_MIN_LENGTH} simboliai.`}
            autoFocus
          />
          <FormField
            label="Pakartokite slaptažodį"
            name="confirmPassword"
            type="password"
            autoComplete="new-password"
            required
            minLength={PASSWORD_MIN_LENGTH}
            error={mismatch}
          />
        </CardContent>
        <CardFooter className="mt-6">
          <Button type="submit" className="w-full" disabled={pending}>
            {pending ? "Saugoma…" : "Išsaugoti slaptažodį"}
          </Button>
        </CardFooter>
      </form>
    </Card>
  );
}
