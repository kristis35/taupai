"use client";

import { useEffect, useState } from "react";
import { ExternalLink, Pencil, Plus, Trash2 } from "lucide-react";

import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { offerAdminApi, type AdminProvider, type ContractCategory } from "@/lib/api";
import { CATEGORIES, CATEGORY_LABELS } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

type Editing = { provider: AdminProvider | null } | null;

export function AdminProviders() {
  const [providers, setProviders] = useState<AdminProvider[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [editing, setEditing] = useState<Editing>(null);
  const [busyId, setBusyId] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    offerAdminApi.providers().then(
      (list) => !cancelled && setProviders(list),
      (e) => !cancelled && setError(errorMessage(e, "Nepavyko įkelti teikėjų.")),
    );
    return () => {
      cancelled = true;
    };
  }, []);

  function onSaved(saved: AdminProvider) {
    setProviders((list) => {
      const rest = (list ?? []).filter((p) => p.id !== saved.id);
      return [...rest, saved].sort((a, b) => a.name.localeCompare(b.name, "lt"));
    });
    setEditing(null);
  }

  async function onDelete(provider: AdminProvider) {
    if (!window.confirm(`Ištrinti teikėją „${provider.name}“?`)) return;
    setBusyId(provider.id);
    setError(null);
    try {
      await offerAdminApi.deleteProvider(provider.id);
      setProviders((list) => (list ?? []).filter((p) => p.id !== provider.id));
    } catch (e) {
      setError(errorMessage(e, "Nepavyko ištrinti teikėjo."));
    } finally {
      setBusyId(null);
    }
  }

  return (
    <Card>
      <CardHeader className="flex flex-row flex-wrap items-start justify-between gap-4">
        <div className="grid gap-1.5">
          <CardTitle>Teikėjai</CardTitle>
          <CardDescription>
            Naudojamo teikėjo (su planais ar sutartimis) ištrinti negalima – jį galima išjungti.
          </CardDescription>
        </div>
        <Button onClick={() => setEditing({ provider: null })}>
          <Plus />
          Naujas teikėjas
        </Button>
      </CardHeader>
      <CardContent className="grid gap-4">
        {error && <Alert variant="destructive">{error}</Alert>}
        {providers === null ? (
          !error && <p className="text-sm text-muted-foreground">Kraunama…</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead className="text-left text-muted-foreground">
                <tr className="border-b">
                  <th className="py-2 pr-4 font-medium">Teikėjas</th>
                  <th className="py-2 pr-4 font-medium">Paslaugos</th>
                  <th className="py-2 pr-4 font-medium">Planai</th>
                  <th className="py-2 pr-4 font-medium">Sutartys</th>
                  <th className="py-2 pr-4 font-medium">Būsena</th>
                  <th className="py-2 font-medium" />
                </tr>
              </thead>
              <tbody className="divide-y">
                {providers.map((p) => (
                  <tr key={p.id}>
                    <td className="py-2 pr-4">
                      <div className="font-medium">{p.name}</div>
                      {p.website && (
                        <a
                          href={p.website}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex items-center gap-1 text-xs text-muted-foreground hover:underline"
                        >
                          {p.website.replace(/^https?:\/\//, "")}
                          <ExternalLink className="size-3" />
                        </a>
                      )}
                    </td>
                    <td className="py-2 pr-4">{p.categories.map((c) => CATEGORY_LABELS[c]).join(", ")}</td>
                    <td className="py-2 pr-4 tabular-nums">{p.planCount}</td>
                    <td className="py-2 pr-4 tabular-nums">{p.contractCount}</td>
                    <td className="py-2 pr-4">{p.isActive ? "Aktyvus" : "Išjungtas"}</td>
                    <td className="py-2 text-right whitespace-nowrap">
                      <Button
                        variant="ghost"
                        size="icon-sm"
                        aria-label={`Redaguoti ${p.name}`}
                        onClick={() => setEditing({ provider: p })}
                      >
                        <Pencil />
                      </Button>
                      <Button
                        variant="ghost"
                        size="icon-sm"
                        aria-label={`Ištrinti ${p.name}`}
                        disabled={busyId === p.id || p.planCount > 0 || p.contractCount > 0}
                        title={p.planCount > 0 || p.contractCount > 0 ? "Naudojamas – galima tik išjungti" : undefined}
                        onClick={() => void onDelete(p)}
                      >
                        <Trash2 />
                      </Button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </CardContent>
      <Dialog open={editing !== null} onOpenChange={(open) => !open && setEditing(null)}>
        <DialogContent className="max-w-lg">
          {editing && <ProviderForm provider={editing.provider} onSaved={onSaved} />}
        </DialogContent>
      </Dialog>
    </Card>
  );
}

function ProviderForm({ provider, onSaved }: { provider: AdminProvider | null; onSaved: (p: AdminProvider) => void }) {
  const [name, setName] = useState(provider?.name ?? "");
  const [website, setWebsite] = useState(provider?.website ?? "");
  const [categories, setCategories] = useState<ContractCategory[]>(provider?.categories ?? []);
  const [isActive, setIsActive] = useState(provider?.isActive ?? true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function toggle(category: ContractCategory) {
    setCategories((list) => (list.includes(category) ? list.filter((c) => c !== category) : [...list, category]));
  }

  async function onSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (categories.length === 0) {
      setError("Pasirinkite bent vieną paslaugą.");
      return;
    }
    setSaving(true);
    setError(null);
    const request = { name: name.trim(), categories, website: website.trim() || null, isActive };
    try {
      onSaved(
        provider
          ? await offerAdminApi.updateProvider(provider.id, request)
          : await offerAdminApi.createProvider(request),
      );
    } catch (err) {
      setError(errorMessage(err, "Nepavyko išsaugoti teikėjo."));
      setSaving(false);
    }
  }

  return (
    <form className="grid gap-4" onSubmit={(e) => void onSubmit(e)}>
      <DialogHeader>
        <DialogTitle>{provider ? "Redaguoti teikėją" : "Naujas teikėjas"}</DialogTitle>
        <DialogDescription>Teikėjų katalogas bendras visiems namų ūkiams.</DialogDescription>
      </DialogHeader>
      <FormField label="Pavadinimas" value={name} onChange={(e) => setName(e.target.value)} required maxLength={200} />
      <FormField
        label="Svetainė"
        type="url"
        placeholder="https://"
        value={website}
        onChange={(e) => setWebsite(e.target.value)}
        maxLength={300}
      />
      <fieldset className="grid gap-2">
        <legend className="text-sm font-medium">Paslaugos</legend>
        <div className="flex flex-wrap gap-x-4 gap-y-2">
          {CATEGORIES.map((c) => (
            <label key={c} className="flex items-center gap-2 text-sm">
              <input type="checkbox" checked={categories.includes(c)} onChange={() => toggle(c)} />
              {CATEGORY_LABELS[c]}
            </label>
          ))}
        </div>
      </fieldset>
      <label className="flex items-center gap-2 text-sm">
        <input type="checkbox" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
        Aktyvus (galima pasirinkti naujoms sutartims, jo pasiūlymai rekomenduojami)
      </label>
      {error && <Alert variant="destructive">{error}</Alert>}
      <div className="flex justify-end">
        <Button type="submit" disabled={saving}>
          {saving ? "Saugoma…" : "Išsaugoti"}
        </Button>
      </div>
    </form>
  );
}
