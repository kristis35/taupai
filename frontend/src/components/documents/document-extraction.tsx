"use client";

import { useCallback, useEffect, useState } from "react";
import { RefreshCw, Sparkles } from "lucide-react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  ApiError,
  documentsApi,
  type ContractCategory,
  type DocumentExtraction,
  type ExtractionResult,
  type ExtractionStatus,
} from "@/lib/api";
import { formatDate, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

const POLL_INTERVAL_MS = 2000;

const STATUS_LABELS: Record<ExtractionStatus, string> = {
  Pending: "Laukia eilėje…",
  Processing: "Apdorojama…",
  Completed: "Duomenys ištraukti",
  Failed: "Nepavyko",
};

const DOCUMENT_KIND_LABELS: Record<ExtractionResult["documentKind"], string> = {
  bill: "Sąskaita",
  contract: "Sutartis",
  offer: "Pasiūlymas",
  other: "Kita",
};

const CONFIDENCE_LABELS: Record<ExtractionResult["confidence"], string> = {
  high: "aukštas",
  medium: "vidutinis",
  low: "žemas – patikrinkite reikšmes",
};

type Unit = "eur" | "eurPerKwh" | "kwh" | "gb" | "mbps" | "count" | "min" | "bool" | "date" | "text";
type FieldSpec = [key: string, label: string, unit: Unit];

/** Paslaugai būdingi laukai (`plan` ir `usage`) – atitinka backend'o schemas. */
const CATEGORY_FIELDS: Partial<Record<ContractCategory, { plan: FieldSpec[]; usage: FieldSpec[] }>> = {
  Electricity: {
    plan: [
      ["pricingType", "Kainos tipas", "text"],
      ["timeZones", "Laiko zonos", "text"],
      ["energyPricePerKwh", "Energijos kaina", "eurPerKwh"],
      ["nightEnergyPricePerKwh", "Naktinė kaina", "eurPerKwh"],
      ["distributionPricePerKwh", "Persiuntimo kaina", "eurPerKwh"],
      ["totalPricePerKwh", "Bendra kaina", "eurPerKwh"],
      ["fixedMonthlyFee", "Pastovusis mokestis", "eur"],
      ["greenEnergy", "Žalioji energija", "bool"],
    ],
    usage: [
      ["consumptionKwh", "Suvartota", "kwh"],
      ["dayKwh", "Dieninė zona", "kwh"],
      ["nightKwh", "Naktinė zona", "kwh"],
      ["annualKwh", "Per metus", "kwh"],
      ["energyCost", "Už energiją", "eur"],
      ["distributionCost", "Už persiuntimą", "eur"],
    ],
  },
  Mobile: {
    plan: [
      ["lineCount", "Numerių", "count"],
      ["dataGb", "Duomenys", "gb"],
      ["unlimitedData", "Neriboti duomenys", "bool"],
      ["minutes", "Pokalbiai", "min"],
      ["unlimitedMinutes", "Neriboti pokalbiai", "bool"],
      ["sms", "SMS", "count"],
      ["unlimitedSms", "Neribotos SMS", "bool"],
      ["euRoamingDataGb", "Duomenys ES", "gb"],
      ["network5g", "5G", "bool"],
    ],
    usage: [
      ["dataUsedGb", "Išnaudota duomenų", "gb"],
      ["minutesUsed", "Pokalbių", "min"],
      ["smsUsed", "SMS", "count"],
      ["extraCharges", "Papildomi mokesčiai", "eur"],
      ["deviceInstallmentMonthly", "Įrenginio įmoka", "eur"],
      ["deviceInstallmentEndDate", "Įmokos iki", "date"],
    ],
  },
  Internet: {
    plan: [
      ["technology", "Technologija", "text"],
      ["downloadMbps", "Parsisiuntimas", "mbps"],
      ["uploadMbps", "Išsiuntimas", "mbps"],
      ["dataCapGb", "Duomenų limitas", "gb"],
      ["includesTv", "Su televizija", "bool"],
      ["equipmentMonthlyFee", "Įrangos nuoma", "eur"],
    ],
    usage: [
      ["dataUsedGb", "Išnaudota duomenų", "gb"],
      ["extraCharges", "Papildomi mokesčiai", "eur"],
    ],
  },
};

const ENUM_LABELS: Record<string, string> = {
  fixed: "Fiksuota",
  variable: "Kintama",
  exchange: "Biržos",
  mixed: "Mišri",
  one_zone: "Viena",
  two_zones: "Dvi (diena / naktis)",
  four_zones: "Keturios",
  fiber: "Šviesolaidis",
  vdsl: "VDSL / DSL",
  cable: "Kabelinis",
  mobile: "Mobilusis (4G / 5G)",
  fixed_wireless: "Fiksuotas belaidis",
  satellite: "Palydovinis",
  other: "Kita",
};

const number = new Intl.NumberFormat("lt-LT", { maximumFractionDigits: 3 });

function formatValue(value: string | number | boolean | null | undefined, unit: Unit): string | null {
  if (value === null || value === undefined || value === "") return null;
  if (typeof value === "boolean") return value ? "Taip" : "Ne";
  if (typeof value === "number") {
    switch (unit) {
      case "eur":
        return formatMoney(value);
      case "eurPerKwh":
        return `${number.format(value)} €/kWh`;
      case "kwh":
        return `${number.format(value)} kWh`;
      case "gb":
        return `${number.format(value)} GB`;
      case "mbps":
        return `${number.format(value)} Mb/s`;
      case "min":
        return `${number.format(value)} min.`;
      default:
        return number.format(value);
    }
  }
  return unit === "text" ? (ENUM_LABELS[value] ?? value) : value;
}

function Fields({ title, rows }: { title: string; rows: [string, string | null][] }) {
  const visible = rows.filter((row): row is [string, string] => row[1] !== null);
  if (visible.length === 0) return null;
  return (
    <div className="grid content-start gap-1">
      <div className="text-xs font-medium uppercase tracking-wide text-muted-foreground">{title}</div>
      <dl className="grid grid-cols-[minmax(8rem,auto)_1fr] gap-x-4 gap-y-0.5">
        {visible.map(([label, value]) => (
          <div key={label} className="contents">
            <dt className="text-muted-foreground">{label}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
    </div>
  );
}

function period(start: string | null, end: string | null): string | null {
  if (!start && !end) return null;
  return `${formatDate(start)} – ${formatDate(end)}`;
}

function ExtractionResultView({ category, result }: { category: ContractCategory; result: ExtractionResult }) {
  const { pricing, contractTerms: terms } = result;
  const fields = CATEGORY_FIELDS[category];
  const money = (v: number | null) => formatValue(v, "eur");

  return (
    <div className="grid gap-3">
      {!result.matchesCategory && (
        <Alert variant="destructive">Panašu, kad dokumentas ne apie šią paslaugą – patikrinkite duomenis.</Alert>
      )}
      <div className="grid gap-3 sm:grid-cols-2">
        <Fields
          title="Bendra"
          rows={[
            ["Dokumentas", DOCUMENT_KIND_LABELS[result.documentKind]],
            ["Tiekėjas", result.provider.name],
            ["Planas", result.planName],
            ["Sutarties Nr.", result.contractNumber],
            ["Kliento Nr.", result.customerNumber],
            ["Dokumento data", result.documentDate],
            ["Laikotarpis", period(result.billingPeriod.start, result.billingPeriod.end)],
          ]}
        />
        <Fields
          title="Kaina"
          rows={[
            ["Mėnesio kaina", money(pricing.monthlyCost)],
            ["Mokėtina suma", money(pricing.amountDue)],
            ["Su PVM", formatValue(pricing.vatIncluded, "bool")],
            ["Nuolaida iki", pricing.discountEndDate],
            ["Kaina po nuolaidos", money(pricing.monthlyCostAfterDiscount)],
          ]}
        />
        <Fields
          title="Sutartis"
          rows={[
            ["Pradžia", terms.startDate],
            ["Pabaiga", terms.endDate],
            ["Terminas", terms.termMonths !== null ? `${terms.termMonths} mėn.` : null],
            ["Pratęsiama automatiškai", formatValue(terms.autoRenewal, "bool")],
            ["Įspėjimo terminas", terms.noticePeriodDays !== null ? `${terms.noticePeriodDays} d.` : null],
            ["Nutraukimo mokestis", money(terms.terminationFee)],
            ["Nutraukimo sąlygos", terms.terminationTerms],
          ]}
        />
        {fields && (
          <Fields
            title="Planas"
            rows={fields.plan.map(([key, label, unit]) => [label, formatValue(result.plan[key], unit)])}
          />
        )}
        {fields && (
          <Fields
            title="Naudojimas"
            rows={fields.usage.map(([key, label, unit]) => [label, formatValue(result.usage[key], unit)])}
          />
        )}
      </div>
      {result.notes && <p className="text-muted-foreground">{result.notes}</p>}
      <p className="text-xs text-muted-foreground">
        Tikslumas: {CONFIDENCE_LABELS[result.confidence]}. Duomenis ištraukė AI – prieš naudodami patikrinkite.
      </p>
    </div>
  );
}

interface DocumentExtractionPanelProps {
  householdId: string;
  documentId: string;
  /** Pradinė būsena iš dokumentų sąrašo (null – nepaleistas). */
  initialStatus: ExtractionStatus | null;
  /** AI ištraukimas įjungtas serveryje. */
  enabled: boolean;
  onStatusChange?: (status: ExtractionStatus) => void;
}

/** Dokumento AI duomenų ištraukimas: paleidimas, būsenos sekimas ir rezultatas. */
export function DocumentExtractionPanel({
  householdId,
  documentId,
  initialStatus,
  enabled,
  onStatusChange,
}: DocumentExtractionPanelProps) {
  const [extraction, setExtraction] = useState<DocumentExtraction | null>(null);
  const [status, setStatus] = useState<ExtractionStatus | null>(initialStatus);
  const [open, setOpen] = useState(false);
  const [starting, setStarting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const update = useCallback(
    (e: DocumentExtraction) => {
      setExtraction(e);
      setStatus(e.status);
      onStatusChange?.(e.status);
    },
    [onStatusChange],
  );

  const inProgress = status === "Pending" || status === "Processing";
  const needsLoad = open && status !== null && (inProgress || extraction === null);

  // Įkeliamas rezultatas; kol apdorojama – tikrinama kas POLL_INTERVAL_MS.
  useEffect(() => {
    if (!needsLoad) return;
    const controller = new AbortController();
    const load = async () => {
      try {
        update(await documentsApi.extraction(householdId, documentId, controller.signal));
      } catch (err) {
        if (controller.signal.aborted) return;
        if (err instanceof ApiError && err.status === 404) setStatus(null);
        else setError(errorMessage(err, "Nepavyko gauti ištraukimo būsenos."));
      }
    };
    const timer = window.setTimeout(() => void load(), extraction === null ? 0 : POLL_INTERVAL_MS);
    return () => {
      controller.abort();
      window.clearTimeout(timer);
    };
  }, [needsLoad, householdId, documentId, extraction, update]);

  async function start() {
    setStarting(true);
    setError(null);
    setOpen(true);
    try {
      update(await documentsApi.startExtraction(householdId, documentId));
    } catch (err) {
      setError(errorMessage(err, "Nepavyko paleisti duomenų ištraukimo."));
    } finally {
      setStarting(false);
    }
  }

  if (!enabled && status === null) return null;

  return (
    <div className="grid gap-2 pl-7">
      <div className="flex flex-wrap items-center gap-2 text-muted-foreground">
        {status === null ? (
          <Button variant="outline" size="sm" disabled={starting} onClick={() => void start()}>
            <Sparkles />
            {starting ? "Paleidžiama…" : "Ištraukti duomenis"}
          </Button>
        ) : (
          <>
            <button type="button" className="hover:underline" onClick={() => setOpen((o) => !o)}>
              <Sparkles className="mr-1 inline size-3.5" />
              {STATUS_LABELS[status]}
              {status === "Completed" && (open ? " · slėpti" : " · rodyti")}
            </button>
            {enabled && !inProgress && (
              <Button variant="ghost" size="sm" disabled={starting} onClick={() => void start()}>
                <RefreshCw />
                Iš naujo
              </Button>
            )}
          </>
        )}
      </div>

      {error && <Alert variant="destructive">{error}</Alert>}
      {open && extraction?.status === "Failed" && extraction.error && (
        <Alert variant="destructive">{extraction.error}</Alert>
      )}
      {open && extraction?.status === "Completed" && extraction.result && (
        <ExtractionResultView category={extraction.category} result={extraction.result} />
      )}
    </div>
  );
}
