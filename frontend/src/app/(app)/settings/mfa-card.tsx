"use client";

import { useCallback, useEffect, useState } from "react";
import QRCode from "qrcode";
import { ShieldCheck } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from "@/components/ui/card";
import { authApi, type MfaSetup, type MfaStatus } from "@/lib/api";
import { errorMessage } from "@/lib/errors";

type Mode = "idle" | "setup" | "disable" | "regenerate";

/**
 * Dviejų veiksnių autentifikacija (TOTP): QR kodas autentifikavimo programėlei, patvirtinimas kodu, atsarginiai
 * kodai. Administratoriams privaloma – be jos administravimas neleidžiamas.
 */
export function MfaCard() {
  const { user, setUser } = useAuth();
  const [status, setStatus] = useState<MfaStatus | null>(null);
  const [mode, setMode] = useState<Mode>("idle");
  const [setup, setSetup] = useState<MfaSetup | null>(null);
  const [qr, setQr] = useState<string | null>(null);
  const [codes, setCodes] = useState<string[] | null>(null);
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);
  const [pending, setPending] = useState(false);

  const load = useCallback(() => {
    authApi.mfaStatus().then(setStatus, (e) => setMessage({ ok: false, text: errorMessage(e) }));
  }, []);
  useEffect(load, [load]);

  useEffect(() => {
    if (!setup) return;
    QRCode.toDataURL(setup.otpauthUri, { margin: 1, width: 192 }).then(setQr, () => setQr(null));
  }, [setup]);

  async function run(action: () => Promise<void>) {
    setMessage(null);
    setPending(true);
    try {
      await action();
    } catch (e) {
      setMessage({ ok: false, text: errorMessage(e) });
    } finally {
      setPending(false);
    }
  }

  const startSetup = () =>
    run(async () => {
      setCodes(null);
      setSetup(await authApi.beginMfaSetup());
      setMode("setup");
    });

  const onEnable = (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const code = String(new FormData(event.currentTarget).get("code")).trim();
    return run(async () => {
      const result = await authApi.enableMfa(code);
      if (result.session) setUser(result.session.user);
      setCodes(result.recoveryCodes);
      setSetup(null);
      setMode("idle");
      setMessage({ ok: true, text: "Dviejų veiksnių autentifikacija įjungta. Kiti įrenginiai atjungti." });
      load();
    });
  };

  const onDisable = (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    return run(async () => {
      setUser(await authApi.disableMfa(String(form.get("password")), String(form.get("code")).trim()));
      setMode("idle");
      setCodes(null);
      setMessage({ ok: true, text: "Dviejų veiksnių autentifikacija išjungta." });
      load();
    });
  };

  const onRegenerate = (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const code = String(new FormData(event.currentTarget).get("code")).trim();
    return run(async () => {
      setCodes((await authApi.regenerateRecoveryCodes(code)).recoveryCodes);
      setMode("idle");
      load();
    });
  };

  return (
    <Card id="mfa">
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <ShieldCheck className="size-5" />
          Dviejų veiksnių autentifikacija
        </CardTitle>
        <CardDescription>
          Prisijungiant, be slaptažodžio, reikės kodo iš autentifikavimo programėlės (Google Authenticator,
          Microsoft Authenticator, 1Password ir kt.).
          {status?.requiredForRole && " Administratoriams ji privaloma."}
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-4">
        {message && <Alert variant={message.ok ? "success" : "destructive"}>{message.text}</Alert>}
        {user?.mfaRequired && !status?.enabled && (
          <Alert>Administravimas bus pasiekiamas tik įjungus dviejų veiksnių autentifikaciją.</Alert>
        )}

        {codes && (
          <div className="grid gap-2 rounded-md border p-4">
            <p className="font-medium">Atsarginiai kodai</p>
            <p className="text-sm text-muted-foreground">
              Išsisaugokite juos saugioje vietoje – kiekvienas tinka vieną kartą, jei neturėsite telefono. Daugiau jų
              neparodysime.
            </p>
            <ul className="grid grid-cols-2 gap-1 font-mono text-sm sm:grid-cols-5" data-testid="recovery-codes">
              {codes.map((c) => (
                <li key={c}>{c}</li>
              ))}
            </ul>
          </div>
        )}

        {status && !status.enabled && mode !== "setup" && (
          <p className="text-sm text-muted-foreground">Šiuo metu išjungta.</p>
        )}
        {status?.enabled && (
          <p className="text-sm">
            Įjungta. Liko atsarginių kodų: <strong>{status.recoveryCodesLeft}</strong>.
          </p>
        )}

        {mode === "setup" && setup && (
          <form onSubmit={onEnable} className="grid gap-4 sm:grid-cols-[auto_1fr]">
            {qr ? (
              // eslint-disable-next-line @next/next/no-img-element -- data: URL, Next/Image nereikalingas
              <img src={qr} alt="QR kodas autentifikavimo programėlei" width={192} height={192} className="rounded border" />
            ) : (
              <div className="size-48 rounded border" />
            )}
            <div className="grid content-start gap-3">
              <p className="text-sm">
                1. Nuskenuokite QR kodą programėle arba įveskite raktą rankiniu būdu:
                <code className="mt-1 block break-all rounded bg-muted px-2 py-1 text-xs" data-testid="mfa-secret">
                  {setup.secret}
                </code>
              </p>
              <FormField
                label="2. Įveskite programėlės rodomą kodą"
                name="code"
                inputMode="numeric"
                autoComplete="one-time-code"
                required
                minLength={6}
                maxLength={6}
                pattern="[0-9 ]{6,7}"
              />
              <div className="flex gap-2">
                <Button type="submit" disabled={pending}>
                  {pending ? "Tikrinama…" : "Įjungti"}
                </Button>
                <Button type="button" variant="ghost" onClick={() => setMode("idle")}>
                  Atšaukti
                </Button>
              </div>
            </div>
          </form>
        )}

        {mode === "disable" && (
          <form onSubmit={onDisable} className="grid gap-4 sm:grid-cols-3">
            <FormField label="Slaptažodis" name="password" type="password" autoComplete="current-password" required />
            <FormField label="Kodas" name="code" autoComplete="one-time-code" required minLength={6} maxLength={32} />
            <div className="flex items-end gap-2">
              <Button type="submit" variant="destructive" disabled={pending}>
                Išjungti
              </Button>
              <Button type="button" variant="ghost" onClick={() => setMode("idle")}>
                Atšaukti
              </Button>
            </div>
          </form>
        )}

        {mode === "regenerate" && (
          <form onSubmit={onRegenerate} className="grid gap-4 sm:grid-cols-3">
            <FormField
              label="Kodas iš programėlės"
              name="code"
              inputMode="numeric"
              autoComplete="one-time-code"
              required
              minLength={6}
              maxLength={6}
            />
            <div className="flex items-end gap-2">
              <Button type="submit" disabled={pending}>
                Sukurti naujus
              </Button>
              <Button type="button" variant="ghost" onClick={() => setMode("idle")}>
                Atšaukti
              </Button>
            </div>
          </form>
        )}
      </CardContent>
      {mode === "idle" && status && (
        <CardFooter className="gap-2">
          {status.enabled ? (
            <>
              <Button variant="outline" onClick={() => setMode("regenerate")}>
                Nauji atsarginiai kodai
              </Button>
              <Button variant="ghost" onClick={() => setMode("disable")}>
                Išjungti
              </Button>
            </>
          ) : (
            <Button onClick={() => void startSetup()} disabled={pending}>
              Įjungti dviejų veiksnių autentifikaciją
            </Button>
          )}
        </CardFooter>
      )}
    </Card>
  );
}
