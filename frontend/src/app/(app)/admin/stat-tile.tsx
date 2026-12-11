import Link from "next/link";

import { Card, CardContent } from "@/components/ui/card";
import { cn } from "@/lib/utils";

interface StatTileProps {
  label: string;
  value: string | number;
  hint?: string;
  /** Nuoroda į sąrašą, iš kurio skaičius. */
  href?: string;
  /** Pažymi, kad reikia administratoriaus veiksmo (tik kai reikšmė > 0). */
  attention?: boolean;
}

/** Vienas skaičius apžvalgoje. Reikšmė – teksto spalva; dėmesio reikalaujanti – su rėmeliu ir žodžiu, ne vien spalva. */
export function StatTile({ label, value, hint, href, attention }: StatTileProps) {
  const body = (
    <Card
      className={cn(
        "h-full gap-1 py-4 transition-colors",
        href && "hover:bg-muted/50",
        attention && "border-amber-500/60",
      )}
    >
      <CardContent className="grid gap-1">
        <span className="text-sm text-muted-foreground">{label}</span>
        <span className="text-2xl font-semibold tabular-nums">{value}</span>
        {(hint || attention) && (
          <span className="text-xs text-muted-foreground">
            {attention && <span className="font-medium text-amber-700 dark:text-amber-400">Reikia peržiūrėti</span>}
            {attention && hint ? " · " : ""}
            {hint}
          </span>
        )}
      </CardContent>
    </Card>
  );
  return href ? (
    <Link href={href} className="rounded-xl focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none">
      {body}
    </Link>
  ) : (
    body
  );
}
