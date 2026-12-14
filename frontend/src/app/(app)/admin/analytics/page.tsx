import type { Metadata } from "next";

import { AdminAnalyticsView } from "./admin-analytics";

export const metadata: Metadata = { title: "Analitika – administravimas" };

export default function AdminAnalyticsPage() {
  return <AdminAnalyticsView />;
}
