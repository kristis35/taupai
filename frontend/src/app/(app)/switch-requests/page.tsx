import type { Metadata } from "next";

import { SwitchRequestList } from "./switch-request-list";

export const metadata: Metadata = { title: "Keitimo užklausos" };

export default function SwitchRequestsPage() {
  return <SwitchRequestList />;
}
