"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

import { cn } from "@/lib/utils";

const ITEMS = [
  { href: "/admin", label: "Apžvalga", exact: true },
  { href: "/admin/clients", label: "Klientai", exact: false },
  { href: "/admin/recommendations", label: "Rekomendacijos", exact: false },
  { href: "/admin/switch-requests", label: "Keitimo užklausos", exact: false },
  { href: "/admin/offers", label: "Pasiūlymai", exact: false },
  { href: "/admin/providers", label: "Teikėjai", exact: false },
  { href: "/admin/price-sources", label: "Kainų šaltiniai", exact: false },
  { href: "/admin/billing", label: "Sąskaitos", exact: false },
  { href: "/admin/analytics", label: "Analitika", exact: false },
  { href: "/admin/users", label: "Vartotojai", exact: false },
] as const;

export function AdminNav() {
  const pathname = usePathname();
  return (
    <nav className="flex gap-1 overflow-x-auto border-b text-sm" aria-label="Administravimas">
      {ITEMS.map((item) => {
        const active = item.exact ? pathname === item.href : pathname.startsWith(item.href);
        return (
          <Link
            key={item.href}
            href={item.href}
            aria-current={active ? "page" : undefined}
            className={cn(
              "-mb-px border-b-2 px-3 py-2 whitespace-nowrap text-muted-foreground transition-colors hover:text-foreground",
              active ? "border-foreground text-foreground" : "border-transparent",
            )}
          >
            {item.label}
          </Link>
        );
      })}
    </nav>
  );
}
