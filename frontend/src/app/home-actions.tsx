"use client";

import Link from "next/link";

import { useAuth } from "@/components/auth/auth-provider";
import { Button } from "@/components/ui/button";

export function HomeActions() {
  const { status } = useAuth();

  if (status === "authenticated") {
    return (
      <Button size="lg" asChild>
        <Link href="/dashboard">Eiti į paskyrą</Link>
      </Button>
    );
  }

  return (
    <div className="flex flex-wrap justify-center gap-3">
      <Button size="lg" asChild>
        <Link href="/register">Sutvarkyk už mane</Link>
      </Button>
      <Button size="lg" variant="outline" asChild>
        <Link href="/login">Prisijungti</Link>
      </Button>
    </div>
  );
}
