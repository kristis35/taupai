import type { Metadata } from "next";

import { PriceSourcesAdmin } from "./price-sources-admin";

export const metadata: Metadata = { title: "Kainų šaltiniai – administravimas" };

export default function PriceSourcesPage() {
  return <PriceSourcesAdmin />;
}
