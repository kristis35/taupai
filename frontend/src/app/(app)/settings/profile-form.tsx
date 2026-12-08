"use client";

import { useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { authApi } from "@/lib/api";
import { errorMessage } from "@/lib/errors";

const ROLE_LABELS = { Customer: "Klientas", Admin: "Administratorius" } as const;

export function ProfileForm() {
  const { user, setUser } = useAuth();
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);
  const [pending, setPending] = useState(false);

  if (!user) return null;

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    setMessage(null);
    setPending(true);
    try {
      const updated = await authApi.updateProfile({
        fullName: String(form.get("fullName")).trim(),
        email: String(form.get("email")).trim(),
      });
      setUser(updated);
      setMessage({ ok: true, text: "Profilis išsaugotas." });
    } catch (e) {
      setMessage({ ok: false, text: errorMessage(e, "Nepavyko išsaugoti profilio.") });
    } finally {
      setPending(false);
    }
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Profilis</CardTitle>
        <CardDescription>
          Paskyros tipas: {ROLE_LABELS[user.role]} · narys nuo {new Date(user.createdAt).toLocaleDateString("lt-LT")}
        </CardDescription>
      </CardHeader>
      {/* key – formos laukai persikrauna, kai pasikeičia vartotojo duomenys */}
      <form key={`${user.email}|${user.fullName}`} onSubmit={onSubmit}>
        <CardContent className="grid gap-4 sm:grid-cols-2">
          {message && (
            <Alert variant={message.ok ? "success" : "destructive"} className="sm:col-span-2">
              {message.text}
            </Alert>
          )}
          <FormField
            label="Vardas ir pavardė"
            name="fullName"
            autoComplete="name"
            defaultValue={user.fullName}
            required
            maxLength={200}
          />
          <FormField
            label="El. paštas"
            name="email"
            type="email"
            autoComplete="email"
            defaultValue={user.email}
            required
            maxLength={320}
          />
        </CardContent>
        <CardFooter className="mt-6 justify-end">
          <Button type="submit" disabled={pending}>
            {pending ? "Saugoma…" : "Išsaugoti"}
          </Button>
        </CardFooter>
      </form>
    </Card>
  );
}
