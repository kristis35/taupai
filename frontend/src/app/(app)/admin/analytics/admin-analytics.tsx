"use client";

import { useEffect, useState } from "react";

import { SavingsChart } from "@/components/analytics/savings-chart";
import { Alert } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { analyticsApi, type AdminAnalytics } from "@/lib/api";
import { CATEGORY_LABELS, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { StatTile } from "../stat-tile";

/** NEXT-05: realių sutaupymų analitika visiems klientams. */
export function AdminAnalyticsView() {
  const [data, setData] = useState<AdminAnalytics | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    analyticsApi.admin().then(setData, (e) => setError(errorMessage(e, "Nepavyko įkelti analitikos.")));
  }, []);

  async function generate() {
    setBusy(true);
    setNotice(null);
    setError(null);
    try {
      const { generated } = await analyticsApi.generateReports();
      setNotice(`Paruošta ataskaitų: ${generated}.`);
    } catch (e) {
      setError(errorMessage(e, "Nepavyko paruošti ataskaitų."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="grid gap-6">
      {error && <Alert variant="destructive">{error}</Alert>}
      {notice && <Alert variant="success">{notice}</Alert>}
      {data && (
        <>
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <StatTile
              label="Klientai, kurie sutaupė"
              value={`${data.householdsActed} / ${data.householdsWithContracts}`}
              hint={`${data.actedPercent}% su sutartimis · iš viso ${data.households}`}
            />
            <StatTile
              label="Sutaupyta iki šiol"
              value={formatMoney(data.savingsToDate)}
              hint={`patikrinta ${formatMoney(data.verifiedSavingsToDate)}`}
            />
            <StatTile label="Sutaupoma per metus" value={formatMoney(data.annualRate)} />
            <StatTile
              label="Mediana per klientą"
              value={
                data.medianAnnualSavingsPerActingHousehold === null
                  ? "—"
                  : formatMoney(data.medianAnnualSavingsPerActingHousehold)
              }
              hint="per metus, tarp sutaupiusių"
            />
            <StatTile
              label="Užbaigti keitimai"
              value={data.completedSwitches}
              hint={`patikrinta ${data.verifiedSwitches}`}
            />
            <StatTile label="Atsisakytos paslaugos" value={data.cancellations} />
            <StatTile label="Pajamos (apmokėta)" value={formatMoney(data.revenuePaid)} />
            <StatTile label="Neapmokėta" value={formatMoney(data.revenueOutstanding)} />
          </div>
          <Card>
            <CardHeader>
              <CardTitle>Sutaupymai pagal mėnesius</CardTitle>
              <CardDescription>Visų klientų suma.</CardDescription>
            </CardHeader>
            <CardContent>
              <SavingsChart months={data.months} />
            </CardContent>
          </Card>
          <Card>
            <CardHeader>
              <CardTitle>Pagal paslaugas</CardTitle>
            </CardHeader>
            <CardContent>
              <table className="w-full text-left text-sm">
                <thead className="border-b text-muted-foreground">
                  <tr>
                    <th className="py-1 font-medium">Paslauga</th>
                    <th className="py-1 text-right font-medium">Sutaupyta</th>
                    <th className="py-1 text-right font-medium">Per metus</th>
                  </tr>
                </thead>
                <tbody>
                  {data.byCategory.map((c) => (
                    <tr key={c.category} className="border-b last:border-0">
                      <td className="py-1.5">{CATEGORY_LABELS[c.category]}</td>
                      <td className="py-1.5 text-right tabular-nums">{formatMoney(c.toDate)}</td>
                      <td className="py-1.5 text-right tabular-nums">{formatMoney(c.annualRate)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </CardContent>
          </Card>
        </>
      )}
      <Card>
        <CardHeader>
          <CardTitle>Mėnesio ataskaitos</CardTitle>
          <CardDescription>
            Ruošiamos automatiškai mėnesio pradžioje. Rankiniu būdu – paruošia trūkstamas praėjusio mėnesio ataskaitas.
          </CardDescription>
        </CardHeader>
        <CardContent>
          <Button size="sm" variant="outline" disabled={busy} onClick={() => void generate()}>
            {busy ? "Ruošiama…" : "Paruošti dabar"}
          </Button>
        </CardContent>
      </Card>
    </div>
  );
}
