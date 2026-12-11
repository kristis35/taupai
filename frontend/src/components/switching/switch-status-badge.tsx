import type { SwitchRequestStatus } from "@/lib/api";
import { SWITCH_STATUS_LABELS } from "@/lib/switching/format";
import { cn } from "@/lib/utils";

const STYLES: Record<SwitchRequestStatus, string> = {
  New: "border-sky-600/30 bg-sky-600/5 text-sky-700 dark:text-sky-400",
  Reviewing: "border-violet-600/30 bg-violet-600/5 text-violet-700 dark:text-violet-400",
  AwaitingCustomer: "border-amber-500/40 bg-amber-500/10 text-amber-700 dark:text-amber-400",
  InProgress: "border-blue-600/30 bg-blue-600/5 text-blue-700 dark:text-blue-400",
  Completed: "border-emerald-600/30 bg-emerald-600/5 text-emerald-700 dark:text-emerald-400",
  Cancelled: "border-muted-foreground/30 bg-muted text-muted-foreground",
};

export function SwitchStatusBadge({
  status,
  className,
  admin,
}: {
  status: SwitchRequestStatus;
  className?: string;
  /** Administratoriaus puslapiuose – „Laukiama kliento atsakymo“. */
  admin?: boolean;
}) {
  return (
    <span
      className={cn(
        "inline-flex items-center rounded-full border px-2 py-0.5 text-xs font-medium whitespace-nowrap",
        STYLES[status],
        className,
      )}
    >
      {admin && status === "AwaitingCustomer" ? "Laukiama kliento atsakymo" : SWITCH_STATUS_LABELS[status]}
    </span>
  );
}
