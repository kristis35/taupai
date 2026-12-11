import Link from "next/link";

export default function AuthLayout({ children }: LayoutProps<"/">) {
  return (
    <div className="flex flex-1 flex-col items-center justify-center gap-8 bg-muted/40 px-4 py-12">
      <Link href="/" className="text-xl font-semibold tracking-tight">
        SąskaitųAgentas.lt
      </Link>
      <div className="w-full max-w-sm">{children}</div>
      <nav className="flex gap-4 text-xs text-muted-foreground">
        <Link href="/privatumo-politika" className="hover:text-foreground">
          Privatumo politika
        </Link>
        <Link href="/salygos" className="hover:text-foreground">
          Paslaugų sąlygos
        </Link>
      </nav>
    </div>
  );
}
