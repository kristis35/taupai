"use client";

import { useEffect, useRef, useState } from "react";
import { Download, Eye, FileImage, FileText, Trash2, Upload } from "lucide-react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select } from "@/components/ui/select";
import {
  DOCUMENT_ACCEPT,
  DOCUMENT_CONTENT_TYPES,
  documentsApi,
  type ContractCategory,
  type ContractDocument,
  type DocumentType,
} from "@/lib/api";
import { DOCUMENT_TYPE_LABELS, formatDateTime, formatFileSize } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { downloadDocument } from "./document-file";
import { DocumentExtractionPanel } from "./document-extraction";
import { DocumentPreview } from "./document-preview";

/** Numatytoji backend'o riba (`Documents:MaxFileSizeBytes`); galutinai tikrina serveris. */
const MAX_FILE_SIZE = 10 * 1024 * 1024;
const ALLOWED_EXTENSIONS = [".pdf", ".jpg", ".jpeg", ".png"];
const DOCUMENT_TYPES = Object.keys(DOCUMENT_TYPE_LABELS) as DocumentType[];

function validateFile(file: File): string | null {
  const name = file.name.toLowerCase();
  const typeOk = (DOCUMENT_CONTENT_TYPES as readonly string[]).includes(file.type);
  if (!typeOk && !ALLOWED_EXTENSIONS.some((ext) => name.endsWith(ext))) return "Leidžiami tik PDF, JPG ir PNG failai.";
  if (file.size === 0) return "Failas tuščias.";
  if (file.size > MAX_FILE_SIZE)
    return `Failas per didelis. Didžiausias leidžiamas dydis – ${formatFileSize(MAX_FILE_SIZE)}.`;
  return null;
}

interface ContractDocumentsProps {
  householdId: string;
  contractId: string;
  /** Sutarties paslauga – pagal ją parenkama AI ištraukimo schema. */
  category: ContractCategory;
  initialDocuments: ContractDocument[];
}

/** Sutarties dokumentai: įkėlimas, peržiūra, atsisiuntimas ir trynimas. */
export function ContractDocuments({ householdId, contractId, category, initialDocuments }: ContractDocumentsProps) {
  const [documents, setDocuments] = useState(initialDocuments);
  const [type, setType] = useState<DocumentType>("Bill");
  const [file, setFile] = useState<File | null>(null);
  const [uploading, setUploading] = useState(false);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [preview, setPreview] = useState<ContractDocument | null>(null);
  const [extractionEnabled, setExtractionEnabled] = useState(false);
  const fileInput = useRef<HTMLInputElement>(null);

  // AI ištraukimas rodomas tik jei jis įjungtas serveryje ir palaiko šią paslaugą.
  useEffect(() => {
    let active = true;
    documentsApi
      .extractionCapabilities()
      .then((c) => active && setExtractionEnabled(c.enabled && c.categories.includes(category)))
      .catch(() => active && setExtractionEnabled(false));
    return () => {
      active = false;
    };
  }, [category]);

  function onFileChange(selected: File | null) {
    setError(selected ? validateFile(selected) : null);
    setFile(selected);
  }

  async function onUpload(e: React.FormEvent) {
    e.preventDefault();
    if (!file) return;
    const invalid = validateFile(file);
    if (invalid) {
      setError(invalid);
      return;
    }
    setUploading(true);
    setError(null);
    try {
      const uploaded = await documentsApi.upload(householdId, { file, type, contractId });
      setDocuments((list) => [uploaded, ...list]);
      setFile(null);
      if (fileInput.current) fileInput.current.value = "";
    } catch (err) {
      setError(errorMessage(err, "Nepavyko įkelti failo."));
    } finally {
      setUploading(false);
    }
  }

  async function onDownload(document: ContractDocument) {
    setBusyId(document.id);
    setError(null);
    try {
      await downloadDocument(householdId, document);
    } catch (err) {
      setError(errorMessage(err, "Nepavyko atsisiųsti dokumento."));
    } finally {
      setBusyId(null);
    }
  }

  async function onDelete(document: ContractDocument) {
    if (!window.confirm(`Ar tikrai norite ištrinti „${document.fileName}“?`)) return;
    setBusyId(document.id);
    setError(null);
    try {
      await documentsApi.delete(householdId, document.id);
      setDocuments((list) => list.filter((d) => d.id !== document.id));
    } catch (err) {
      setError(errorMessage(err, "Nepavyko ištrinti dokumento."));
    } finally {
      setBusyId(null);
    }
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Dokumentai</CardTitle>
        <CardDescription>
          Sąskaitos ir sutarčių kopijos (PDF, JPG, PNG iki {formatFileSize(MAX_FILE_SIZE)}). Failai saugomi privačiai –
          juos mato tik jūsų namų ūkis.
          {extractionEnabled &&
            " Iš įkelto dokumento galima automatiškai ištraukti tiekėją, planą, kainą, naudojimą ir sutarties datas."}
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-4">
        <form onSubmit={(e) => void onUpload(e)} className="grid gap-3 sm:grid-cols-[10rem_1fr_auto] sm:items-end">
          <div className="grid gap-1.5">
            <Label htmlFor="document-type">Rūšis</Label>
            <Select id="document-type" value={type} onChange={(e) => setType(e.target.value as DocumentType)}>
              {DOCUMENT_TYPES.map((t) => (
                <option key={t} value={t}>
                  {DOCUMENT_TYPE_LABELS[t]}
                </option>
              ))}
            </Select>
          </div>
          <div className="grid gap-1.5">
            <Label htmlFor="document-file">Failas</Label>
            <Input
              id="document-file"
              ref={fileInput}
              type="file"
              accept={DOCUMENT_ACCEPT}
              onChange={(e) => onFileChange(e.target.files?.[0] ?? null)}
            />
          </div>
          <Button type="submit" disabled={!file || uploading || validateFile(file) !== null}>
            <Upload />
            {uploading ? "Įkeliama…" : "Įkelti"}
          </Button>
        </form>

        {error && <Alert variant="destructive">{error}</Alert>}

        {documents.length === 0 ? (
          <p className="text-sm text-muted-foreground">Dokumentų dar nėra.</p>
        ) : (
          <ul className="divide-y text-sm">
            {documents.map((d) => {
              const Icon = d.contentType === "application/pdf" ? FileText : FileImage;
              const busy = busyId === d.id;
              return (
                <li key={d.id} className="grid gap-2 py-2">
                  <div className="flex items-center gap-3">
                    <Icon className="size-4 shrink-0 text-muted-foreground" />
                    <div className="min-w-0 flex-1">
                      <button
                        type="button"
                        className="block max-w-full truncate text-left font-medium hover:underline"
                        onClick={() => setPreview(d)}
                      >
                        {d.fileName}
                      </button>
                      <div className="text-muted-foreground">
                        {DOCUMENT_TYPE_LABELS[d.type]} · {formatFileSize(d.sizeBytes)} · {formatDateTime(d.createdAt)}
                      </div>
                    </div>
                    <div className="flex shrink-0 gap-1">
                      <Button
                        variant="ghost"
                        size="icon"
                        aria-label="Peržiūrėti"
                        title="Peržiūrėti"
                        onClick={() => setPreview(d)}
                      >
                        <Eye />
                      </Button>
                      <Button
                        variant="ghost"
                        size="icon"
                        aria-label="Atsisiųsti"
                        title="Atsisiųsti"
                        disabled={busy}
                        onClick={() => void onDownload(d)}
                      >
                        <Download />
                      </Button>
                      <Button
                        variant="ghost"
                        size="icon"
                        aria-label="Ištrinti"
                        title="Ištrinti"
                        disabled={busy}
                        onClick={() => void onDelete(d)}
                      >
                        <Trash2 />
                      </Button>
                    </div>
                  </div>
                  <DocumentExtractionPanel
                    householdId={householdId}
                    documentId={d.id}
                    initialStatus={d.extractionStatus}
                    initialVerification={d.verificationStatus}
                    enabled={extractionEnabled}
                  />
                </li>
              );
            })}
          </ul>
        )}
      </CardContent>

      <DocumentPreview
        householdId={householdId}
        document={preview}
        onOpenChange={(open) => !open && setPreview(null)}
        onDownload={(d) => void onDownload(d)}
      />
    </Card>
  );
}
