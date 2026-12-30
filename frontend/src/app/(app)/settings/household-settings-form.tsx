"use client";

import { useEffect, useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { householdsApi, type Household } from "@/lib/api";
import { errorMessage } from "@/lib/errors";

function optionalInt(value: FormDataEntryValue | null): number | null {
  const text = String(value ?? "").trim();
  return text ? Number.parseInt(text, 10) : null;
}

export function HouseholdSettingsForm() {
  const { user } = useAuth();
  const [household, setHousehold] = useState<Household | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);
  const [pending, setPending] = useState(false);
  const householdId = user?.householdId;
  const isOwner = user?.householdRole === "Owner";

  useEffect(() => {
    if (!householdId) return;
    householdsApi.get(householdId).then(
      (h) => setHousehold(h),
      (e) => setLoadError(errorMessage(e, "Nepavyko įkelti namų ūkio.")),
    );
  }, [householdId]);

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!household) return;
    const form = new FormData(event.currentTarget);
    setMessage(null);
    setPending(true);
    try {
      const updated = await householdsApi.update(household.id, {
        name: String(form.get("name")).trim(),
        city: String(form.get("city") ?? "").trim() || null,
        residentCount: optionalInt(form.get("residentCount")),
        renewalReminderDays: optionalInt(form.get("renewalReminderDays")),
      });
      setHousehold(updated);
      setMessage({ ok: true, text: "Namų ūkio nustatymai išsaugoti." });
    } catch (e) {
      setMessage({ ok: false, text: errorMessage(e, "Nepavyko išsaugoti nustatymų.") });
    } finally {
      setPending(false);
    }
  }

  return (
    <Card id="household" className="scroll-mt-20">
      <CardHeader>
        <CardTitle>Namų ūkis</CardTitle>
        <CardDescription>
          Pagal šiuos duomenis parenkame pasiūlymus ir primename apie besibaigiančias sutartis.
          {!isOwner && " Keisti gali tik namų ūkio savininkas."}
        </CardDescription>
      </CardHeader>
      {loadError && (
        <CardContent>
          <Alert variant="destructive">{loadError}</Alert>
        </CardContent>
      )}
      {household && (
        <form key={household.updatedAt} onSubmit={onSubmit}>
          <fieldset disabled={!isOwner || pending} className="contents">
            <CardContent className="grid gap-4 sm:grid-cols-2">
              {message && (
                <Alert variant={message.ok ? "success" : "destructive"} className="sm:col-span-2">
                  {message.text}
                </Alert>
              )}
              <FormField label="Pavadinimas" name="name" defaultValue={household.name} required maxLength={200} />
              <FormField
                label="Miestas"
                name="city"
                defaultValue={household.city ?? ""}
                maxLength={100}
                placeholder="pvz. Vilnius"
                autoComplete="address-level2"
              />
              <FormField
                label="Gyventojų skaičius"
                name="residentCount"
                type="number"
                inputMode="numeric"
                min={1}
                max={20}
                defaultValue={household.residentCount ?? ""}
                hint="Padeda įvertinti elektros suvartojimą."
              />
              <FormField
                label="Priminti prieš sutarties pabaigą (d.)"
                name="renewalReminderDays"
                type="number"
                inputMode="numeric"
                min={1}
                max={180}
                required
                defaultValue={household.renewalReminderDays}
                hint="Tiek dienų iki pabaigos iš naujo patikrinsime kainas."
              />
            </CardContent>
            {isOwner && (
              <CardFooter className="mt-6 justify-end">
                <Button type="submit">{pending ? "Saugoma…" : "Išsaugoti"}</Button>
              </CardFooter>
            )}
          </fieldset>
        </form>
      )}
    </Card>
  );
}
