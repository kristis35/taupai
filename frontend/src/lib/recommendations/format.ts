import type { RecommendationOrigin, RecommendationStatus } from "@/lib/api";

export const RECOMMENDATION_ORIGIN_LABELS: Record<RecommendationOrigin, string> = {
  Customer: "Klientas pats",
  Admin: "Administratorius",
};

export const RECOMMENDATION_STATUS_LABELS: Record<RecommendationStatus, string> = {
  Draft: "Juodraštis",
  Sent: "Matoma klientui",
};
