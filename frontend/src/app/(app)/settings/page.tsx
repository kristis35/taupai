import type { Metadata } from "next";

import { HouseholdMembersCard } from "./household-members-card";
import { HouseholdSettingsForm } from "./household-settings-form";
import { MfaCard } from "./mfa-card";
import { PasswordForm } from "./password-form";
import { PrivacyCard } from "./privacy-card";
import { ProfileForm } from "./profile-form";

export const metadata: Metadata = { title: "Nustatymai" };

export default function SettingsPage() {
  return (
    <div className="grid gap-6">
      <div>
        <h1 className="text-2xl font-semibold tracking-tight">Nustatymai</h1>
        <p className="text-muted-foreground">Jūsų profilis, saugumas ir namų ūkio duomenys.</p>
      </div>
      <ProfileForm />
      <PasswordForm />
      <MfaCard />
      <HouseholdSettingsForm />
      <HouseholdMembersCard />
      <PrivacyCard />
    </div>
  );
}
