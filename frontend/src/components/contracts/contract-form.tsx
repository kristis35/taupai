"use client";

import { useRouter } from "next/navigation";
import { useEffect, useId, useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardFooter } from "@/components/ui/card";
import { Label } from "@/components/ui/label";
import { Select } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import {
  contractsApi,
  providersApi,
  type BillingCycle,
  type Contract,
  type ContractCategory,
  type Provider,
  type SubscriptionKind,
  type UsageFrequency,
} from "@/lib/api";
import { CATEGORIES, CATEGORY_LABELS } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { BILLING_CYCLE_LABELS, SUBSCRIPTION_KIND_LABELS, USAGE_LABELS } from "@/lib/next/format";

/** Teikėjo pasirinkimo reikšmė „kito teikėjo“ (ne iš katalogo) variantui. */
const OTHER = "__other";

function optional(value: FormDataEntryValue | null): string | null {
  return String(value ?? "").trim() || null;
}

function optionalNumber(value: FormDataEntryValue | null): number | null {
  const text = optional(value);
  return text === null ? null : Number.parseFloat(text.replace(",", "."));
}

/** Sutarties sukūrimo (`contract` nenurodytas) ir redagavimo forma. Išsaugojus – nukreipia į peržiūrą. */
export function ContractForm({ contract }: { contract?: Contract }) {
  const { user } = useAuth();
  const router = useRouter();
  const ids = useId();
  const [category, setCategory] = useState<ContractCategory>(contract?.category ?? "Electricity");
  const [providers, setProviders] = useState<Provider[] | null>(null);
  const [providerChoice, setProviderChoice] = useState<string>(contract ? (contract.providerId ?? OTHER) : "");
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  useEffect(() => {
    providersApi.list().then(setProviders, () => setProviders([])); // be katalogo vis tiek galima įrašyti ranka
  }, []);

  const options = (providers ?? []).filter((p) => p.categories.includes(category));
  // Redaguojamos sutarties teikėjas gali būti nebeaktyvus (nebėra kataloge) – rodome jį vis tiek.
  if (contract?.providerId && contract.category === category && !options.some((p) => p.id === contract.providerId)) {
    options.unshift({ id: contract.providerId, name: contract.providerName, categories: [category], website: null });
  }
  const providerInList = options.some((p) => p.id === providerChoice);
  const selectedProvider = providerChoice === OTHER || providerInList ? providerChoice : "";

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!user) return;
    const form = new FormData(event.currentTarget);
    const isOther = selectedProvider === OTHER;
    const isSubscriptionLike = category === "Tv" || category === "Subscription";
    const request = {
      category,
      providerId: isOther ? null : selectedProvider || null,
      providerName: isOther ? optional(form.get("providerName")) : null,
      planName: optional(form.get("planName")),
      contractNumber: optional(form.get("contractNumber")),
      monthlyCost: Number.parseFloat(String(form.get("monthlyCost")).replace(",", ".")),
      startDate: optional(form.get("startDate")),
      endDate: optional(form.get("endDate")),
      discountEndDate: optional(form.get("discountEndDate")),
      monthlyCostAfterDiscount: optionalNumber(form.get("monthlyCostAfterDiscount")),
      terminationFee: optionalNumber(form.get("terminationFee")),
      terminationTerms: optional(form.get("terminationTerms")),
      notes: optional(form.get("notes")),
      ...(isSubscriptionLike
        ? {
            subscriptionKind: (optional(form.get("subscriptionKind")) as SubscriptionKind | null) ?? null,
            billingCycle: (optional(form.get("billingCycle")) as BillingCycle | null) ?? "Monthly",
            usage: (optional(form.get("usage")) as UsageFrequency | null) ?? "Unknown",
          }
        : {}),
    };

    setError(null);
    setPending(true);
    try {
      const saved = contract
        ? await contractsApi.update(user.householdId, contract.id, request)
        : await contractsApi.create(user.householdId, request);
      router.push(`/contracts/${saved.id}`);
    } catch (e) {
      setError(errorMessage(e, "Nepavyko išsaugoti sutarties."));
      setPending(false);
    }
  }

  return (
    <Card>
      <form onSubmit={onSubmit}>
        <fieldset disabled={pending} className="contents">
          <CardContent className="grid gap-4 sm:grid-cols-2">
            {error && (
              <Alert variant="destructive" className="sm:col-span-2">
                {error}
              </Alert>
            )}
            <div className="grid content-start gap-2">
              <Label htmlFor={`${ids}-category`}>Paslauga</Label>
              <Select
                id={`${ids}-category`}
                value={category}
                onChange={(e) => setCategory(e.target.value as ContractCategory)}
                required
              >
                {CATEGORIES.map((c) => (
                  <option key={c} value={c}>
                    {CATEGORY_LABELS[c]}
                  </option>
                ))}
              </Select>
            </div>
            <div className="grid content-start gap-2">
              <Label htmlFor={`${ids}-provider`}>Teikėjas</Label>
              <Select
                id={`${ids}-provider`}
                value={selectedProvider}
                onChange={(e) => setProviderChoice(e.target.value)}
                required
              >
                <option value="" disabled>
                  {providers ? "Pasirinkite teikėją" : "Kraunama…"}
                </option>
                {options.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.name}
                  </option>
                ))}
                <option value={OTHER}>Kitas teikėjas…</option>
              </Select>
            </div>
            {selectedProvider === OTHER && (
              <FormField
                label="Teikėjo pavadinimas"
                name="providerName"
                className="sm:col-span-2"
                defaultValue={contract && !contract.providerId ? contract.providerName : ""}
                required
                maxLength={200}
                autoFocus={!contract}
              />
            )}
            <FormField
              label="Planas"
              name="planName"
              defaultValue={contract?.planName ?? ""}
              maxLength={200}
              placeholder="pvz. Neribotas internetas"
            />
            <FormField
              label="Sutarties nr."
              name="contractNumber"
              defaultValue={contract?.contractNumber ?? ""}
              maxLength={100}
              hint="Reikalingas keičiant teikėją."
            />
            <FormField
              label="Kaina per mėnesį, €"
              name="monthlyCost"
              type="number"
              inputMode="decimal"
              min={0}
              max={100000}
              step={0.01}
              defaultValue={contract?.monthlyCost ?? ""}
              required
              hint="Jei taikoma nuolaida – kaina su nuolaida."
            />
            <div className="hidden sm:block" />
            <FormField label="Pradžios data" name="startDate" type="date" defaultValue={contract?.startDate ?? ""} />
            <FormField
              label="Pabaigos data"
              name="endDate"
              type="date"
              defaultValue={contract?.endDate ?? ""}
              hint="Palikite tuščią, jei sutartis neterminuota."
            />
            <SectionTitle>Nuolaida</SectionTitle>
            <FormField
              label="Nuolaida galioja iki"
              name="discountEndDate"
              type="date"
              defaultValue={contract?.discountEndDate ?? ""}
              hint="Paskutinė diena su nuolaida."
            />
            <FormField
              label="Kaina pasibaigus nuolaidai, €"
              name="monthlyCostAfterDiscount"
              type="number"
              inputMode="decimal"
              min={0}
              max={100000}
              step={0.01}
              defaultValue={contract?.monthlyCostAfterDiscount ?? ""}
              hint="Įspėsime prieš kainai pakylant."
            />
            <SectionTitle>Nutraukimas</SectionTitle>
            <FormField
              label="Nutraukimo mokestis, €"
              name="terminationFee"
              type="number"
              inputMode="decimal"
              min={0}
              max={100000}
              step={0.01}
              defaultValue={contract?.terminationFee ?? ""}
              hint="Kiek kainuotų nutraukti sutartį anksčiau laiko."
            />
            <FormField
              label="Nutraukimo sąlygos"
              name="terminationTerms"
              defaultValue={contract?.terminationTerms ?? ""}
              maxLength={500}
              placeholder="pvz. grąžinama nuolaida už likusius mėn."
            />
            {(category === "Tv" || category === "Subscription") && (
              <>
                <SectionTitle>Prenumerata</SectionTitle>
                <div className="grid content-start gap-2">
                  <Label htmlFor={`${ids}-kind`}>Rūšis</Label>
                  <Select
                    id={`${ids}-kind`}
                    name="subscriptionKind"
                    defaultValue={contract?.subscriptionKind ?? (category === "Tv" ? "TvPackage" : "")}
                  >
                    <option value="">Nenurodyta</option>
                    {(Object.keys(SUBSCRIPTION_KIND_LABELS) as SubscriptionKind[]).map((k) => (
                      <option key={k} value={k}>
                        {SUBSCRIPTION_KIND_LABELS[k]}
                      </option>
                    ))}
                  </Select>
                </div>
                <div className="grid content-start gap-2">
                  <Label htmlFor={`${ids}-cycle`}>Kaip mokate</Label>
                  <Select id={`${ids}-cycle`} name="billingCycle" defaultValue={contract?.billingCycle ?? "Monthly"}>
                    {(Object.keys(BILLING_CYCLE_LABELS) as BillingCycle[]).map((k) => (
                      <option key={k} value={k}>
                        {BILLING_CYCLE_LABELS[k]}
                      </option>
                    ))}
                  </Select>
                  <p className="text-xs text-muted-foreground">
                    Mėnesio kainą nurodykite perskaičiuotą vienam mėnesiui.
                  </p>
                </div>
                <div className="grid content-start gap-2">
                  <Label htmlFor={`${ids}-usage`}>Kaip dažnai naudojatės</Label>
                  <Select id={`${ids}-usage`} name="usage" defaultValue={contract?.usage ?? "Unknown"}>
                    {(Object.keys(USAGE_LABELS) as UsageFrequency[]).map((k) => (
                      <option key={k} value={k}>
                        {USAGE_LABELS[k]}
                      </option>
                    ))}
                  </Select>
                </div>
              </>
            )}
            <div className="grid content-start gap-2 sm:col-span-2">
              <Label htmlFor={`${ids}-notes`}>Pastabos</Label>
              <Textarea
                id={`${ids}-notes`}
                name="notes"
                defaultValue={contract?.notes ?? ""}
                maxLength={2000}
                rows={3}
              />
            </div>
          </CardContent>
          <CardFooter className="mt-6 justify-end gap-2">
            <Button type="button" variant="ghost" onClick={() => router.back()}>
              Atšaukti
            </Button>
            <Button type="submit">{pending ? "Saugoma…" : contract ? "Išsaugoti" : "Pridėti sutartį"}</Button>
          </CardFooter>
        </fieldset>
      </form>
    </Card>
  );
}

function SectionTitle({ children }: { children: React.ReactNode }) {
  return <h3 className="mt-2 border-t pt-4 text-sm font-medium sm:col-span-2">{children}</h3>;
}
