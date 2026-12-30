import type { Invoice } from "@/lib/api";
import { formatDate, formatMoney } from "@/lib/contracts/format";

const qty = new Intl.NumberFormat("lt-LT", { maximumFractionDigits: 3 });

/** Spausdinama sąskaitos faktūros forma (klientui ir administratoriui). */
export function InvoiceDocument({ invoice }: { invoice: Invoice }) {
  const s = invoice.seller;
  return (
    <article className="grid gap-6 rounded-xl border bg-card p-6 text-sm print:border-0 print:p-0">
      <header className="flex flex-wrap items-start justify-between gap-4">
        <div className="grid gap-1">
          <h2 className="text-xl font-semibold">{invoice.title}</h2>
          <p className="text-muted-foreground">
            Serija ir Nr. <span className="font-medium text-foreground">{invoice.number}</span>
          </p>
        </div>
        <dl className="grid grid-cols-[auto_auto] gap-x-4 gap-y-1 text-right">
          <dt className="text-muted-foreground">Išrašymo data</dt>
          <dd>{formatDate(invoice.issueDate)}</dd>
          <dt className="text-muted-foreground">Apmokėti iki</dt>
          <dd>{formatDate(invoice.dueDate)}</dd>
          {invoice.periodStart && (
            <>
              <dt className="text-muted-foreground">Laikotarpis</dt>
              <dd>
                {formatDate(invoice.periodStart)} – {formatDate(invoice.periodEnd)}
              </dd>
            </>
          )}
        </dl>
      </header>
      <div className="grid gap-6 sm:grid-cols-2">
        <div className="grid gap-0.5">
          <p className="text-xs font-medium tracking-wide text-muted-foreground uppercase">Pardavėjas</p>
          <p className="font-medium">{s.name || "[pardavėjo pavadinimas]"}</p>
          <p>Įmonės kodas {s.companyCode || "[kodas]"}</p>
          {s.vatCode && <p>PVM mokėtojo kodas {s.vatCode}</p>}
          <p>{s.address || "[adresas]"}</p>
          {s.bankAccount && <p>A. s. {s.bankAccount}</p>}
          {s.email && <p>{s.email}</p>}
        </div>
        <div className="grid content-start gap-0.5">
          <p className="text-xs font-medium tracking-wide text-muted-foreground uppercase">Pirkėjas</p>
          <p className="font-medium">{invoice.buyerName}</p>
          <p>{invoice.buyerEmail}</p>
        </div>
      </div>
      <table className="w-full text-left">
        <thead className="border-b text-muted-foreground">
          <tr>
            <th className="py-2 font-medium">Paslauga</th>
            <th className="py-2 pl-4 text-right font-medium">Kiekis</th>
            <th className="py-2 pl-4 text-right font-medium">Kaina</th>
            <th className="py-2 pl-4 text-right font-medium">Suma</th>
          </tr>
        </thead>
        <tbody>
          {invoice.lines.map((l, i) => (
            <tr key={i} className="border-b align-top">
              <td className="py-2 pr-4">{l.description}</td>
              <td className="py-2 pl-4 text-right whitespace-nowrap tabular-nums">
                {qty.format(l.quantity)} {l.unit}
              </td>
              <td className="py-2 pl-4 text-right whitespace-nowrap tabular-nums">{formatMoney(l.unitPrice)}</td>
              <td className="py-2 pl-4 text-right whitespace-nowrap tabular-nums">{formatMoney(l.amount)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <dl className="ml-auto grid w-full max-w-xs grid-cols-[1fr_auto] gap-x-4 gap-y-1">
        {invoice.vatRatePercent !== null ? (
          <>
            <dt className="text-muted-foreground">Suma be PVM</dt>
            <dd className="text-right tabular-nums">{formatMoney(invoice.subtotal)}</dd>
            <dt className="text-muted-foreground">PVM {invoice.vatRatePercent}%</dt>
            <dd className="text-right tabular-nums">{formatMoney(invoice.vatAmount)}</dd>
          </>
        ) : null}
        <dt className="font-medium">Iš viso mokėti</dt>
        <dd className="text-right text-base font-semibold tabular-nums">{formatMoney(invoice.total)}</dd>
      </dl>
      {invoice.vatRatePercent === null && (
        <p className="text-xs text-muted-foreground">Pardavėjas nėra PVM mokėtojas – PVM neskaičiuojamas.</p>
      )}
    </article>
  );
}
