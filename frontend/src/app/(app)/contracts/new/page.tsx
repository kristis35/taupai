import type { Metadata } from "next";

import { ContractForm } from "@/components/contracts/contract-form";

export const metadata: Metadata = { title: "Nauja sutartis" };

export default function NewContractPage() {
  return (
    <div className="grid gap-6">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">Nauja sutartis</h1>
        <p className="text-muted-foreground">Įveskite duomenis iš sutarties ar paskutinės sąskaitos.</p>
      </div>
      <ContractForm />
    </div>
  );
}
