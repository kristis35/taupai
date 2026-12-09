"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { ChevronRight, FileText, Plus, Search } from "lucide-react";

import { ContractStatusBadge } from "@/components/contracts/status-badge";
import { useAuth } from "@/components/auth/auth-provider";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Select } from "@/components/ui/select";
import { contractsApi, type Contract, type ContractCategory } from "@/lib/api";
import { CATEGORIES, CATEGORY_LABELS, describeEnd, formatDate, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

const SEARCH_DELAY_MS = 300;

export function ContractList() {
  const { user } = useAuth();
  const router = useRouter();
  const householdId = user?.householdId;
  const [category, setCategory] = useState<ContractCategory | "">("");
  const [searchInput, setSearchInput] = useState("");
  const [search, setSearch] = useState("");
  const [contracts, setContracts] = useState<Contract[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const filtered = category !== "" || search !== "";

  // Paieška siunčiama tik vartotojui nustojus rašyti.
  useEffect(() => {
    const timer = setTimeout(() => setSearch(searchInput.trim()), SEARCH_DELAY_MS);
    return () => clearTimeout(timer);
  }, [searchInput]);

  useEffect(() => {
    if (!householdId) return;
    let cancelled = false;
    contractsApi.list(householdId, { category: category || undefined, search: search || undefined }).then(
      (list) => {
        if (cancelled) return;
        setContracts(list);
        setError(null);
      },
      (e) => !cancelled && setError(errorMessage(e, "Nepavyko įkelti sutarčių.")),
    );
    return () => {
      cancelled = true;
    };
  }, [householdId, category, search]);

  const monthlyTotal = contracts?.reduce((sum, c) => sum + c.currentMonthlyCost, 0) ?? 0;
  const expiringSoon = contracts?.filter((c) => c.status === "ExpiringSoon").length ?? 0;

  return (
    <div className="grid gap-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">Sutartys</h1>
          <p className="text-muted-foreground">Visos namų ūkio sutartys su paslaugų teikėjais.</p>
        </div>
        <Button asChild>
          <Link href="/contracts/new">
            <Plus />
            Pridėti sutartį
          </Link>
        </Button>
      </div>

      {contracts && contracts.length > 0 && (
        <div className="grid gap-4 sm:grid-cols-3">
          <SummaryTile label={filtered ? "Rodomos sutartys per mėn." : "Iš viso per mėn."} value={formatMoney(monthlyTotal)} />
          <SummaryTile label="Per metus" value={formatMoney(monthlyTotal * 12)} />
          <SummaryTile
            label="Netrukus baigiasi"
            value={String(expiringSoon)}
            hint={expiringSoon > 0 ? "Laikas palyginti kainas" : "Nėra"}
          />
        </div>
      )}

      <Card>
        <CardHeader>
          <CardTitle>Sutarčių sąrašas</CardTitle>
          <CardDescription>{contracts ? `Rasta: ${contracts.length}` : "Kraunama…"}</CardDescription>
        </CardHeader>
        <CardContent className="grid gap-4">
          <div className="flex flex-col gap-2 sm:flex-row" role="search">
            <div className="relative flex-1">
              <Search className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" />
              <Input
                type="search"
                className="pl-9"
                placeholder="Ieškoti pagal teikėją, planą ar sutarties nr."
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                aria-label="Paieška"
              />
            </div>
            <Select
              className="sm:w-52"
              value={category}
              onChange={(e) => setCategory(e.target.value as ContractCategory | "")}
              aria-label="Paslauga"
            >
              <option value="">Visos paslaugos</option>
              {CATEGORIES.map((c) => (
                <option key={c} value={c}>
                  {CATEGORY_LABELS[c]}
                </option>
              ))}
            </Select>
          </div>

          {error && <Alert variant="destructive">{error}</Alert>}

          {contracts && contracts.length === 0 && (
            <div className="grid justify-items-center gap-3 rounded-lg border border-dashed px-6 py-10 text-center">
              <FileText className="size-8 text-muted-foreground" />
              {filtered ? (
                <p className="text-sm text-muted-foreground">Pagal pasirinktus filtrus sutarčių nerasta.</p>
              ) : (
                <>
                  <p className="text-sm text-muted-foreground">
                    Dar nepridėjote sutarčių. Pradėkite nuo elektros, mobiliojo ryšio ar interneto.
                  </p>
                  <Button asChild variant="outline" size="sm">
                    <Link href="/contracts/new">Pridėti pirmą sutartį</Link>
                  </Button>
                </>
              )}
            </div>
          )}

          {contracts && contracts.length > 0 && (
            <div className="overflow-x-auto">
              <table className="w-full text-sm">
                <thead className="text-left text-muted-foreground">
                  <tr className="border-b">
                    <th className="py-2 pr-4 font-medium">Teikėjas</th>
                    <th className="py-2 pr-4 font-medium">Paslauga</th>
                    <th className="py-2 pr-4 text-right font-medium">Kaina / mėn.</th>
                    <th className="py-2 pr-4 font-medium">Pabaiga</th>
                    <th className="py-2 pr-4 font-medium">Būsena</th>
                    <th className="py-2" />
                  </tr>
                </thead>
                <tbody className="divide-y">
                  {contracts.map((c) => (
                    <tr
                      key={c.id}
                      className="cursor-pointer transition-colors hover:bg-muted/50"
                      onClick={() => router.push(`/contracts/${c.id}`)}
                    >
                      <td className="py-2 pr-4">
                        <Link href={`/contracts/${c.id}`} className="font-medium hover:underline">
                          {c.providerName}
                        </Link>
                        {c.planName && <div className="text-muted-foreground">{c.planName}</div>}
                      </td>
                      <td className="py-2 pr-4">{CATEGORY_LABELS[c.category]}</td>
                      <td className="py-2 pr-4 text-right whitespace-nowrap tabular-nums">{formatMoney(c.currentMonthlyCost)}</td>
                      <td className="py-2 pr-4 whitespace-nowrap">
                        {c.endDate ? (
                          <>
                            <div className="tabular-nums">{formatDate(c.endDate)}</div>
                            <div className="text-muted-foreground">{describeEnd(c)}</div>
                          </>
                        ) : (
                          <span className="text-muted-foreground">Neterminuota</span>
                        )}
                      </td>
                      <td className="py-2 pr-4">
                        <ContractStatusBadge status={c.status} />
                      </td>
                      <td className="py-2 text-right text-muted-foreground">
                        <ChevronRight className="inline size-4" />
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  );
}

function SummaryTile({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <Card className="gap-1 py-4">
      <CardContent className="grid gap-1">
        <span className="text-sm text-muted-foreground">{label}</span>
        <span className="text-2xl font-semibold tabular-nums">{value}</span>
        {hint && <span className="text-xs text-muted-foreground">{hint}</span>}
      </CardContent>
    </Card>
  );
}
