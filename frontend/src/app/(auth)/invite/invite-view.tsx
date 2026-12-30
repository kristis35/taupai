"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useEffect, useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { membersApi, type InvitationLookup } from "@/lib/api";
import { loginUrl } from "@/lib/auth/redirect";
import { errorMessage, PASSWORD_MIN_LENGTH } from "@/lib/errors";
import { ROLE_HINTS, ROLE_LABELS } from "@/lib/next/format";

/** NEXT-02: kvietimo priėmimas – naujas vartotojas registruojasi, esamas prisijungęs priima. */
export function InviteView() {
  const token = useSearchParams().get("token") ?? "";
  const router = useRouter();
  const { status, user, register, setUser, logout } = useAuth();
  const [invitation, setInvitation] = useState<InvitationLookup | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  useEffect(() => {
    if (!token) return;
    membersApi.lookup(token).then(setInvitation, (e) => setError(errorMessage(e, "Kvietimas nerastas.")));
  }, [token]);

  async function accept() {
    setPending(true);
    setError(null);
    try {
      setUser(await membersApi.accept(token));
      router.replace("/dashboard");
    } catch (e) {
      setError(errorMessage(e, "Nepavyko priimti kvietimo."));
    } finally {
      setPending(false);
    }
  }

  async function onRegister(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!invitation) return;
    const form = new FormData(event.currentTarget);
    setPending(true);
    setError(null);
    try {
      await register({
        email: invitation.email,
        password: String(form.get("password")),
        fullName: String(form.get("fullName")).trim(),
        acceptTerms: form.get("acceptTerms") === "on",
        invitationToken: token,
      });
      router.replace("/dashboard");
    } catch (e) {
      setError(errorMessage(e, "Nepavyko užsiregistruoti."));
    } finally {
      setPending(false);
    }
  }

  const here = `/invite?token=${encodeURIComponent(token)}`;

  return (
    <Card>
      <CardHeader>
        <CardTitle className="text-2xl">Kvietimas</CardTitle>
        {invitation && (
          <CardDescription>
            {invitation.invitedByName} kviečia jus prisijungti prie namų ūkio „{invitation.householdName}“ kaip{" "}
            <strong>{ROLE_LABELS[invitation.role].toLowerCase()}</strong>. {ROLE_HINTS[invitation.role]}
          </CardDescription>
        )}
      </CardHeader>
      {(error || !token) && (
        <CardContent>
          <Alert variant="destructive">{error ?? "Nuorodoje nėra kvietimo kodo."}</Alert>
        </CardContent>
      )}
      {invitation && status === "authenticated" && user && (
        <>
          <CardContent className="grid gap-2 text-sm">
            {user.email === invitation.email ? (
              <p>
                Prisijungėte kaip {user.email}. Priėmus kvietimą matysite šio namų ūkio duomenis. Jei jūsų dabartinis
                namų ūkis tuščias, jis bus ištrintas.
              </p>
            ) : (
              <p>
                Kvietimas skirtas {invitation.email}, o jūs prisijungę kaip {user.email}. Atsijunkite ir prisijunkite
                tinkama paskyra.
              </p>
            )}
          </CardContent>
          <CardFooter className="justify-end gap-2">
            {user.email === invitation.email ? (
              <Button onClick={() => void accept()} disabled={pending}>
                {pending ? "Priimama…" : "Priimti kvietimą"}
              </Button>
            ) : (
              <Button variant="outline" onClick={() => void logout(here)}>
                Atsijungti
              </Button>
            )}
          </CardFooter>
        </>
      )}
      {invitation && status === "anonymous" && invitation.accountExists && (
        <CardFooter>
          <Button asChild className="w-full">
            <Link href={loginUrl(here)}>Prisijunkite ({invitation.email}) ir priimkite</Link>
          </Button>
        </CardFooter>
      )}
      {invitation && status === "anonymous" && !invitation.accountExists && (
        <form onSubmit={onRegister}>
          <CardContent className="grid gap-4">
            <FormField label="El. paštas" name="email" value={invitation.email} readOnly />
            <FormField
              label="Vardas ir pavardė"
              name="fullName"
              autoComplete="name"
              required
              maxLength={200}
              autoFocus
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
            <label className="flex items-start gap-2 text-sm">
              <input type="checkbox" name="acceptTerms" required className="mt-1" />
              <span>
                Sutinku su{" "}
                <Link href="/salygos" className="underline" target="_blank">
                  paslaugų sąlygomis
                </Link>{" "}
                ir susipažinau su{" "}
                <Link href="/privatumo-politika" className="underline" target="_blank">
                  privatumo politika
                </Link>
                .
              </span>
            </label>
          </CardContent>
          <CardFooter className="mt-6">
            <Button type="submit" className="w-full" disabled={pending}>
              {pending ? "Kuriama…" : "Sukurti paskyrą ir prisijungti"}
            </Button>
          </CardFooter>
        </form>
      )}
    </Card>
  );
}
