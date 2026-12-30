import type { Metadata } from "next";
import { Suspense } from "react";

import { TestCheckoutView } from "./test-checkout-view";

export const metadata: Metadata = { title: "Bandomasis mokėjimas" };

export default function TestCheckoutPage() {
  return (
    <Suspense>
      <TestCheckoutView />
    </Suspense>
  );
}
