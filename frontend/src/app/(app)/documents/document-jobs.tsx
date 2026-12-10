"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { AlertTriangle, ClipboardCheck, RefreshCw, X } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { ExtractionBadge } from "@/components/documents/extraction-badge";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { documentsApi, type DocumentExtractionSummary } from "@/lib/api";
import { CATEGORY_LABELS, DOCUMENT_TYPE_LABELS, formatDateTime } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

const POLL_INTERVAL_MS = 3000;

/** Namų ūkio dokumentų AI apdorojimo užduotys: būsena, klaidos ir laukiantys patikros. */
export function DocumentJobs() {
  const { user } = useAuth();
  const householdId = user?.householdId;
  const [jobs, setJobs] = useState<DocumentExtractionSummary[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);

  const [version, setVersion] = useState(0);

  useEffect(() => {
    if (!householdId) return;
    const controller = new AbortController();
    documentsApi.extractions(householdId, controller.signal).then(setJobs, (e) => {
      if (!controller.signal.aborted) setError(errorMessage(e, "Nepavyko įkelti dokumentų."));
    });
    return () => controller.abort();
  }, [householdId, version]);

  // Kol yra apdorojamų dokumentų – sąrašas atnaujinamas periodiškai.
  const active = jobs?.some((j) => j.status === "Pending" || j.status === "Processing") ?? false;
  useEffect(() => {
    if (!active) return;
    const timer = window.setTimeout(() => setVersion((v) => v + 1), POLL_INTERVAL_MS);
    return () => window.clearTimeout(timer);
  }, [active, jobs]);

  async function act(job: DocumentExtractionSummary, action: "retry" | "cancel") {
    if (!householdId) return;
    setBusyId(job.documentId);
    setError(null);
    try {
      if (action === "retry") await documentsApi.startExtraction(householdId, job.documentId, job.category);
      else await documentsApi.cancelExtraction(householdId, job.documentId);
      setVersion((v) => v + 1);
    } catch (e) {
      setError(errorMessage(e, action === "retry" ? "Nepavyko paleisti apdorojimo." : "Nepavyko atšaukti."));
    } finally {
      setBusyId(null);
    }
  }

  const toReview = jobs?.filter((j) => j.needsReview) ?? [];

  return (
    <div className="grid gap-6">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">Dokumentai</h1>
        <p className="text-muted-foreground">
          Sąskaitos ir sutartys, iš kurių AI ištraukė duomenis. Prieš naudojant duomenis, juos reikia patikrinti.
        </p>
      </div>

      {error && <Alert variant="destructive">{error}</Alert>}
      {toReview.length > 0 && (
        <Alert>
          <ClipboardCheck className="mr-1 inline size-4" />
          Patikros laukia dokumentų: {toReview.length}.
        </Alert>
      )}

      <Card>
        <CardHeader>
          <CardTitle>Apdorojimas ir patikra</CardTitle>
          <CardDescription>
            Nepavykus dėl laikinos AI paslaugos klaidos, apdorojimas automatiškai kartojamas.
          </CardDescription>
        </CardHeader>
        <CardContent>
          {jobs === null ? (
            <p className="text-sm text-muted-foreground">Kraunama…</p>
          ) : jobs.length === 0 ? (
            <p className="text-sm text-muted-foreground">
              Duomenų dar neištraukėte nė iš vieno dokumento. Įkelkite sąskaitą sutarties puslapyje ir spauskite
              „Ištraukti duomenis“.
            </p>
          ) : (
            <ul className="divide-y text-sm">
              {jobs.map((job) => {
                const busy = busyId === job.documentId;
                return (
                  <li key={job.documentId} className="flex flex-wrap items-center gap-3 py-3">
                    <div className="min-w-0 flex-1">
                      <div className="flex flex-wrap items-center gap-2">
                        <Link
                          href={`/documents/${job.documentId}/review`}
                          className="truncate font-medium hover:underline"
                        >
                          {job.fileName}
                        </Link>
                        <ExtractionBadge
                          status={job.status}
                          verificationStatus={job.verificationStatus}
                          error={job.error}
                        />
                        {job.needsReview && job.uncertainFieldCount > 0 && (
                          <span className="inline-flex items-center gap-1 text-xs text-amber-700 dark:text-amber-400">
                            <AlertTriangle className="size-3" />
                            Abejotinų laukų: {job.uncertainFieldCount}
                          </span>
                        )}
                      </div>
                      <div className="text-muted-foreground">
                        {[
                          DOCUMENT_TYPE_LABELS[job.documentType],
                          CATEGORY_LABELS[job.category],
                          job.contractProviderName,
                          formatDateTime(job.updatedAt),
                        ]
                          .filter(Boolean)
                          .join(" · ")}
                      </div>
                      {job.error && (job.status === "Failed" || job.status === "Pending") && (
                        <div className={job.status === "Failed" ? "text-destructive" : "text-muted-foreground"}>
                          {job.error}
                          {job.status === "Pending" &&
                            job.nextAttemptAt &&
                            ` Kitas bandymas ${formatDateTime(job.nextAttemptAt)}.`}
                        </div>
                      )}
                    </div>
                    <div className="flex shrink-0 gap-2">
                      {job.status === "Completed" && (
                        <Button asChild size="sm" variant={job.needsReview ? "default" : "outline"}>
                          <Link href={`/documents/${job.documentId}/review`}>
                            {job.needsReview ? "Tikrinti" : "Peržiūrėti"}
                          </Link>
                        </Button>
                      )}
                      {job.status === "Failed" && (
                        <Button size="sm" variant="outline" disabled={busy} onClick={() => void act(job, "retry")}>
                          <RefreshCw />
                          Bandyti dar kartą
                        </Button>
                      )}
                      {job.status === "Pending" && (
                        <Button size="sm" variant="ghost" disabled={busy} onClick={() => void act(job, "cancel")}>
                          <X />
                          Atšaukti
                        </Button>
                      )}
                    </div>
                  </li>
                );
              })}
            </ul>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
