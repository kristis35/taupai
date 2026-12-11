"use client";

import { useEffect, useState } from "react";

import { Alert } from "@/components/ui/alert";
import { adminApi, type AdminDashboard as Dashboard } from "@/lib/api";
import { CATEGORY_LABELS, formatMoney } from "@/lib/contracts/format";
import { errorMessage } from "@/lib/errors";
import { SWITCH_STATUS_LABELS } from "@/lib/switching/format";
import { StatTile } from "./stat-tile";

export function AdminDashboard() {
  const [data, setData] = useState<Dashboard | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    adminApi.dashboard().then(
      (d) => !cancelled && setData(d),
      (e) => !cancelled && setError(errorMessage(e, "Nepavyko įkelti apžvalgos.")),
    );
    return () => {
      cancelled = true;
    };
  }, []);

  if (error) return <Alert variant="destructive">{error}</Alert>;
  if (!data) return <p className="text-muted-foreground">Kraunama…</p>;

  const status = (s: keyof typeof SWITCH_STATUS_LABELS) =>
    data.switchRequestsByStatus.find((x) => x.status === s)?.count ?? 0;
  const categories = data.contractsByCategory.filter((c) => c.count > 0);

  return (
    <div className="grid gap-8">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">Apžvalga</h1>
        <p className="text-muted-foreground">Klientai, sutartys, užklausos ir rezultatai.</p>
      </div>

      <Section title="Klientai ir sutartys">
        <StatTile
          label="Klientai (namų ūkiai)"
          value={data.households}
          hint={`+${data.newHouseholds} per ${data.periodDays} d. · ${data.users} vartotojai`}
          href="/admin/clients"
        />
        <StatTile
          label="Sutartys"
          value={data.contracts}
          hint={
            categories.length > 0
              ? categories.map((c) => `${CATEGORY_LABELS[c.category]} ${c.count}`).join(" · ")
              : "Sutarčių dar nėra"
          }
        />
        <StatTile
          label="Baigiasi sutartys"
          value={data.contractsExpiringSoon}
          hint={`Per artimiausias ${data.periodDays} d.`}
        />
        <StatTile label="Sutarčių suma per mėnesį" value={formatMoney(data.monthlySpend)} hint="Visų klientų" />
        <StatTile
          label="Dokumentai"
          value={data.documents}
          hint={`${data.extractionsToVerify} AI ištraukimų laukia kliento patikros`}
        />
      </Section>

      <Section title="Keitimo užklausos">
        <StatTile
          label="Atviros užklausos"
          value={data.openSwitchRequests}
          hint={`Iš viso ${data.switchRequests}`}
          href="/admin/switch-requests"
        />
        <StatTile
          label={SWITCH_STATUS_LABELS.New}
          value={status("New")}
          href="/admin/switch-requests?status=New"
          attention={status("New") > 0}
        />
        <StatTile label="Peržiūrima" value={status("Reviewing")} href="/admin/switch-requests?status=Reviewing" />
        <StatTile
          label="Laukiama kliento"
          value={status("AwaitingCustomer")}
          href="/admin/switch-requests?status=AwaitingCustomer"
        />
        <StatTile label="Vykdoma" value={status("InProgress")} href="/admin/switch-requests?status=InProgress" />
        <StatTile
          label="Užbaigta / atšaukta"
          value={`${status("Completed")} / ${status("Cancelled")}`}
          href="/admin/switch-requests?status=Completed"
        />
      </Section>

      <Section title="Rekomendacijos ir katalogas">
        <StatTile
          label="Rekomendacijų juodraščiai"
          value={data.recommendationDrafts}
          hint="Laukia patvirtinimo prieš siunčiant"
          href="/admin/recommendations?status=Draft"
          attention={data.recommendationDrafts > 0}
        />
        <StatTile
          label="Išsiųstos rekomendacijos"
          value={data.recommendationsSent}
          hint={`Per ${data.periodDays} d.`}
          href="/admin/recommendations?status=Sent&origin=Admin"
        />
        <StatTile label="Aktyvūs pasiūlymai" value={data.activePlans} href="/admin/offers" />
        <StatTile
          label="Senos kainos"
          value={data.plansWithStalePrices}
          hint={`Kaina netikrinta ilgiau nei ${data.stalePriceDays} d.`}
          href="/admin/offers"
          attention={data.plansWithStalePrices > 0}
        />
      </Section>

      <Section title="Sutaupymas ir paslaugos mokestis">
        <StatTile
          label="Numatytas sutaupymas"
          value={formatMoney(data.expectedSavings)}
          hint={`${data.completedSwitches} užbaigtų keitimų, pagal patvirtintas suvestines`}
        />
        <StatTile
          label="Faktinis sutaupymas per metus"
          value={formatMoney(data.actualAnnualSavings)}
          hint={`Užregistruota ${data.completedWithActualSavings} iš ${data.completedSwitches}`}
          href="/admin/switch-requests?status=Completed"
          attention={data.completedWithActualSavings < data.completedSwitches}
        />
        <StatTile label="Paslaugos mokesčiai" value={formatMoney(data.serviceFees)} hint="Įvesti rankiniu būdu" />
        <StatTile label="Neapmokėti mokesčiai" value={formatMoney(data.serviceFeesUnpaid)} />
      </Section>
    </div>
  );
}

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="grid gap-3">
      <h2 className="text-lg font-semibold">{title}</h2>
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">{children}</div>
    </section>
  );
}
