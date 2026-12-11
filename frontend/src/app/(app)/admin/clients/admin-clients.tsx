"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { Search } from "lucide-react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { adminApi, type AdminHouseholdListItem } from "@/lib/api";
import { formatDateTime, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

const PAGE_SIZE = 50;

export function AdminClients() {
  const [search, setSearch] = useState("");
  const [query, setQuery] = useState("");
  const [items, setItems] = useState<AdminHouseholdListItem[]>([]);
  const [total, setTotal] = useState(0);
  const [loadedQuery, setLoadedQuery] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const loading = loadedQuery !== query;

  useEffect(() => {
    let cancelled = false;
    adminApi.households({ search: query || undefined, take: PAGE_SIZE }).then(
      (result) => {
        if (cancelled) return;
        setItems(result.items);
        setTotal(result.total);
        setError(null);
        setLoadedQuery(query);
      },
      (e) => {
        if (cancelled) return;
        setError(errorMessage(e, "Nepavyko įkelti klientų."));
        setLoadedQuery(query);
      },
    );
    return () => {
      cancelled = true;
    };
  }, [query]);

  return (
    <Card>
      <CardHeader>
        <CardTitle>Klientai</CardTitle>
        <CardDescription>
          Namų ūkiai su sutartimis ir dokumentais. Kliento duomenų peržiūra registruojama žurnale.
          {!loading && ` Rasta: ${total}${total > items.length ? ` (rodoma ${items.length})` : ""}.`}
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-4">
        <form
          className="flex gap-2"
          role="search"
          onSubmit={(e) => {
            e.preventDefault();
            setQuery(search.trim());
          }}
        >
          <Input
            type="search"
            placeholder="Ieškoti pagal pavadinimą, miestą, vardą ar el. paštą"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            aria-label="Paieška"
          />
          <Button type="submit" variant="outline">
            <Search />
            Ieškoti
          </Button>
        </form>
        {error && <Alert variant="destructive">{error}</Alert>}
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead className="text-left text-muted-foreground">
              <tr className="border-b">
                <th className="py-2 pr-4 font-medium">Namų ūkis</th>
                <th className="py-2 pr-4 font-medium">Savininkas</th>
                <th className="py-2 pr-4 text-right font-medium">Sutartys</th>
                <th className="py-2 pr-4 text-right font-medium">Per mėn.</th>
                <th className="py-2 pr-4 text-right font-medium">Dokumentai</th>
                <th className="py-2 pr-4 text-right font-medium">Atviros užklausos</th>
                <th className="py-2 font-medium">Užsiregistravo</th>
              </tr>
            </thead>
            <tbody className="divide-y">
              {items.map((h) => (
                <tr key={h.id}>
                  <td className="py-2 pr-4">
                    <Link href={`/admin/clients/${h.id}`} className="font-medium hover:underline">
                      {h.name}
                    </Link>
                    <div className="text-muted-foreground">
                      {h.city ?? "Miestas nenurodytas"} · {h.memberCount} {h.memberCount === 1 ? "narys" : "nariai"}
                    </div>
                  </td>
                  <td className="py-2 pr-4">
                    <div>{h.ownerName ?? "—"}</div>
                    <div className="text-muted-foreground">{h.ownerEmail}</div>
                  </td>
                  <td className="py-2 pr-4 text-right tabular-nums">{h.contractCount}</td>
                  <td className="py-2 pr-4 text-right tabular-nums">{formatMoney(h.monthlySpend)}</td>
                  <td className="py-2 pr-4 text-right tabular-nums">{h.documentCount}</td>
                  <td className="py-2 pr-4 text-right tabular-nums">{h.openSwitchRequests}</td>
                  <td className="py-2 whitespace-nowrap">{formatDateTime(h.createdAt)}</td>
                </tr>
              ))}
              {!loading && items.length === 0 && (
                <tr>
                  <td colSpan={7} className="py-6 text-center text-muted-foreground">
                    Klientų nerasta.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </CardContent>
    </Card>
  );
}
