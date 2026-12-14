import type { InvoiceStatus } from "@/lib/api";
import { INVOICE_STATUS_LABELS } from "@/lib/next/format";
import { cn } from "@/lib/utils";

const STYLES: Record<InvoiceStatus, string> = {
  Issued: "border-sky-600/30 bg-sky-600/5 text-sky-700 dark:text-sky-400",
  Paid: "border-emerald-600/30 bg-emerald-600/5 text-emerald-700 dark:text-emerald-400",
  Cancelled: "border-muted-foreground/30 bg-muted text-muted-foreground",
};

export function InvoiceStatusBadge({ status, overdue }: { status: InvoiceStatus; overdue?: boolean }) {
  const late = overdue && status === "Issued";
  return (
    <span
      className={cn(
        "inline-flex items-center rounded-full border px-2 py-0.5 text-xs font-medium whitespace-nowrap",
        late ? "border-amber-500/40 bg-amber-500/10 text-amber-700 dark:text-amber-400" : STYLES[status],
      )}
    >
      {late ? "Vėluoja apmokėti" : INVOICE_STATUS_LABELS[status]}
    </span>
  );
}
