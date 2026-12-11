import { ShieldCheck, ShieldOff } from "lucide-react";

import { SwitchStatusBadge } from "@/components/switching/switch-status-badge";
import type { CustomerAuthorization, SwitchStatusChange } from "@/lib/api";
import { formatDateTime } from "@/lib/contracts/format";
import { cn } from "@/lib/utils";

/** Būsenų eiga (seniausi viršuje). */
export function SwitchTimeline({ history, admin }: { history: SwitchStatusChange[]; admin?: boolean }) {
  return (
    <ol className="grid gap-4">
      {history.map((h, i) => (
        <li key={h.id} className="relative grid gap-1 pl-6 text-sm">
          <span
            className={cn(
              "absolute top-1.5 left-0 size-2.5 rounded-full border-2",
              i === history.length - 1 ? "border-foreground bg-foreground" : "border-muted-foreground bg-background",
            )}
          />
          {i < history.length - 1 && <span className="absolute top-5 bottom-[-1rem] left-[4px] w-px bg-border" />}
          <div className="flex flex-wrap items-center gap-2">
            <SwitchStatusBadge status={h.toStatus} admin={admin} />
            <span className="text-xs text-muted-foreground">
              {formatDateTime(h.createdAt)} · {h.actor === "Admin" ? "Vadybininkas" : admin ? "Klientas" : "Jūs"}
              {h.fromStatus === null ? " · užklausa pateikta" : ""}
            </span>
          </div>
          {h.note && <p className="whitespace-pre-line">{h.note}</p>}
        </li>
      ))}
    </ol>
  );
}

/** Užregistruoti sutikimai su tiksliu tekstu; administratoriui – ir iš kur duoti. */
export function AuthorizationList({
  authorizations,
  requestOpen,
}: {
  authorizations: CustomerAuthorization[];
  /** Užbaigtos užklausos neatšaukti sutikimai nebegalioja – jie panaudoti. */
  requestOpen: boolean;
}) {
  return (
    <ul className="grid gap-3">
      {authorizations.map((a) => (
        <li key={a.id} className="grid gap-1.5 rounded-lg border p-3 text-sm">
          <div className="flex flex-wrap items-center gap-2">
            {a.revokedAt || !requestOpen ? (
              <ShieldOff className="size-4 text-muted-foreground" />
            ) : (
              <ShieldCheck className="size-4 text-emerald-700 dark:text-emerald-400" />
            )}
            <span className="font-medium">{a.title}</span>
            <span className="text-xs text-muted-foreground">
              {a.revokedAt
                ? `atšauktas ${formatDateTime(a.revokedAt)}`
                : requestOpen
                  ? "galioja"
                  : "panaudotas – užklausa užbaigta"}
            </span>
          </div>
          <p className="text-muted-foreground">{a.text}</p>
          <p className="text-xs text-muted-foreground">
            Davė {a.grantedByName}
            {a.grantedByEmail ? ` (${a.grantedByEmail})` : ""} {formatDateTime(a.grantedAt)} · teksto versija{" "}
            {a.textVersion}
            {a.ipAddress ? ` · IP ${a.ipAddress}` : ""}
            {a.revocationReason ? ` · priežastis: ${a.revocationReason}` : ""}
          </p>
          {a.userAgent && <p className="truncate text-xs text-muted-foreground">{a.userAgent}</p>}
        </li>
      ))}
    </ul>
  );
}
