"use client";

import { useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { authApi } from "@/lib/api";
import { errorMessage, PASSWORD_MIN_LENGTH } from "@/lib/errors";

export function PasswordForm() {
  const { setUser } = useAuth();
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);
  const [mismatch, setMismatch] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const formElement = event.currentTarget;
    const form = new FormData(formElement);
    const newPassword = String(form.get("newPassword"));
    setMessage(null);
    setMismatch(null);
    if (newPassword !== form.get("confirmPassword")) {
      setMismatch("Slaptažodžiai nesutampa.");
      return;
    }

    setPending(true);
    try {
      setUser(await authApi.changePassword({ currentPassword: String(form.get("currentPassword")), newPassword }));
      formElement.reset();
      setMessage({ ok: true, text: "Slaptažodis pakeistas. Kituose įrenginiuose teks prisijungti iš naujo." });
    } catch (e) {
      setMessage({ ok: false, text: errorMessage(e, "Nepavyko pakeisti slaptažodžio.") });
    } finally {
      setPending(false);
    }
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Slaptažodis</CardTitle>
        <CardDescription>Pakeitus slaptažodį būsite atjungti visuose kituose įrenginiuose.</CardDescription>
      </CardHeader>
      <form onSubmit={onSubmit}>
        <CardContent className="grid gap-4 sm:grid-cols-3">
          {message && (
            <Alert variant={message.ok ? "success" : "destructive"} className="sm:col-span-3">
              {message.text}
            </Alert>
          )}
          <FormField
            label="Dabartinis slaptažodis"
            name="currentPassword"
            type="password"
            autoComplete="current-password"
            required
          />
          <FormField
            label="Naujas slaptažodis"
            name="newPassword"
            type="password"
            autoComplete="new-password"
            required
            minLength={PASSWORD_MIN_LENGTH}
            maxLength={128}
            hint={`Bent ${PASSWORD_MIN_LENGTH} simboliai.`}
          />
          <FormField
            label="Pakartokite naują"
            name="confirmPassword"
            type="password"
            autoComplete="new-password"
            required
            minLength={PASSWORD_MIN_LENGTH}
            error={mismatch}
          />
        </CardContent>
        <CardFooter className="mt-6 justify-end">
          <Button type="submit" disabled={pending}>
            {pending ? "Keičiama…" : "Pakeisti slaptažodį"}
          </Button>
        </CardFooter>
      </form>
    </Card>
  );
}
