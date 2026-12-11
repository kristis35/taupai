import Link from "next/link";

export function LegalFooter() {
  return (
    <footer className="border-t">
      <div className="mx-auto flex w-full max-w-5xl flex-wrap gap-4 px-4 py-4 text-xs text-muted-foreground">
        <span>© SąskaitųAgentas.lt</span>
        <Link href="/privatumo-politika" className="hover:text-foreground">
          Privatumo politika
        </Link>
        <Link href="/salygos" className="hover:text-foreground">
          Paslaugų sąlygos
        </Link>
      </div>
    </footer>
  );
}
