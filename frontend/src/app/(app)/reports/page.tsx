import type { Metadata } from "next";

import { ReportList } from "./report-list";

export const metadata: Metadata = { title: "Mėnesio ataskaitos" };

export default function ReportsPage() {
  return <ReportList />;
}
