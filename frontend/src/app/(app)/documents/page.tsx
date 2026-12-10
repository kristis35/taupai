import type { Metadata } from "next";

import { DocumentJobs } from "./document-jobs";

export const metadata: Metadata = { title: "Dokumentai" };

export default function DocumentsPage() {
  return <DocumentJobs />;
}
