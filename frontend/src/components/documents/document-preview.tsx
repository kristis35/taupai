"use client";

import { useEffect, useState } from "react";
import { Download } from "lucide-react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { adminApi, documentsApi, type ContractDocument } from "@/lib/api";
import { DOCUMENT_TYPE_LABELS, formatFileSize } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { cn } from "@/lib/utils";

type PreviewState = { kind: "loading" } | { kind: "error"; message: string } | { kind: "loaded"; url: string };

interface DocumentPreviewProps {
  householdId: string;
  /** Administratoriaus peržiūra – per /api/admin (prieiga žurnaluojama). */
  admin?: boolean;
  document: ContractDocument | null;
  onOpenChange: (open: boolean) => void;
  onDownload: (document: ContractDocument) => void;
}

/**
 * Dokumento peržiūra modaliniame lange. Turinys gaunamas per API su sesijos slapuku ir rodomas iš
 * `blob:` URL, todėl failas niekur neviešinamas ir nepatenka į naršyklės talpyklą.
 */
export function DocumentPreview({ householdId, admin, document, onOpenChange, onDownload }: DocumentPreviewProps) {
  return (
    <Dialog open={document !== null} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-4xl">
        {document && (
          <>
            <DialogHeader>
              <DialogTitle>{document.fileName}</DialogTitle>
              <DialogDescription>
                {DOCUMENT_TYPE_LABELS[document.type]} · {formatFileSize(document.sizeBytes)}
              </DialogDescription>
            </DialogHeader>
            <DocumentViewer key={document.id} householdId={householdId} admin={admin} document={document} />
            <div className="flex justify-end">
              <Button variant="outline" onClick={() => onDownload(document)}>
                <Download />
                Atsisiųsti
              </Button>
            </div>
          </>
        )}
      </DialogContent>
    </Dialog>
  );
}

/** Dokumento turinys (PDF ar paveikslėlis) iš `blob:` URL. `heightClass` – aukštis, numatytai `h-[70vh]`. */
export function DocumentViewer({
  householdId,
  admin = false,
  document,
  heightClass = "h-[70vh]",
}: {
  householdId: string;
  admin?: boolean;
  document: Pick<ContractDocument, "id" | "fileName" | "contentType">;
  heightClass?: string;
}) {
  const [state, setState] = useState<PreviewState>({ kind: "loading" });

  useEffect(() => {
    const controller = new AbortController();
    let url: string | null = null;
    (admin
      ? adminApi.documentContent(document.id, controller.signal)
      : documentsApi.content(householdId, document.id, controller.signal)
    ).then(
      (blob) => {
        url = URL.createObjectURL(blob);
        setState({ kind: "loaded", url });
      },
      (e) => {
        if (!controller.signal.aborted)
          setState({ kind: "error", message: errorMessage(e, "Nepavyko įkelti dokumento.") });
      },
    );
    return () => {
      controller.abort();
      if (url) URL.revokeObjectURL(url);
    };
  }, [householdId, admin, document.id]);

  if (state.kind === "loading")
    return <div className={cn("grid place-items-center text-sm text-muted-foreground", heightClass)}>Kraunama…</div>;
  if (state.kind === "error") return <Alert variant="destructive">{state.message}</Alert>;

  if (document.contentType === "application/pdf")
    return (
      <iframe
        src={state.url}
        title={document.fileName}
        className={cn("w-full rounded-md border bg-muted", heightClass)}
      />
    );

  return (
    <div className={cn("grid place-items-center overflow-auto rounded-md border bg-muted", heightClass)}>
      {/* eslint-disable-next-line @next/next/no-img-element -- blob: URL, Next.js Image optimizavimas netaikomas */}
      <img src={state.url} alt={document.fileName} className="max-h-full w-auto object-contain" />
    </div>
  );
}
