import type { Metadata } from "next";
import { Suspense } from "react";

import { FullPageSpinner } from "@/components/auth/route-guards";
import { RegisterForm } from "./register-form";

export const metadata: Metadata = { title: "Registracija" };

export default function RegisterPage() {
  return (
    <Suspense fallback={<FullPageSpinner />}>
      <RegisterForm />
    </Suspense>
  );
}
