import type { Metadata } from "next";
import { Suspense } from "react";

import { FullPageSpinner } from "@/components/auth/route-guards";
import { ForgotPasswordForm } from "./forgot-password-form";

export const metadata: Metadata = { title: "Slaptažodžio atkūrimas" };

export default function ForgotPasswordPage() {
  return (
    <Suspense fallback={<FullPageSpinner />}>
      <ForgotPasswordForm />
    </Suspense>
  );
}
