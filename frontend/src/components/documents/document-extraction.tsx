"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { AlertTriangle, ClipboardCheck, RefreshCw, Sparkles, X } from "lucide-react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  ApiError,
  documentsApi,
  type ContractCategory,
  type DocumentExtraction,
  type ExtractionResult,
  type ExtractionStatus,
  type VerificationStatus,
} from "@/lib/api";
import { formatDateTime } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { CONFIDENCE_LABELS, formatFieldValue, getValue, sectionsFor } from "@/lib/extraction/fields";
import { cn } from "@/lib/utils";
import { ExtractionBadge } from "./extraction-badge";

const POLL_INTERVAL_MS = 2000;

/** Ištraukti (ar patvirtinti) duomenys skaitymui; abejotini laukai pažymimi. */
function ExtractionResultView({
  category,
  result,
  uncertain,
}: {
  category: ContractCategory;
  result: ExtractionResult;
  uncertain: Set<string>;
}) {
  return (
    <div className="grid gap-3">
      {!result.matchesCategory && (
        <Alert variant="destructive">Panašu, kad dokumentas ne apie šią paslaugą – patikrinkite duomenis.</Alert>
      )}
      <div className="grid gap-3 sm:grid-cols-2">
        {sectionsFor(category)
          .filter((s) => s.title !== "Pastabos")
          .map((section) => {
            const rows = section.fields
              .map((f) => ({ field: f, value: formatFieldValue(f, getValue(result, f.path)) }))
              .filter((r) => r.value !== null);
            if (rows.length === 0) return null;
            return (
              <div key={section.title} className="grid content-start gap-1">
                <div className="text-xs font-medium uppercase tracking-wide text-muted-foreground">{section.title}</div>
                <dl className="grid grid-cols-[minmax(8rem,auto)_1fr] gap-x-4 gap-y-0.5">
                  {rows.map(({ field, value }) => (
                    <div key={field.path} className="contents">
                      <dt className="text-muted-foreground">{field.label}</dt>
                      <dd className={cn(uncertain.has(field.path) && "text-amber-700 dark:text-amber-400")}>
                        {value}
                        {uncertain.has(field.path) && (
                          <AlertTriangle className="ml-1 inline size-3" aria-label="AI abejoja šia reikšme" />
                        )}
                      </dd>
                    </div>
                  ))}
                </dl>
              </div>
            );
          })}
      </div>
      {result.notes && <p className="text-muted-foreground">{result.notes}</p>}
    </div>
  );
}

interface DocumentExtractionPanelProps {
  householdId: string;
  documentId: string;
  /** Pradinė būsena iš dokumentų sąrašo (null – nepaleistas). */
  initialStatus: ExtractionStatus | null;
  initialVerification: VerificationStatus | null;
  /** AI ištraukimas įjungtas serveryje. */
  enabled: boolean;
}

/** Dokumento AI duomenų ištraukimas: paleidimas, būsenos sekimas, rezultatas ir nuoroda į patikrą. */
export function DocumentExtractionPanel({
  householdId,
  documentId,
  initialStatus,
  initialVerification,
  enabled,
}: DocumentExtractionPanelProps) {
  const [extraction, setExtraction] = useState<DocumentExtraction | null>(null);
  const [status, setStatus] = useState<ExtractionStatus | null>(initialStatus);
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const update = useCallback((e: DocumentExtraction) => {
    setExtraction(e);
    setStatus(e.status);
  }, []);

  const inProgress = status === "Pending" || status === "Processing";
  // Kol apdorojama – būsena tikrinama ir nesuskleidus (kad vartotojas matytų pabaigą ir klaidas).
  const needsLoad = status !== null && (inProgress || (open && extraction === null));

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

  async function run(action: () => Promise<DocumentExtraction>, fallback: string) {
    setBusy(true);
    setError(null);
    try {
      update(await action());
    } catch (err) {
      setError(errorMessage(err, fallback));
    } finally {
      setBusy(false);
    }
  }

  const start = () => {
    setOpen(true);
    void run(() => documentsApi.startExtraction(householdId, documentId), "Nepavyko paleisti duomenų ištraukimo.");
  };

  if (!enabled && status === null) return null;

  const verification = extraction?.verificationStatus ?? initialVerification;
  const shown = extraction?.verifiedResult ?? extraction?.result ?? null;

  return (
    <div className="grid gap-2 pl-7">
      <div className="flex flex-wrap items-center gap-2 text-muted-foreground">
        {status === null ? (
          <Button variant="outline" size="sm" disabled={busy} onClick={start}>
            <Sparkles />
            {busy ? "Paleidžiama…" : "Ištraukti duomenis"}
          </Button>
        ) : (
          <>
            <Sparkles className="size-3.5" />
            <ExtractionBadge status={status} verificationStatus={verification} error={extraction?.error} />
            {status === "Completed" && (
              <button type="button" className="hover:underline" onClick={() => setOpen((o) => !o)}>
                {open ? "Slėpti duomenis" : "Rodyti duomenis"}
              </button>
            )}
            {status === "Completed" && (
              <Button asChild variant={verification === "Unverified" ? "default" : "ghost"} size="sm">
                <Link href={`/documents/${documentId}/review`}>
                  <ClipboardCheck />
                  {verification === "Unverified" ? "Tikrinti ir patvirtinti" : "Patikra"}
                </Link>
              </Button>
            )}
            {status === "Pending" && (
              <Button
                variant="ghost"
                size="sm"
                disabled={busy}
                onClick={() =>
                  void run(() => documentsApi.cancelExtraction(householdId, documentId), "Nepavyko atšaukti.")
                }
              >
                <X />
                Atšaukti
              </Button>
            )}
            {enabled && !inProgress && (
              <Button variant="ghost" size="sm" disabled={busy} onClick={start}>
                <RefreshCw />
                Iš naujo
              </Button>
            )}
          </>
        )}
      </div>

      {error && <Alert variant="destructive">{error}</Alert>}
      {extraction?.status === "Pending" && extraction.error && (
        <p className="text-sm text-muted-foreground">
          {extraction.error}
          {extraction.nextAttemptAt && ` Kitas bandymas ${formatDateTime(extraction.nextAttemptAt)}.`}
        </p>
      )}
      {extraction?.status === "Failed" && extraction.error && <Alert variant="destructive">{extraction.error}</Alert>}
      {open && extraction?.status === "Completed" && shown && (
        <>
          <ExtractionResultView
            category={extraction.category}
            result={shown}
            uncertain={new Set(extraction.verifiedResult ? [] : extraction.uncertainFields)}
          />
          <p className="text-xs text-muted-foreground">
            {extraction.verifiedResult
              ? "Rodomi jūsų patvirtinti duomenys."
              : `AI patikimumas: ${extraction.confidence ? CONFIDENCE_LABELS[extraction.confidence].toLowerCase() : "nežinomas"}. Duomenis ištraukė AI – patikrinkite juos prieš naudodami.`}
          </p>
        </>
      )}
    </div>
  );
}
