import type { Metadata } from "next";

import { PlanEditor } from "../plan-editor";

export const metadata: Metadata = { title: "Naujas pasiūlymas" };

export default function NewPlanPage() {
  return <PlanEditor planId={null} />;
}
