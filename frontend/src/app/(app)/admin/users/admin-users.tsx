"use client";

import { useEffect, useState } from "react";
import { Search } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { adminApi, type AdminUser, type UserRole } from "@/lib/api";
import { errorMessage } from "@/lib/errors";

const PAGE_SIZE = 50;

function formatDate(value: string | null) {
  return value ? new Date(value).toLocaleString("lt-LT", { dateStyle: "short", timeStyle: "short" }) : "—";
}

export function AdminUsers() {
  const { user: me } = useAuth();
  const [search, setSearch] = useState("");
  const [query, setQuery] = useState("");
  const [users, setUsers] = useState<AdminUser[]>([]);
  const [total, setTotal] = useState(0);
  // Užklausa, kurios rezultatai rodomi; kol nesutampa su `query` – kraunama.
  const [loadedQuery, setLoadedQuery] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);
  const loading = loadedQuery !== query;

  useEffect(() => {
    let cancelled = false;
    adminApi.users({ search: query || undefined, take: PAGE_SIZE }).then(
      (result) => {
        if (cancelled) return;
        setUsers(result.items);
        setTotal(result.total);
        setError(null);
        setLoadedQuery(query);
      },
      (e) => {
        if (cancelled) return;
        setError(errorMessage(e, "Nepavyko įkelti vartotojų."));
        setLoadedQuery(query);
      },
    );
    return () => {
      cancelled = true;
    };
  }, [query]);

  async function toggleRole(target: AdminUser) {
    const role: UserRole = target.role === "Admin" ? "Customer" : "Admin";
    const verb = role === "Admin" ? "suteikti administratoriaus teises" : "atimti administratoriaus teises";
    if (!window.confirm(`Ar tikrai norite ${verb} vartotojui ${target.email}?`)) return;

    setBusyId(target.id);
    setError(null);
    try {
      const updated = await adminApi.setRole(target.id, role);
      setUsers((list) => list.map((u) => (u.id === updated.id ? updated : u)));
    } catch (e) {
      setError(errorMessage(e, "Nepavyko pakeisti vaidmens."));
    } finally {
      setBusyId(null);
    }
  }

  async function resetMfa(target: AdminUser) {
    if (
      !window.confirm(
        `Išjungti ${target.email} dviejų veiksnių autentifikaciją? Darykite tai tik patikrinę asmens tapatybę (pvz. prarado telefoną ir atsarginius kodus). Visos jo sesijos bus baigtos.`,
      )
    )
      return;
    setBusyId(target.id);
    setError(null);
    try {
      const updated = await adminApi.resetMfa(target.id);
      setUsers((list) => list.map((u) => (u.id === updated.id ? updated : u)));
    } catch (e) {
      setError(errorMessage(e, "Nepavyko išjungti MFA."));
    } finally {
      setBusyId(null);
    }
  }

  return (
    <div className="grid gap-6">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">Vartotojai</h1>
        <p className="text-muted-foreground">Vartotojai ir jų vaidmenys.</p>
      </div>
      <Card>
        <CardHeader>
          <CardTitle>Vartotojai</CardTitle>
          <CardDescription>
            {loading ? "Kraunama…" : `Rasta: ${total}${total > users.length ? ` (rodoma ${users.length})` : ""}`}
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
              placeholder="Ieškoti pagal el. paštą ar vardą"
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
                  <th className="py-2 pr-4 font-medium">Vartotojas</th>
                  <th className="py-2 pr-4 font-medium">Namų ūkis</th>
                  <th className="py-2 pr-4 font-medium">Paskutinis prisijungimas</th>
                  <th className="py-2 pr-4 font-medium">Vaidmuo</th>
                  <th className="py-2 pr-4 font-medium">MFA</th>
                  <th className="py-2 font-medium" />
                </tr>
              </thead>
              <tbody className="divide-y">
                {users.map((u) => (
                  <tr key={u.id}>
                    <td className="py-2 pr-4">
                      <div className="font-medium">{u.fullName}</div>
                      <div className="text-muted-foreground">{u.email}</div>
                    </td>
                    <td className="py-2 pr-4">
                      {u.householdName}
                      <span className="text-muted-foreground"> · {u.householdRole === "Owner" ? "savininkas" : "narys"}</span>
                    </td>
                    <td className="py-2 pr-4 whitespace-nowrap">{formatDate(u.lastLoginAt)}</td>
                    <td className="py-2 pr-4">{u.role === "Admin" ? "Administratorius" : "Klientas"}</td>
                    <td className="py-2 pr-4">{u.mfaEnabled ? "Įjungta" : "–"}</td>
                    <td className="space-x-2 py-2 text-right whitespace-nowrap">
                      {u.id !== me?.id && u.mfaEnabled && (
                        <Button variant="ghost" size="sm" disabled={busyId === u.id} onClick={() => void resetMfa(u)}>
                          Išjungti MFA
                        </Button>
                      )}
                      {u.id !== me?.id && (
                        <Button
                          variant="outline"
                          size="sm"
                          disabled={busyId === u.id}
                          onClick={() => void toggleRole(u)}
                        >
                          {u.role === "Admin" ? "Padaryti klientu" : "Padaryti administratoriumi"}
                        </Button>
                      )}
                    </td>
                  </tr>
                ))}
                {!loading && users.length === 0 && (
                  <tr>
                    <td colSpan={6} className="py-6 text-center text-muted-foreground">
                      Vartotojų nerasta.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </CardContent>
      </Card>
    </div>
  );
}
