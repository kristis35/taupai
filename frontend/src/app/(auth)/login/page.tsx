import type { Metadata } from "next";
import { Suspense } from "react";

import { FullPageSpinner } from "@/components/auth/route-guards";
import { LoginForm } from "./login-form";

export const metadata: Metadata = { title: "Prisijungimas" };

export default function LoginPage() {
  return (
    <Suspense fallback={<FullPageSpinner />}>
      <LoginForm />
    </Suspense>
  );
}
