import type { ExtractionStatus, VerificationStatus } from "@/lib/api";
import { cn } from "@/lib/utils";

type Tone = "muted" | "warning" | "success" | "danger";

const TONES: Record<Tone, string> = {
  muted: "border-border bg-muted text-muted-foreground",
  warning: "border-amber-500/40 bg-amber-500/10 text-amber-700 dark:text-amber-400",
  success: "border-emerald-600/30 bg-emerald-600/5 text-emerald-700 dark:text-emerald-400",
  danger: "border-destructive/30 bg-destructive/5 text-destructive",
};

export interface ExtractionStateInput {
  status: ExtractionStatus;
  verificationStatus: VerificationStatus | null;
  /** Pakartojimo laukianti užduotis turi paskutinę klaidą. */
  error?: string | null;
}

/** Bendra apdorojimo ir patikros būsena vienu žodžiu. */
export function extractionState({ status, verificationStatus, error }: ExtractionStateInput): {
  label: string;
  tone: Tone;
} {
  switch (status) {
    case "Pending":
      return error ? { label: "Bandoma dar kartą", tone: "warning" } : { label: "Laukia eilėje", tone: "muted" };
    case "Processing":
      return { label: "Apdorojama", tone: "muted" };
    case "Failed":
      return { label: "Nepavyko", tone: "danger" };
  }
  switch (verificationStatus) {
    case "Confirmed":
      return { label: "Patvirtinta", tone: "success" };
    case "Corrected":
      return { label: "Pataisyta", tone: "success" };
    case "Rejected":
      return { label: "Atmesta", tone: "danger" };
    default:
      return { label: "Laukia patikros", tone: "warning" };
  }
}

export function ExtractionBadge({ className, ...input }: ExtractionStateInput & { className?: string }) {
  const { label, tone } = extractionState(input);
  return (
    <span
      className={cn(
        "inline-flex items-center rounded-full border px-2 py-0.5 text-xs font-medium whitespace-nowrap",
        TONES[tone],
        className,
      )}
    >
      {label}
    </span>
  );
}
