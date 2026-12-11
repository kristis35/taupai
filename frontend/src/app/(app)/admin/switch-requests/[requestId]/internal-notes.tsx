"use client";

import { useState } from "react";

import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Textarea } from "@/components/ui/textarea";
import { adminSwitchRequestsApi, type AdminSwitchRequest } from "@/lib/api";
import { formatDateTime } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";

/** Vidinės administratorių pastabos (ADM-05). Klientas jų nemato. */
export function InternalNotes({
  data,
  onChange,
}: {
  data: AdminSwitchRequest;
  onChange: (d: AdminSwitchRequest) => void;
}) {
  const [text, setText] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError(null);
    try {
      onChange(await adminSwitchRequestsApi.addNote(data.request.id, text.trim()));
      setText("");
    } catch (err) {
      setError(errorMessage(err, "Nepavyko išsaugoti pastabos."));
    } finally {
      setSaving(false);
    }
  }

  return (
    <Card>
      <CardHeader>
        <CardTitle>Vidinės pastabos</CardTitle>
        <CardDescription>Matomos tik administratoriams.</CardDescription>
      </CardHeader>
      <CardContent className="grid gap-4">
        <form onSubmit={submit} className="grid gap-2">
          <Textarea
            aria-label="Nauja pastaba"
            value={text}
            onChange={(e) => setText(e.target.value)}
            maxLength={2000}
            placeholder="Pvz. „Paskambinta teikėjui, laukiame patvirtinimo.“"
          />
          <Button type="submit" size="sm" className="w-fit" disabled={saving || text.trim() === ""}>
            {saving ? "Saugoma…" : "Pridėti pastabą"}
          </Button>
          {error && <Alert variant="destructive">{error}</Alert>}
        </form>
        {data.internalNotes.length === 0 ? (
          <p className="text-sm text-muted-foreground">Pastabų dar nėra.</p>
        ) : (
          <ul className="grid gap-3 text-sm">
            {data.internalNotes.map((n) => (
              <li key={n.id} className="grid gap-0.5 border-l-2 pl-3">
                <span className="text-xs text-muted-foreground">
                  {n.authorName} · {formatDateTime(n.createdAt)}
                </span>
                <span className="whitespace-pre-wrap">{n.text}</span>
              </li>
            ))}
          </ul>
        )}
      </CardContent>
    </Card>
  );
}
