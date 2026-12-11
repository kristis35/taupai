import Link from "next/link";

import { LEGAL_UPDATED, LEGAL_VERSION } from "@/lib/legal/version";

/** Teisiniai dokumentai: viešai pasiekiami, be prisijungimo. */
export default function LegalLayout({ children }: LayoutProps<"/">) {
  return (
    <div className="flex flex-1 flex-col">
      <header className="border-b">
        <div className="mx-auto flex h-14 w-full max-w-3xl items-center gap-6 px-4">
          <Link href="/" className="font-semibold tracking-tight">
            SąskaitųAgentas.lt
          </Link>
          <nav className="flex gap-4 text-sm text-muted-foreground">
            <Link href="/privatumo-politika" className="hover:text-foreground">
              Privatumo politika
            </Link>
            <Link href="/salygos" className="hover:text-foreground">
              Paslaugų sąlygos
            </Link>
          </nav>
        </div>
      </header>
      <main className="mx-auto w-full max-w-3xl flex-1 px-4 py-8">
        <div
          role="note"
          className="mb-8 rounded-md border border-amber-500/40 bg-amber-500/10 p-4 text-sm text-amber-900 dark:text-amber-200"
        >
          <strong>Juodraštis.</strong> Šis tekstas dar neperžiūrėtas teisininko ir gali keistis prieš paslaugos
          paleidimą. Laužtiniuose skliaustuose pažymėti duomenys bus papildyti. Versija {LEGAL_VERSION}, atnaujinta{" "}
          {LEGAL_UPDATED}.
        </div>
        <article className="legal grid gap-4 text-sm leading-6 [&_h1]:text-2xl [&_h1]:font-semibold [&_h2]:mt-4 [&_h2]:text-lg [&_h2]:font-semibold [&_li]:ml-5 [&_li]:list-disc [&_table]:w-full [&_td]:border [&_td]:p-2 [&_td]:align-top [&_th]:border [&_th]:bg-muted [&_th]:p-2 [&_th]:text-left">
          {children}
        </article>
      </main>
    </div>
  );
}
