import { api, apiBlob } from "./client";
import type {
  ContractCategory,
  ContractDocument,
  DocumentExtraction,
  DocumentExtractionSummary,
  ExtractionCapabilities,
  ReviewExtractionRequest,
  UploadDocumentRequest,
} from "./types";

/** Leidžiami tipai (backend'as tikrina ir pagal turinį). */
export const DOCUMENT_CONTENT_TYPES = ["application/pdf", "image/jpeg", "image/png"] as const;

/** `<input type="file" accept>` reikšmė. */
export const DOCUMENT_ACCEPT = ".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png";

const base = (householdId: string) => `/api/households/${householdId}/documents`;

export const documentsApi = {
  list: (householdId: string, contractId?: string) =>
    api.get<ContractDocument[]>(`${base(householdId)}${contractId ? `?contractId=${contractId}` : ""}`),
  upload: (householdId: string, { file, type, contractId }: UploadDocumentRequest) => {
    const form = new FormData();
    form.append("file", file);
    form.append("type", type);
    if (contractId) form.append("contractId", contractId);
    return api.post<ContractDocument>(base(householdId), form);
  },
  get: (householdId: string, documentId: string) => api.get<ContractDocument>(`${base(householdId)}/${documentId}`),
  /** Failo turinys peržiūrai ar atsisiuntimui (per sesijos slapuką – tik savininkui). */
  content: (householdId: string, documentId: string, signal?: AbortSignal) =>
    apiBlob(`${base(householdId)}/${documentId}/content`, { signal }),
  delete: (householdId: string, documentId: string) => api.delete(`${base(householdId)}/${documentId}`),

  /** Ar AI duomenų ištraukimas įjungtas ir kokioms paslaugoms. */
  extractionCapabilities: () => api.get<ExtractionCapabilities>("/api/extraction/capabilities"),
  /** Ištraukimo būsena ir rezultatas (404 – nepaleistas). */
  extraction: (householdId: string, documentId: string, signal?: AbortSignal) =>
    api.get<DocumentExtraction>(`${base(householdId)}/${documentId}/extraction`, { signal }),
  /** Paleidžia ištraukimą fone. `category` – jei dokumentas nesusietas su sutartimi. */
  startExtraction: (householdId: string, documentId: string, category?: ContractCategory) =>
    api.post<DocumentExtraction>(`${base(householdId)}/${documentId}/extraction`, category ? { category } : {}),
  /** Atšaukia eilėje (ar pakartojimo) laukiantį apdorojimą. */
  cancelExtraction: (householdId: string, documentId: string) =>
    api.post<DocumentExtraction>(`${base(householdId)}/${documentId}/extraction/cancel`),
  /** Patvirtina (su pataisymais) arba atmeta AI ištrauktus duomenis. */
  reviewExtraction: (householdId: string, documentId: string, request: ReviewExtractionRequest) =>
    api.put<DocumentExtraction>(`${base(householdId)}/${documentId}/extraction/review`, request),
  /** Namų ūkio dokumentų apdorojimo užduotys ir jų patikros būsena. */
  extractions: (householdId: string, signal?: AbortSignal) =>
    api.get<DocumentExtractionSummary[]>(`/api/households/${householdId}/extractions`, { signal }),
};
