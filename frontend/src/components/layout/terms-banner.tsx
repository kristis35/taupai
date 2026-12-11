"use client";

import Link from "next/link";
import { useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { Button } from "@/components/ui/button";
import { accountApi } from "@/lib/api";
import { errorMessage } from "@/lib/errors";

/** Pasikeitus sąlygų ar privatumo politikos versijai – prašymas sutikti su nauja. */
export function TermsBanner() {
  const { user, setUser } = useAuth();
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  if (!user || user.termsAccepted) return null;

  async function accept() {
    setPending(true);
    setError(null);
    try {
      const updated = await accountApi.acceptTerms();
      setUser({ ...updated, mfaAuthenticated: user!.mfaAuthenticated, mfaRequired: user!.mfaRequired });
    } catch (e) {
      setError(errorMessage(e));
    } finally {
      setPending(false);
    }
  }

  return (
    <div role="region" aria-label="Sąlygų atnaujinimas" className="border-b bg-amber-500/10">
      <div className="mx-auto flex w-full max-w-5xl flex-wrap items-center gap-3 px-4 py-3 text-sm">
        <p className="flex-1">
          Atnaujinome{" "}
          <Link href="/salygos" target="_blank" className="underline underline-offset-4">
            paslaugų sąlygas
          </Link>{" "}
          ir{" "}
          <Link href="/privatumo-politika" target="_blank" className="underline underline-offset-4">
            privatumo politiką
          </Link>
          . Susipažinkite ir patvirtinkite, kad sutinkate.
          {error && <span className="ml-2 text-destructive">{error}</span>}
        </p>
        <Button size="sm" onClick={() => void accept()} disabled={pending}>
          Sutinku
        </Button>
      </div>
    </div>
  );
}
