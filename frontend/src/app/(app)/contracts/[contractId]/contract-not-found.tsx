import Link from "next/link";

import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";

export function ContractNotFound() {
  return (
    <Card>
      <CardHeader>
        <CardTitle>Sutartis nerasta</CardTitle>
        <CardDescription>Ji galėjo būti ištrinta arba priklauso kitam namų ūkiui.</CardDescription>
      </CardHeader>
      <CardContent>
        <Button asChild variant="outline">
          <Link href="/contracts">Į sutarčių sąrašą</Link>
        </Button>
      </CardContent>
    </Card>
  );
}
