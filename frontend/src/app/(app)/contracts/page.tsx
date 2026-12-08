import type { Metadata } from "next";

import { ContractList } from "./contract-list";

export const metadata: Metadata = { title: "Sutartys" };

export default function ContractsPage() {
  return <ContractList />;
}
