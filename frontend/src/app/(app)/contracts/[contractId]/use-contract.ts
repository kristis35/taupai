"use client";

import { useEffect, useState } from "react";

import { useAuth } from "@/components/auth/auth-provider";
import { ApiError, contractsApi, type ContractDetail } from "@/lib/api";
import { errorMessage } from "@/lib/errors";

export type ContractState =
  | { kind: "loading" }
  | { kind: "notFound" }
  | { kind: "error"; message: string }
  | { kind: "loaded"; detail: ContractDetail };

/** Įkelia vieną namų ūkio sutartį (detaliai peržiūrai ar redagavimui). */
export function useContract(contractId: string): ContractState {
  const { user } = useAuth();
  const householdId = user?.householdId;
  const [state, setState] = useState<{ id: string; value: ContractState } | null>(null);

  useEffect(() => {
    if (!householdId) return;
    let cancelled = false;
    contractsApi.get(householdId, contractId).then(
      (detail) => !cancelled && setState({ id: contractId, value: { kind: "loaded", detail } }),
      (e) => {
        if (cancelled) return;
        const value: ContractState =
          e instanceof ApiError && e.status === 404
            ? { kind: "notFound" }
            : { kind: "error", message: errorMessage(e, "Nepavyko įkelti sutarties.") };
        setState({ id: contractId, value });
      },
    );
    return () => {
      cancelled = true;
    };
  }, [householdId, contractId]);

  return state?.id === contractId ? state.value : { kind: "loading" };
}
