"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { LogOut } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";
import { LegalFooter } from "./legal-footer";
import { TermsBanner } from "./terms-banner";

const NAV = [
  { href: "/dashboard", label: "Apžvalga" },
  { href: "/contracts", label: "Sutartys" },
  { href: "/documents", label: "Dokumentai" },
  { href: "/switch-requests", label: "Keitimai" },
  { href: "/settings", label: "Nustatymai" },
] as const;

export function AppShell({ children }: { children: React.ReactNode }) {
  const { user, isAdmin, logout } = useAuth();
  const pathname = usePathname();
  const items = isAdmin ? [...NAV, { href: "/admin", label: "Administravimas" }] : NAV;

  return (
    <div className="flex flex-1 flex-col">
      <header className="border-b">
        <div className="mx-auto flex h-14 w-full max-w-5xl items-center gap-6 px-4">
          <Link href="/dashboard" className="font-semibold tracking-tight">
            SąskaitųAgentas.lt
          </Link>
          <nav className="flex items-center gap-1 text-sm">
            {items.map((item) => (
              <Link
                key={item.href}
                href={item.href}
                className={cn(
                  "rounded-md px-3 py-1.5 text-muted-foreground transition-colors hover:text-foreground",
                  pathname.startsWith(item.href) && "bg-muted text-foreground",
                )}
              >
                {item.label}
              </Link>
            ))}
          </nav>
          <div className="ml-auto flex items-center gap-3">
            <span className="hidden text-sm text-muted-foreground sm:inline">{user?.fullName}</span>
            <Button variant="ghost" size="sm" onClick={() => void logout()}>
              <LogOut />
              Atsijungti
            </Button>
          </div>
        </div>
      </header>
      <TermsBanner />
      <main className="mx-auto w-full max-w-5xl flex-1 px-4 py-8">{children}</main>
      <LegalFooter />
    </div>
  );
}
