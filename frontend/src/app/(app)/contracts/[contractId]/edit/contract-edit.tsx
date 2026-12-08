"use client";

import Link from "next/link";
import { ArrowLeft } from "lucide-react";

import { ContractForm } from "@/components/contracts/contract-form";
import { Alert } from "@/components/ui/alert";
import { ContractNotFound } from "../contract-not-found";
import { useContract } from "../use-contract";

export function ContractEdit({ contractId }: { contractId: string }) {
  const state = useContract(contractId);

  if (state.kind === "loading") return <p className="text-muted-foreground">Kraunama…</p>;
  if (state.kind === "notFound") return <ContractNotFound />;
  if (state.kind === "error") return <Alert variant="destructive">{state.message}</Alert>;

  const { contract } = state.detail;
  return (
    <div className="grid gap-6">
      <div className="grid gap-2">
        <Link
          href={`/contracts/${contract.id}`}
          className="inline-flex w-fit items-center gap-1 text-sm text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="size-4" />
          {contract.providerName}
        </Link>
        <h1 className="text-2xl font-semibold tracking-tight">Redaguoti sutartį</h1>
      </div>
      <ContractForm contract={contract} />
    </div>
  );
}
