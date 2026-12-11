import type { Metadata } from "next";

import type { RecommendationOrigin, RecommendationStatus } from "@/lib/api";
import { AdminRecommendations } from "./admin-recommendations";

export const metadata: Metadata = { title: "Rekomendacijos" };

export default async function AdminRecommendationsPage({ searchParams }: PageProps<"/admin/recommendations">) {
  const { status, origin } = await searchParams;
  const s = status === "Draft" || status === "Sent" ? (status as RecommendationStatus) : undefined;
  const o = origin === "Admin" || origin === "Customer" ? (origin as RecommendationOrigin) : undefined;
  return <AdminRecommendations key={`${s}-${o}`} initialStatus={s} initialOrigin={o} />;
}
