import type { Metadata } from "next";
import { Suspense } from "react";

import { FullPageSpinner } from "@/components/auth/route-guards";
import { ResetPasswordForm } from "./reset-password-form";

export const metadata: Metadata = { title: "Naujas slaptažodis" };

export default function ResetPasswordPage() {
  return (
    <Suspense fallback={<FullPageSpinner />}>
      <ResetPasswordForm />
    </Suspense>
  );
}
