import Link from "next/link";

import { HomeActions } from "./home-actions";

export default function Home() {
  return (
    <main className="flex flex-1 flex-col items-center justify-center gap-6 px-4 py-16 text-center">
      <h1 className="text-4xl font-semibold tracking-tight">SąskaitųAgentas.lt</h1>
      <p className="max-w-md text-muted-foreground">
        Asmeninis agentas, kuris nuolat mažina jūsų namų ūkio sąskaitas.
      </p>
      <HomeActions />
      <nav className="mt-8 flex gap-4 text-xs text-muted-foreground">
        <Link href="/privatumo-politika" className="hover:text-foreground">
          Privatumo politika
        </Link>
        <Link href="/salygos" className="hover:text-foreground">
          Paslaugų sąlygos
        </Link>
      </nav>
    </main>
  );
}
