import type { ContractStatus } from "@/lib/api";
import { STATUS_LABELS } from "@/lib/contracts/format";
import { cn } from "@/lib/utils";

const STYLES: Record<ContractStatus, string> = {
  Active: "border-emerald-600/30 bg-emerald-600/5 text-emerald-700 dark:text-emerald-400",
  ExpiringSoon: "border-amber-500/40 bg-amber-500/10 text-amber-700 dark:text-amber-400",
  Expired: "border-destructive/30 bg-destructive/5 text-destructive",
};

export function ContractStatusBadge({ status, className }: { status: ContractStatus; className?: string }) {
  return (
    <span
      className={cn(
        "inline-flex items-center rounded-full border px-2 py-0.5 text-xs font-medium whitespace-nowrap",
        STYLES[status],
        className,
      )}
    >
      {STATUS_LABELS[status]}
    </span>
  );
}
