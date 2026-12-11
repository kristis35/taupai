"use client";

import Link from "next/link";
import { ShieldAlert } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { Button } from "@/components/ui/button";

/**
 * Administravimas – tik su MFA patvirtinta sesija (backend'as tai užtikrina „Admin“ politika). Jei MFA neįjungtas
 * arba sesija be jo, rodomas paaiškinimas vietoje puslapių, kurie vis tiek gautų 403.
 */
export function MfaGate({ children }: { children: React.ReactNode }) {
  const { user, logout } = useAuth();
  if (!user?.mfaRequired) return <>{children}</>;

  return (
    <div className="mx-auto flex max-w-md flex-col items-center gap-4 py-16 text-center">
      <ShieldAlert className="size-10 text-muted-foreground" />
      <h1 className="text-2xl font-semibold">Reikia dviejų veiksnių autentifikacijos</h1>
      {user.mfaEnabled ? (
        <>
          <p className="text-muted-foreground">
            Ši sesija pradėta be patvirtinimo kodo. Prisijunkite iš naujo ir įveskite kodą iš programėlės.
          </p>
          <Button onClick={() => void logout()}>Prisijungti iš naujo</Button>
        </>
      ) : (
        <>
          <p className="text-muted-foreground">
            Administratoriai prie klientų duomenų prieina tik su dviejų veiksnių autentifikacija. Įjunkite ją nustatymuose.
          </p>
          <Button asChild>
            <Link href="/settings#mfa">Įjungti nustatymuose</Link>
          </Button>
        </>
      )}
    </div>
  );
}
