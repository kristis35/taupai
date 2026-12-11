import type { RecommendationStatus } from "@/lib/api";
import { RECOMMENDATION_STATUS_LABELS } from "@/lib/recommendations/format";
import { cn } from "@/lib/utils";

const STYLES: Record<RecommendationStatus, string> = {
  Draft: "border-amber-500/40 bg-amber-500/10 text-amber-700 dark:text-amber-400",
  Sent: "border-emerald-600/30 bg-emerald-600/5 text-emerald-700 dark:text-emerald-400",
};

export function RecommendationStatusBadge({ status, className }: { status: RecommendationStatus; className?: string }) {
  return (
    <span
      className={cn(
        "inline-flex items-center rounded-full border px-2 py-0.5 text-xs font-medium whitespace-nowrap",
        STYLES[status],
        className,
      )}
    >
      {RECOMMENDATION_STATUS_LABELS[status]}
    </span>
  );
}
