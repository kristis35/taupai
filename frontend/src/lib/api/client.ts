import { env } from "@/lib/env";
import type { ProblemDetails } from "./types";

export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly problem: ProblemDetails | null,
  ) {
    super(problem?.detail ?? problem?.title ?? `API klaida (${status})`);
    this.name = "ApiError";
  }

  /** Validacijos klaidos pagal lauką (iš [ApiController] modelio validacijos). */
  get fieldErrors(): Record<string, string[]> {
    return this.problem?.errors ?? {};
  }
}

type Method = "GET" | "POST" | "PUT" | "PATCH" | "DELETE";

export interface RequestOptions {
  method?: Method;
  body?: unknown;
  /** false – gavus 401 nebandyti atnaujinti sesijos (pvz. login/register). Numatytai true. */
  auth?: boolean;
  signal?: AbortSignal;
  headers?: HeadersInit;
}

let refreshInFlight: Promise<boolean> | null = null;
const sessionExpiredListeners = new Set<() => void>();

/**
 * Pranešama, kai prisijungimo reikalaujanti užklausa grąžina 401 net ir po sesijos atnaujinimo
 * (sesija baigėsi ar atjungta kitame įrenginyje). Grąžina atsisakymo funkciją.
 */
export function onSessionExpired(listener: () => void): () => void {
  sessionExpiredListeners.add(listener);
  return () => {
    sessionExpiredListeners.delete(listener);
  };
}

/**
 * Pratęsia sesiją: backend'as pagal HttpOnly atnaujinimo slapuką nustato naujus slapukus.
 * Vienu metu vykdomas tik vienas atnaujinimas, kiti 401 atsakymai jo palaukia.
 */
export function refreshSession(): Promise<boolean> {
  refreshInFlight ??= (async () => {
    try {
      const res = await fetch(`${env.apiUrl}/api/auth/refresh`, {
        method: "POST",
        headers: { Accept: "application/json" },
        credentials: "include",
      });
      return res.ok;
    } catch {
      return false;
    } finally {
      refreshInFlight = null;
    }
  })();
  return refreshInFlight;
}

function send(path: string, options: RequestOptions): Promise<Response> {
  const headers = new Headers(options.headers);
  if (!headers.has("Accept")) headers.set("Accept", "application/json");

  // FormData (failų įkėlimas) – Content-Type su „boundary“ nustato pati naršyklė.
  let body: BodyInit | undefined;
  if (options.body instanceof FormData) {
    body = options.body;
  } else if (options.body !== undefined) {
    headers.set("Content-Type", "application/json");
    body = JSON.stringify(options.body);
  }

  return fetch(`${env.apiUrl}${path}`, {
    method: options.method ?? "GET",
    headers,
    body,
    credentials: "include", // sesija – HttpOnly slapukuose, JS žetonų nemato
    signal: options.signal,
  });
}

/** Užklausa su sesijos atnaujinimu gavus 401; nesėkmingas atsakymas → {@link ApiError}. */
async function request(path: string, options: RequestOptions): Promise<Response> {
  let res = await send(path, options);

  if (res.status === 401 && options.auth !== false) {
    // Kartojame net ir nepavykus atnaujinti: kita kortelė galėjo ką tik nustatyti naujus slapukus.
    await refreshSession();
    res = await send(path, options);
    if (res.status === 401) sessionExpiredListeners.forEach((listener) => listener());
  }

  if (!res.ok) {
    let problem: ProblemDetails | null = null;
    try {
      problem = (await res.json()) as ProblemDetails;
    } catch {
      /* ne JSON atsakymas */
    }
    throw new ApiError(res.status, problem);
  }
  return res;
}

/**
 * Bendras API klientas: JSON (arba FormData), sesijos slapukai, automatinis sesijos atnaujinimas gavus 401,
 * klaidos kaip {@link ApiError} su Problem Details turiniu.
 */
export async function apiFetch<T = void>(path: string, options: RequestOptions = {}): Promise<T> {
  const res = await request(path, options);
  if (res.status === 204 || res.headers.get("Content-Length") === "0") return undefined as T;
  const text = await res.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

/** Dvejetainis atsakymas (pvz. dokumento turinys) – su tuo pačiu sesijos atnaujinimu ir klaidų apdorojimu. */
export async function apiBlob(path: string, options: Omit<RequestOptions, "body"> = {}): Promise<Blob> {
  const headers = new Headers(options.headers);
  headers.set("Accept", "*/*");
  const res = await request(path, { ...options, headers });
  return res.blob();
}

export const api = {
  get: <T>(path: string, options?: Omit<RequestOptions, "method" | "body">) =>
    apiFetch<T>(path, { ...options, method: "GET" }),
  post: <T = void>(path: string, body?: unknown, options?: Omit<RequestOptions, "method" | "body">) =>
    apiFetch<T>(path, { ...options, method: "POST", body }),
  put: <T = void>(path: string, body?: unknown, options?: Omit<RequestOptions, "method" | "body">) =>
    apiFetch<T>(path, { ...options, method: "PUT", body }),
  delete: (path: string, options?: Omit<RequestOptions, "method" | "body">) =>
    apiFetch<void>(path, { ...options, method: "DELETE" }),
};
