"use client";

import Link from "next/link";
import { useState } from "react";
import { Download, Trash2 } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { accountApi } from "@/lib/api";
import { errorMessage } from "@/lib/errors";

/** Duomenų kopija (BDAR 15, 20 str.) ir paskyros ištrynimas (BDAR 17 str.). */
export function PrivacyCard() {
  const { user, logout } = useAuth();
  const [error, setError] = useState<string | null>(null);
  const [exporting, setExporting] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [deleteError, setDeleteError] = useState<string | null>(null);
  const [deleting, setDeleting] = useState(false);
  const owner = user?.householdRole === "Owner";

  async function onExport() {
    setError(null);
    setExporting(true);
    try {
      const blob = await accountApi.exportData();
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = `saskaituagentas-duomenys-${new Date().toISOString().slice(0, 10)}.json`;
      a.click();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (e) {
      setError(errorMessage(e, "Nepavyko paruošti duomenų kopijos."));
    } finally {
      setExporting(false);
    }
  }

  async function onDelete(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const password = String(new FormData(event.currentTarget).get("password"));
    setDeleteError(null);
    setDeleting(true);
    try {
      await accountApi.deleteAccount(password);
      await logout("/login?deleted=1");
    } catch (e) {
      setDeleteError(errorMessage(e, "Nepavyko ištrinti paskyros."));
      setDeleting(false);
    }
  }

  return (
    <Card id="privacy">
      <CardHeader>
        <CardTitle>Jūsų duomenys</CardTitle>
        <CardDescription>
          Kaip tvarkome duomenis, aprašyta{" "}
          <Link href="/privatumo-politika" className="underline underline-offset-4">
            privatumo politikoje
          </Link>
          .
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-4">
        {error && <Alert variant="destructive">{error}</Alert>}
        <div className="grid gap-1">
          <p className="font-medium">Duomenų kopija</p>
          <p className="text-sm text-muted-foreground">
            Visi paskyros ir namų ūkio duomenys (sutartys, dokumentų aprašai ir iš jų ištraukti duomenys, palyginimai,
            keitimo užklausos ir sutikimai) vienu JSON failu. Pačius dokumentus galite atsisiųsti skiltyje „Dokumentai“.
          </p>
        </div>
        <div className="grid gap-1">
          <p className="font-medium">Paskyros ištrynimas</p>
          <p className="text-sm text-muted-foreground">
            {owner
              ? "Ištrinamas visas namų ūkis: nariai, sutartys, dokumentai ir jų failai, palyginimai, keitimo užklausos ir sutikimai. Veiksmo atšaukti negalima."
              : "Ištrinama jūsų paskyra. Namų ūkio duomenys lieka jo savininkui."}
          </p>
        </div>
      </CardContent>
      <CardFooter className="flex-wrap gap-2">
        <Button variant="outline" onClick={() => void onExport()} disabled={exporting}>
          <Download />
          {exporting ? "Ruošiama…" : "Atsisiųsti duomenų kopiją"}
        </Button>
        <Button variant="destructive" onClick={() => setConfirmOpen(true)}>
          <Trash2 />
          Ištrinti paskyrą
        </Button>
      </CardFooter>

      <Dialog open={confirmOpen} onOpenChange={setConfirmOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Ištrinti paskyrą visam laikui?</DialogTitle>
            <DialogDescription>
              {owner
                ? "Bus ištrinti visi namų ūkio duomenys ir dokumentai. Jei turite vykdomą keitimo užklausą, pirmiausia ją atšaukite."
                : "Bus ištrinta jūsų paskyra."}
            </DialogDescription>
          </DialogHeader>
          <form onSubmit={onDelete} className="grid gap-4">
            {deleteError && <Alert variant="destructive">{deleteError}</Alert>}
            <FormField
              label="Patvirtinkite slaptažodžiu"
              name="password"
              type="password"
              autoComplete="current-password"
              required
            />
            <div className="flex justify-end gap-2">
              <Button type="button" variant="ghost" onClick={() => setConfirmOpen(false)}>
                Atšaukti
              </Button>
              <Button type="submit" variant="destructive" disabled={deleting}>
                {deleting ? "Trinama…" : "Ištrinti visam laikui"}
              </Button>
            </div>
          </form>
        </DialogContent>
      </Dialog>
    </Card>
  );
}
