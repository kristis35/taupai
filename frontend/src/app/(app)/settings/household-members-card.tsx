"use client";

import { useCallback, useEffect, useState } from "react";
import { Copy, LogOut, UserPlus, X } from "lucide-react";

import { useAuth } from "@/components/auth/auth-provider";
import { FormField } from "@/components/forms/form-field";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Label } from "@/components/ui/label";
import { Select } from "@/components/ui/select";
import {
  authApi,
  householdsApi,
  membersApi,
  refreshSession,
  type HouseholdMember,
  type HouseholdRole,
  type Invitation,
} from "@/lib/api";
import { formatDateTime } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { ROLE_HINTS, ROLE_LABELS } from "@/lib/next/format";

const ROLES: HouseholdRole[] = ["Owner", "Member", "Viewer"];

/** NEXT-02: šeimos narių prieigos – kvietimai, vaidmenys, šalinimas ir išėjimas iš namų ūkio. */
export function HouseholdMembersCard() {
  const { user, setUser } = useAuth();
  const householdId = user?.householdId;
  const isOwner = user?.householdRole === "Owner";
  const [members, setMembers] = useState<HouseholdMember[]>([]);
  const [invitations, setInvitations] = useState<Invitation[]>([]);
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null);
  const [lastLink, setLastLink] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  const [version, setVersion] = useState(0);
  const load = useCallback(() => setVersion((v) => v + 1), []);

  useEffect(() => {
    if (!householdId) return;
    let active = true;
    Promise.all([
      householdsApi.members(householdId),
      isOwner ? membersApi.invitations(householdId) : Promise.resolve([]),
    ]).then(
      ([m, i]) => {
        if (!active) return;
        setMembers(m);
        setInvitations(i);
      },
      (e) => active && setMessage({ ok: false, text: errorMessage(e, "Nepavyko įkelti narių.") }),
    );
    return () => {
      active = false;
    };
  }, [householdId, isOwner, version]);

  /** Pasikeitus savo teisėms ar namų ūkiui – nauja sesija su dabartinėmis teisėmis. */
  async function reloadSelf() {
    await refreshSession();
    setUser(await authApi.me());
  }

  async function run(action: () => Promise<unknown>, success: string, self = false) {
    setPending(true);
    setMessage(null);
    try {
      await action();
      setMessage({ ok: true, text: success });
      if (self) await reloadSelf();
      else load();
    } catch (e) {
      setMessage({ ok: false, text: errorMessage(e, "Veiksmas nepavyko.") });
    } finally {
      setPending(false);
    }
  }

  async function onInvite(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!householdId) return;
    const form = event.currentTarget;
    const data = new FormData(form);
    setPending(true);
    setMessage(null);
    try {
      const invitation = await membersApi.invite(
        householdId,
        String(data.get("email")).trim(),
        String(data.get("role")) as HouseholdRole,
      );
      setLastLink(invitation.link);
      setMessage({ ok: true, text: `Kvietimas išsiųstas: ${invitation.email}.` });
      form.reset();
      load();
    } catch (e) {
      setMessage({ ok: false, text: errorMessage(e, "Nepavyko pakviesti.") });
    } finally {
      setPending(false);
    }
  }

  if (!householdId) return null;

  return (
    <Card id="members" className="scroll-mt-20">
      <CardHeader>
        <CardTitle>Šeimos nariai</CardTitle>
        <CardDescription>
          Pakvieskite šeimos narius – kiekvienas turės savo prisijungimą ir matys bendras namų ūkio sutartis bei
          sutaupymus.
        </CardDescription>
      </CardHeader>
      <CardContent className="grid gap-6">
        {message && <Alert variant={message.ok ? "success" : "destructive"}>{message.text}</Alert>}
        {lastLink && (
          <div className="grid gap-2 rounded-md border bg-muted/40 p-3 text-sm">
            <span className="text-muted-foreground">
              Jei laiškas nepasiekė, nuorodą galite persiųsti patys (galioja 7 dienas):
            </span>
            <div className="flex items-center gap-2">
              <code className="min-w-0 flex-1 truncate" data-testid="invite-link">
                {lastLink}
              </code>
              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={() => void navigator.clipboard?.writeText(lastLink)}
              >
                <Copy /> Kopijuoti
              </Button>
            </div>
          </div>
        )}

        <ul className="divide-y text-sm">
          {members.map((m) => {
            const self = m.id === user?.id;
            return (
              <li key={m.id} className="flex flex-wrap items-center justify-between gap-3 py-3">
                <div className="min-w-0">
                  <div className="font-medium">
                    {m.fullName} {self && <span className="text-muted-foreground">(jūs)</span>}
                  </div>
                  <div className="truncate text-muted-foreground">{m.email}</div>
                </div>
                <div className="flex items-center gap-2">
                  {isOwner ? (
                    <Select
                      aria-label={`${m.fullName} vaidmuo`}
                      className="w-40"
                      value={m.householdRole}
                      disabled={pending}
                      onChange={(e) =>
                        void run(
                          () => membersApi.changeRole(householdId, m.id, e.target.value as HouseholdRole),
                          `${m.fullName}: ${ROLE_LABELS[e.target.value as HouseholdRole].toLowerCase()}.`,
                          self,
                        )
                      }
                    >
                      {ROLES.map((r) => (
                        <option key={r} value={r}>
                          {ROLE_LABELS[r]}
                        </option>
                      ))}
                    </Select>
                  ) : (
                    <span className="text-muted-foreground">{ROLE_LABELS[m.householdRole]}</span>
                  )}
                  {isOwner && !self && (
                    <Button
                      variant="ghost"
                      size="icon-sm"
                      aria-label={`Pašalinti ${m.fullName}`}
                      disabled={pending}
                      onClick={() => {
                        if (
                          confirm(`Pašalinti ${m.fullName} iš namų ūkio? Jo paskyra liks, bet nebematys jūsų duomenų.`)
                        )
                          void run(() => membersApi.remove(householdId, m.id), `${m.fullName} pašalintas.`);
                      }}
                    >
                      <X />
                    </Button>
                  )}
                </div>
              </li>
            );
          })}
        </ul>

        {isOwner && invitations.length > 0 && (
          <div className="grid gap-2">
            <h3 className="text-sm font-medium">Laukiantys kvietimai</h3>
            <ul className="divide-y rounded-md border text-sm">
              {invitations.map((i) => (
                <li key={i.id} className="flex items-center justify-between gap-3 px-3 py-2">
                  <div>
                    <div>{i.email}</div>
                    <div className="text-muted-foreground">
                      {ROLE_LABELS[i.role]} · galioja iki {formatDateTime(i.expiresAt)}
                    </div>
                  </div>
                  <Button
                    variant="ghost"
                    size="sm"
                    disabled={pending}
                    onClick={() => void run(() => membersApi.revoke(householdId, i.id), "Kvietimas atšauktas.")}
                  >
                    Atšaukti
                  </Button>
                </li>
              ))}
            </ul>
          </div>
        )}

        {isOwner && (
          <form
            onSubmit={onInvite}
            className="grid gap-3 rounded-md border p-4 sm:grid-cols-[1fr_12rem_auto] sm:items-end"
          >
            <FormField
              label="Pakviesti el. paštu"
              name="email"
              type="email"
              required
              maxLength={320}
              placeholder="vardas@pastas.lt"
            />
            <div className="grid gap-2">
              <Label htmlFor="invite-role">Vaidmuo</Label>
              <Select id="invite-role" name="role" defaultValue="Member">
                {ROLES.map((r) => (
                  <option key={r} value={r}>
                    {ROLE_LABELS[r]}
                  </option>
                ))}
              </Select>
            </div>
            <Button type="submit" disabled={pending}>
              <UserPlus /> Pakviesti
            </Button>
            <ul className="text-sm text-muted-foreground sm:col-span-3">
              {ROLES.map((r) => (
                <li key={r}>
                  <span className="font-medium text-foreground">{ROLE_LABELS[r]}</span> – {ROLE_HINTS[r]}
                </li>
              ))}
            </ul>
          </form>
        )}

        {members.length > 1 && (
          <div className="flex justify-end">
            <Button
              variant="outline"
              size="sm"
              disabled={pending}
              onClick={() => {
                if (confirm("Išeiti iš šio namų ūkio? Jums bus sukurtas naujas tuščias namų ūkis."))
                  void run(() => membersApi.remove(householdId, user!.id), "Išėjote iš namų ūkio.", true);
              }}
            >
              <LogOut /> Išeiti iš namų ūkio
            </Button>
          </div>
        )}
      </CardContent>
    </Card>
  );
}
