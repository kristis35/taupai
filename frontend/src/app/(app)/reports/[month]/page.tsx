import type { Metadata } from "next";
import { Suspense } from "react";

import { ReportView } from "./report-view";

export const metadata: Metadata = { title: "Mėnesio ataskaita" };

export default function ReportPage({ params }: PageProps<"/reports/[month]">) {
  return (
    <Suspense fallback={<p className="text-muted-foreground">Kraunama…</p>}>
      {params.then(({ month }) => (
        <ReportView month={month} />
      ))}
    </Suspense>
  );
}
