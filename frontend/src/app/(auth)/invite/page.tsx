import type { Metadata } from "next";
import { Suspense } from "react";

import { FullPageSpinner } from "@/components/auth/route-guards";
import { InviteView } from "./invite-view";

export const metadata: Metadata = { title: "Kvietimas į namų ūkį" };

export default function InvitePage() {
  return (
    <Suspense fallback={<FullPageSpinner />}>
      <InviteView />
    </Suspense>
  );
}
