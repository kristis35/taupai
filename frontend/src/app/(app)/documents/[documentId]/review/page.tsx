import type { Metadata } from "next";
import { Suspense } from "react";

import { ExtractionReview } from "./extraction-review";

export const metadata: Metadata = { title: "Duomenų patikra" };

export default function ExtractionReviewPage({ params }: PageProps<"/documents/[documentId]/review">) {
  return (
    <Suspense fallback={<p className="text-muted-foreground">Kraunama…</p>}>
      {params.then(({ documentId }) => (
        <ExtractionReview documentId={documentId} />
      ))}
    </Suspense>
  );
}
