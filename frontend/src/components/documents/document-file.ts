import { documentsApi, type ContractDocument } from "@/lib/api";

/** Atsisiunčia dokumentą per API (sesijos slapukas) ir išsaugo jį originaliu pavadinimu. */
export async function downloadDocument(householdId: string, document: ContractDocument): Promise<void> {
  const blob = await documentsApi.content(householdId, document.id);
  const url = URL.createObjectURL(blob);
  try {
    const link = window.document.createElement("a");
    link.href = url;
    link.download = document.fileName;
    link.rel = "noopener";
    window.document.body.appendChild(link);
    link.click();
    link.remove();
  } finally {
    // Leidžiame naršyklei pradėti atsisiuntimą prieš atlaisvinant URL.
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
}
