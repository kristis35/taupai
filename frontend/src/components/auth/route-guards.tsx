"use client";

import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useEffect } from "react";
import { Loader2, ShieldAlert } from "lucide-react";

import { Button } from "@/components/ui/button";
import type { UserRole } from "@/lib/api";
import { DEFAULT_AFTER_LOGIN, loginUrl, safeNext } from "@/lib/auth/redirect";
import { useAuth } from "./auth-provider";

export function FullPageSpinner() {
  return (
    <div className="flex flex-1 items-center justify-center py-24" aria-busy="true">
      <Loader2 className="size-6 animate-spin text-muted-foreground" aria-label="Kraunama" />
    </div>
  );
}

/**
 * Apsaugo maršrutą: neprisijungęs vartotojas nukreipiamas į `/login?next=...`,
 * o neturintis reikiamo vaidmens (`role`) mato „Prieiga uždrausta“.
 *
 * Tai tik naudotojo patirčiai – tikroji apsauga yra backend'e (JWT + vaidmenų politikos).
 */
export function RequireAuth({ role, children }: { role?: UserRole; children: React.ReactNode }) {
  const { status, user, loggedOutByUser } = useAuth();
  const router = useRouter();
  const pathname = usePathname();

  useEffect(() => {
    if (status === "anonymous") router.replace(loggedOutByUser ? "/login" : loginUrl(pathname));
  }, [status, router, pathname, loggedOutByUser]);

  if (status !== "authenticated" || !user) return <FullPageSpinner />;
  if (role && user.role !== role) return <Forbidden />;
  return <>{children}</>;
}

/** Prisijungimo / registracijos puslapiams: prisijungęs vartotojas nukreipiamas toliau (`?next=` arba į pradžią). */
export function GuestOnly({ children }: { children: React.ReactNode }) {
  const { status } = useAuth();
  const router = useRouter();
  const searchParams = useSearchParams();
  const next = safeNext(searchParams.get("next"));

  useEffect(() => {
    if (status === "authenticated") router.replace(next);
  }, [status, router, next]);

  if (status !== "anonymous") return <FullPageSpinner />;
  return <>{children}</>;
}

function Forbidden() {
  return (
    <div className="mx-auto flex max-w-md flex-col items-center gap-4 py-24 text-center">
      <ShieldAlert className="size-10 text-muted-foreground" />
      <h1 className="text-2xl font-semibold">Prieiga uždrausta</h1>
      <p className="text-muted-foreground">Šis puslapis skirtas tik administratoriams.</p>
      <Button asChild variant="outline">
        <Link href={DEFAULT_AFTER_LOGIN}>Grįžti į pradžią</Link>
      </Button>
    </div>
  );
}
