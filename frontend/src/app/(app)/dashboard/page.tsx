import type { Metadata } from "next";

import { DashboardOverview } from "./dashboard-overview";

export const metadata: Metadata = { title: "Apžvalga" };

export default function DashboardPage() {
  return <DashboardOverview />;
}
