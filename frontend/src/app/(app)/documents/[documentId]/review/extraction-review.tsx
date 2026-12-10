"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { AlertTriangle, ArrowLeft, Check, RefreshCw, RotateCcw, X } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { DocumentViewer } from "@/components/documents/document-preview";
import { ExtractionBadge } from "@/components/documents/extraction-badge";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import {
  ApiError,
  contractsApi,
  documentsApi,
  type Contract,
  type ContractDocument,
  type ContractField,
  type DocumentExtraction,
  type ExtractionResult,
} from "@/lib/api";
import { CATEGORY_LABELS, DOCUMENT_TYPE_LABELS, formatDateTime } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import {
  CONFIDENCE_LABELS,
  CONTRACT_FIELDS,
  ENUM_LABELS,
  fieldLabel,
  formatContractValue,
  fromFormValues,
  getValue,
  isChanged,
  sectionsFor,
  toFormValues,
  type FieldSpec,
  type FormValues,
  type Unit,
} from "@/lib/extraction/fields";
import { cn } from "@/lib/utils";

const POLL_INTERVAL_MS = 2000;

const UNIT_SUFFIX: Record<Unit, string> = {
  eur: "€",
  eurPerKwh: "€/kWh",
  kwh: "kWh",
  gb: "GB",
  mbps: "Mb/s",
  min: "min.",
  months: "mėn.",
  days: "d.",
};

type LoadState =
  | { kind: "loading" }
  | { kind: "notFound" }
  | { kind: "error"; message: string }
  | { kind: "loaded"; document: ContractDocument; extraction: DocumentExtraction };

/** AI ištrauktų duomenų patikra: dokumentas šalia formos, kurioje vartotojas patvirtina ar pataiso reikšmes. */
export function ExtractionReview({ documentId }: { documentId: string }) {
  const { user } = useAuth();
  const householdId = user?.householdId;
  const [state, setState] = useState<LoadState>({ kind: "loading" });

  const [version, setVersion] = useState(0);

  useEffect(() => {
    if (!householdId) return;
    const controller = new AbortController();
    Promise.all([
      documentsApi.get(householdId, documentId),
      documentsApi.extraction(householdId, documentId, controller.signal),
    ]).then(
      ([document, extraction]) => setState({ kind: "loaded", document, extraction }),
      (e) => {
        if (controller.signal.aborted) return;
        setState(
          e instanceof ApiError && e.status === 404
            ? { kind: "notFound" }
            : { kind: "error", message: errorMessage(e, "Nepavyko įkelti dokumento duomenų.") },
        );
      },
    );
    return () => controller.abort();
  }, [householdId, documentId, version]);

  // Kol dokumentas apdorojamas – būsena tikrinama periodiškai.
  const inProgress =
    state.kind === "loaded" && (state.extraction.status === "Pending" || state.extraction.status === "Processing");
  useEffect(() => {
    if (!inProgress) return;
    const timer = window.setTimeout(() => setVersion((v) => v + 1), POLL_INTERVAL_MS);
    return () => window.clearTimeout(timer);
  }, [inProgress, state]);

  if (state.kind === "loading") return <p className="text-muted-foreground">Kraunama…</p>;
  if (state.kind === "notFound")
    return (
      <div className="grid gap-4">
        <BackLink />
        <Alert>Dokumentas nerastas arba jo duomenys dar nebuvo ištraukti.</Alert>
      </div>
    );
  if (state.kind === "error") return <Alert variant="destructive">{state.message}</Alert>;

  const { document, extraction } = state;
  const update = (e: DocumentExtraction) => setState({ kind: "loaded", document, extraction: e });

  return (
    <div className="grid gap-6">
      <div className="grid gap-2">
        <BackLink contractId={document.contractId} />
        <div className="flex flex-wrap items-center gap-3">
          <h1 className="text-2xl font-semibold tracking-tight">Duomenų patikra</h1>
          <ExtractionBadge
            status={extraction.status}
            verificationStatus={extraction.verificationStatus}
            error={extraction.error}
          />
        </div>
        <p className="text-muted-foreground">
          {document.fileName} · {DOCUMENT_TYPE_LABELS[document.type]} · {CATEGORY_LABELS[extraction.category]}
        </p>
      </div>

      <div className="grid items-start gap-6 lg:grid-cols-2">
        <div className="lg:sticky lg:top-4">
          {householdId && <DocumentViewer householdId={householdId} document={document} heightClass="h-[75vh]" />}
        </div>
        {extraction.status === "Completed" && extraction.result && householdId ? (
          <ReviewForm
            key={extraction.completedAt}
            householdId={householdId}
            extraction={extraction}
            result={extraction.result}
            onSaved={update}
          />
        ) : (
          householdId && <ProcessingState householdId={householdId} extraction={extraction} onChange={update} />
        )}
      </div>
    </div>
  );
}

function BackLink({ contractId }: { contractId?: string | null }) {
  return (
    <Link
      href={contractId ? `/contracts/${contractId}` : "/documents"}
      className="inline-flex w-fit items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
    >
      <ArrowLeft className="size-4" />
      {contractId ? "Sutartis" : "Dokumentai"}
    </Link>
  );
}

/** Dar neapdorota arba nepavyko: būsena, klaida ir veiksmai. */
function ProcessingState({
  householdId,
  extraction,
  onChange,
}: {
  householdId: string;
  extraction: DocumentExtraction;
  onChange: (e: DocumentExtraction) => void;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function run(action: () => Promise<DocumentExtraction>, fallback: string) {
    setBusy(true);
    setError(null);
    try {
      onChange(await action());
    } catch (e) {
      setError(errorMessage(e, fallback));
    } finally {
      setBusy(false);
    }
  }

  const retrying = extraction.status === "Pending" && extraction.error;
  return (
    <Card>
      <CardHeader>
        <CardTitle>
          {extraction.status === "Failed" ? "Duomenų ištraukti nepavyko" : "Dokumentas apdorojamas"}
        </CardTitle>
        <CardDescription>
          {extraction.status === "Failed"
            ? "Galite bandyti dar kartą arba suvesti duomenis į sutartį patys."
            : "AI skaito dokumentą – tai paprastai užtrunka iki minutės. Puslapis atsinaujins pats."}
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-3">
        {extraction.error && (
          <Alert variant={extraction.status === "Failed" ? "destructive" : "default"}>
            {extraction.error}
            {retrying && extraction.nextAttemptAt && (
              <>
                {" "}
                Kitas bandymas {formatDateTime(extraction.nextAttemptAt)} ({extraction.attempts + 1} iš{" "}
                {extraction.maxAttempts}).
              </>
            )}
          </Alert>
        )}
        {error && <Alert variant="destructive">{error}</Alert>}
        <div className="flex flex-wrap gap-2">
          {extraction.status === "Failed" && (
            <Button
              disabled={busy}
              onClick={() =>
                void run(
                  () => documentsApi.startExtraction(householdId, extraction.documentId, extraction.category),
                  "Nepavyko paleisti apdorojimo.",
                )
              }
            >
              <RefreshCw />
              Bandyti dar kartą
            </Button>
          )}
          {extraction.status === "Pending" && (
            <Button
              variant="outline"
              disabled={busy}
              onClick={() =>
                void run(() => documentsApi.cancelExtraction(householdId, extraction.documentId), "Nepavyko atšaukti.")
              }
            >
              <X />
              Atšaukti
            </Button>
          )}
        </div>
      </CardContent>
    </Card>
  );
}

interface ReviewFormProps {
  householdId: string;
  extraction: DocumentExtraction;
  result: ExtractionResult;
  onSaved: (e: DocumentExtraction) => void;
}

function ReviewForm({ householdId, extraction, result, onSaved }: ReviewFormProps) {
  const category = extraction.category;
  const sections = useMemo(() => sectionsFor(category), [category]);
  const uncertain = useMemo(() => new Set(extraction.uncertainFields), [extraction.uncertainFields]);
  const [values, setValues] = useState<FormValues>(() => toFormValues(category, extraction.verifiedResult ?? result));
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [saved, setSaved] = useState<string | null>(null);

  const [contract, setContract] = useState<Contract | null>(null);
  const [contractVersion, setContractVersion] = useState(0);
  const [applyFields, setApplyFields] = useState<Set<ContractField> | null>(null);

  useEffect(() => {
    if (!extraction.contractId) return;
    let active = true;
    contractsApi.get(householdId, extraction.contractId).then(
      (d) => active && setContract(d.contract),
      () => active && setContract(null),
    );
    return () => {
      active = false;
    };
  }, [householdId, extraction.contractId, contractVersion]);

  const parsed = useMemo(() => fromFormValues(category, values), [category, values]);
  const proposed = parsed.ok ? parsed.result : null;

  // Sutarties laukai: siūloma atnaujinti tuos, kurių reikšmė dokumente yra ir skiriasi nuo sutarties.
  const contractRows = useMemo(() => {
    if (!contract) return [];
    return CONTRACT_FIELDS.map((spec) => {
      const next = proposed ? getValue(proposed, spec.path) : null;
      const current = spec.current(contract);
      const differs =
        next !== null &&
        (typeof next === "string"
          ? next.trim().toLowerCase() !==
            String(current ?? "")
              .trim()
              .toLowerCase()
          : next !== current);
      return { spec, current, next, differs };
    });
  }, [contract, proposed]);
  const selected = applyFields ?? new Set(contractRows.filter((r) => r.differs).map((r) => r.spec.field));

  const changedPaths = sections
    .flatMap((s) => s.fields)
    .filter((f) => isChanged(f, values[f.path] ?? "", result))
    .map((f) => f.path);

  function setValue(path: string, value: string) {
    setValues((v) => ({ ...v, [path]: value }));
    setErrors((current) => {
      const next = { ...current };
      delete next[path];
      return next;
    });
    setSaved(null);
  }

  function toggleApply(field: ContractField, on: boolean) {
    const next = new Set(selected);
    if (on) next.add(field);
    else next.delete(field);
    setApplyFields(next);
  }

  async function onConfirm(e: React.FormEvent) {
    e.preventDefault();
    if (!parsed.ok) {
      setErrors(parsed.errors);
      setError("Patikrinkite pažymėtus laukus.");
      return;
    }
    const apply = contractRows.filter((r) => r.next !== null && selected.has(r.spec.field)).map((r) => r.spec.field);
    setSaving(true);
    setError(null);
    try {
      const updated = await documentsApi.reviewExtraction(householdId, extraction.documentId, {
        action: "Confirm",
        result: parsed.result,
        applyToContract: apply,
      });
      setSaved(
        apply.length > 0
          ? `Duomenys patvirtinti, sutartyje atnaujinta laukų: ${apply.length}.`
          : "Duomenys patvirtinti.",
      );
      onSaved(updated);
      if (apply.length > 0) {
        setApplyFields(null);
        setContractVersion((v) => v + 1);
      }
    } catch (err) {
      setError(errorMessage(err, "Nepavyko išsaugoti patikros."));
    } finally {
      setSaving(false);
    }
  }

  async function onReject() {
    if (!window.confirm("Pažymėti, kad AI ištraukti duomenys netinkami? Jie nebus naudojami.")) return;
    setSaving(true);
    setError(null);
    try {
      onSaved(await documentsApi.reviewExtraction(householdId, extraction.documentId, { action: "Reject" }));
    } catch (err) {
      setError(errorMessage(err, "Nepavyko išsaugoti patikros."));
    } finally {
      setSaving(false);
    }
  }

  const verified = extraction.verificationStatus !== "Unverified";

  return (
    <form onSubmit={(e) => void onConfirm(e)} className="grid gap-4" noValidate>
      <Card className="gap-3 py-4">
        <CardContent className="grid gap-2 text-sm">
          <div className="flex flex-wrap gap-x-6 gap-y-1">
            <span>
              <span className="text-muted-foreground">AI patikimumas: </span>
              <span className={cn("font-medium", extraction.confidence === "Low" && "text-destructive")}>
                {extraction.confidence ? CONFIDENCE_LABELS[extraction.confidence] : "—"}
              </span>
            </span>
            <span>
              <span className="text-muted-foreground">Abejotinų laukų: </span>
              <span className="font-medium">{extraction.uncertainFields.length}</span>
            </span>
            <span className="text-muted-foreground">
              {extraction.textSource === "File" ? "AI skaitė patį failą" : "AI skaitė PDF tekstą"}
            </span>
          </div>
          {verified && extraction.verifiedAt && (
            <p className="text-muted-foreground">
              {extraction.verificationStatus === "Rejected" ? "Atmesta" : "Patvirtinta"}{" "}
              {formatDateTime(extraction.verifiedAt)}
              {extraction.verifiedBy && ` (${extraction.verifiedBy})`}
              {extraction.correctedFields.length > 0 &&
                ` · pataisyta: ${extraction.correctedFields.map((p) => fieldLabel(category, p)).join(", ")}`}
              {extraction.appliedToContractAt && " · perkelta į sutartį"}.
            </p>
          )}
          {!verified && (
            <p className="text-muted-foreground">
              Palyginkite reikšmes su dokumentu. Geltonai pažymėtais laukais AI nėra tikras – patikrinkite juos
              pirmiausia.
            </p>
          )}
        </CardContent>
      </Card>

      {values.matchesCategory === "false" && (
        <Alert variant="destructive">
          <AlertTriangle className="mr-1 inline size-4" />
          Panašu, kad dokumentas ne apie {CATEGORY_LABELS[category].toLowerCase()} – patikrinkite, ar įkeltas tinkamas
          failas.
        </Alert>
      )}

      {sections.map((section) => (
        <Card key={section.title} className="gap-4 py-4">
          <CardHeader>
            <CardTitle className="text-base">{section.title}</CardTitle>
          </CardHeader>
          <CardContent className="grid gap-4 sm:grid-cols-2">
            {section.title === "Bendra" && (
              <label className="flex items-center gap-2 text-sm sm:col-span-2">
                <input
                  type="checkbox"
                  className="size-4"
                  checked={values.matchesCategory === "true"}
                  onChange={(e) => setValue("matchesCategory", String(e.target.checked))}
                />
                Dokumentas apie paslaugą „{CATEGORY_LABELS[category]}“
              </label>
            )}
            {section.fields.map((field) => (
              <ReviewField
                key={field.path}
                field={field}
                value={values[field.path] ?? ""}
                aiValue={getValue(result, field.path)}
                uncertain={uncertain.has(field.path)}
                changed={changedPaths.includes(field.path)}
                error={errors[field.path]}
                onChange={(v) => setValue(field.path, v)}
              />
            ))}
          </CardContent>
        </Card>
      ))}

      {contract && contractRows.length > 0 && (
        <Card className="gap-4 py-4">
          <CardHeader>
            <CardTitle className="text-base">Atnaujinti sutartį</CardTitle>
            <CardDescription>
              Pažymėkite, kuriuos sutarties „{contract.providerName}“ duomenis pakeisti patvirtintomis reikšmėmis.
            </CardDescription>
          </CardHeader>
          <CardContent>
            <table className="w-full text-sm">
              <thead className="text-left text-muted-foreground">
                <tr>
                  <th className="w-8 pb-2" />
                  <th className="pb-2 font-normal">Laukas</th>
                  <th className="pb-2 font-normal">Dabar sutartyje</th>
                  <th className="pb-2 font-normal">Iš dokumento</th>
                </tr>
              </thead>
              <tbody className="divide-y">
                {contractRows.map(({ spec, current, next, differs }) => (
                  <tr key={spec.field} className={cn(!differs && "text-muted-foreground")}>
                    <td className="py-1.5">
                      <input
                        type="checkbox"
                        className="size-4"
                        aria-label={`Atnaujinti: ${spec.label}`}
                        disabled={next === null}
                        checked={next !== null && selected.has(spec.field)}
                        onChange={(e) => toggleApply(spec.field, e.target.checked)}
                      />
                    </td>
                    <td className="py-1.5">{spec.label}</td>
                    <td className="py-1.5">{formatContractValue(spec, current)}</td>
                    <td className={cn("py-1.5", differs && "font-medium")}>{formatContractValue(spec, next)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </CardContent>
        </Card>
      )}

      {error && <Alert variant="destructive">{error}</Alert>}
      {saved && (
        <Alert variant="success">
          {saved}{" "}
          {extraction.contractId && (
            <Link href={`/contracts/${extraction.contractId}`} className="underline">
              Grįžti į sutartį
            </Link>
          )}
        </Alert>
      )}

      <div className="flex flex-wrap items-center justify-between gap-2">
        <Button type="button" variant="outline" disabled={saving} onClick={() => void onReject()}>
          <X />
          Duomenys netinkami
        </Button>
        <Button type="submit" disabled={saving}>
          <Check />
          {saving
            ? "Saugoma…"
            : changedPaths.length > 0
              ? `Išsaugoti pataisymus (${changedPaths.length})`
              : "Patvirtinti"}
        </Button>
      </div>
    </form>
  );
}

interface ReviewFieldProps {
  field: FieldSpec;
  value: string;
  aiValue: string | number | boolean | null;
  uncertain: boolean;
  changed: boolean;
  error?: string;
  onChange: (value: string) => void;
}

function ReviewField({ field, value, aiValue, uncertain, changed, error, onChange }: ReviewFieldProps) {
  const id = `field-${field.path}`;
  const suffix = field.unit ? UNIT_SUFFIX[field.unit] : null;
  const invalid = error ? true : undefined;
  const aiInput =
    aiValue === null ? "" : typeof aiValue === "number" ? String(aiValue).replace(".", ",") : String(aiValue);

  let control: React.ReactNode;
  if (field.kind === "bool") {
    control = (
      <Select id={id} value={value} onChange={(e) => onChange(e.target.value)} aria-invalid={invalid}>
        <option value="">Nežinoma</option>
        <option value="true">Taip</option>
        <option value="false">Ne</option>
      </Select>
    );
  } else if (field.kind === "enum") {
    control = (
      <Select id={id} value={value} onChange={(e) => onChange(e.target.value)} aria-invalid={invalid}>
        {!field.required && <option value="">—</option>}
        {field.options?.map((o) => (
          <option key={o} value={o}>
            {ENUM_LABELS[o] ?? o}
          </option>
        ))}
      </Select>
    );
  } else if (field.kind === "longtext") {
    control = (
      <Textarea id={id} value={value} rows={2} onChange={(e) => onChange(e.target.value)} aria-invalid={invalid} />
    );
  } else {
    control = (
      <div className="relative">
        <Input
          id={id}
          type={field.kind === "date" ? "date" : "text"}
          inputMode={field.kind === "number" ? "decimal" : field.kind === "integer" ? "numeric" : undefined}
          value={value}
          onChange={(e) => onChange(e.target.value)}
          aria-invalid={invalid}
          className={cn(suffix && "pr-14")}
        />
        {suffix && (
          <span className="pointer-events-none absolute inset-y-0 right-3 flex items-center text-xs text-muted-foreground">
            {suffix}
          </span>
        )}
      </div>
    );
  }

  return (
    <div
      className={cn(
        "grid content-start gap-1.5 rounded-md",
        (field.kind === "longtext" || field.path === "notes") && "sm:col-span-2",
        uncertain && !changed && "-m-1.5 bg-amber-500/10 p-1.5 ring-1 ring-amber-500/40",
      )}
    >
      <div className="flex min-h-5 items-center justify-between gap-2">
        <Label htmlFor={id}>{field.label}</Label>
        <div className="flex items-center gap-1 text-xs">
          {uncertain && !changed && (
            <span
              className="inline-flex items-center gap-1 text-amber-700 dark:text-amber-400"
              title="AI nėra tikras šia reikšme"
            >
              <AlertTriangle className="size-3" />
              Patikrinkite
            </span>
          )}
          {changed && (
            <>
              <span className="font-medium text-primary">Pataisyta</span>
              <button
                type="button"
                className="inline-flex items-center text-muted-foreground hover:text-foreground"
                title={`Grąžinti AI reikšmę${aiInput ? `: ${aiInput}` : ""}`}
                aria-label="Grąžinti AI reikšmę"
                onClick={() => onChange(aiInput)}
              >
                <RotateCcw className="size-3" />
              </button>
            </>
          )}
        </div>
      </div>
      {control}
      {error && <p className="text-xs text-destructive">{error}</p>}
    </div>
  );
}
