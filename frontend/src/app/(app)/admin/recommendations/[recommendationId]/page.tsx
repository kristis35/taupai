import type { Metadata } from "next";
import { Suspense } from "react";

import { AdminRecommendationEditor } from "./admin-recommendation-editor";

export const metadata: Metadata = { title: "Rekomendacija" };

export default function AdminRecommendationPage({ params }: PageProps<"/admin/recommendations/[recommendationId]">) {
  return (
    <Suspense fallback={<p className="text-muted-foreground">Kraunama…</p>}>
      {params.then(({ recommendationId }) => (
        <AdminRecommendationEditor recommendationId={recommendationId} />
      ))}
    </Suspense>
  );
}
