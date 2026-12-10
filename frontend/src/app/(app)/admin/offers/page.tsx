import type { Metadata } from "next";

import { AdminOffers } from "./admin-offers";

export const metadata: Metadata = { title: "Pasiūlymai" };

export default function AdminOffersPage() {
  return <AdminOffers />;
}
