# frontend

Next.js (App Router) + TypeScript + Tailwind CSS v4 + shadcn/ui.

```bash
npm install        # iš repozitorijos šaknies
npm run dev        # http://localhost:3000
```

shadcn/ui komponentai pridedami taip (paleisti `frontend/` kataloge):

```bash
npx shadcn@latest add card
```

Konfigūracija: `components.json`; komponentai – `src/components/ui/`; `cn()` – `src/lib/utils.ts`.

## Aplinkos kintamieji

```bash
cp .env.example .env.local
```

| Kintamasis | Paskirtis |
|------------|-----------|
| `NEXT_PUBLIC_API_URL` | Backend API adresas (numatytai `http://localhost:5109`) |

Backend'e šio frontend'o kilmė turi būti `Cors__AllowedOrigins` sąraše.

## Puslapiai ir maršrutų apsauga

| Kelias | Prieiga | Paskirtis |
|--------|---------|-----------|
| `/login`, `/register`, `/forgot-password` | tik neprisijungusiems | Prisijungimas, registracija, atkūrimo nuoroda |
| `/reset-password?token=...` | visiems | Naujas slaptažodis pagal laiško nuorodą |
| `/dashboard`, `/settings` | prisijungusiems (`Customer`, `Admin`) | Apžvalga; profilis, slaptažodis, namų ūkio nustatymai |
| `/admin` | tik `Admin` | Vartotojai ir jų vaidmenys |

- `src/components/auth/auth-provider.tsx` – `AuthProvider` / `useAuth()`: sesijos būsena, `login`, `register`,
  `logout`. Paleidus sesija atkuriama per `authApi.me()`.
- `src/components/auth/route-guards.tsx` – `RequireAuth` (neprisijungęs → `/login?next=...`; be reikiamo `role` →
  „Prieiga uždrausta“) ir `GuestOnly`. Grupė `src/app/(app)/` apgaubta `RequireAuth`, `src/app/(app)/admin/` –
  `RequireAuth role="Admin"`.
- Sesija laikoma backend'o nustatytuose **HttpOnly slapukuose** – frontend'as žetonų nemato ir nesaugo
  (`localStorage` nenaudojamas). Ar vartotojas prisijungęs, sužinoma iš `authApi.me()` (401 – neprisijungęs).
- Maršrutų apsauga vyksta kliento pusėje ir skirta tik naudotojo patirčiai – **tikroji apsauga yra backend'e**
  (JWT + `Customer` / `Admin` politikos).
- `?next=` priimamas tik kaip vidinis kelias (`src/lib/auth/redirect.ts`).

## API klientas

`src/lib/api/`:

- `client.ts` – `api.get/post/put/delete` ir `apiFetch`: JSON, `credentials: "include"`, automatinis sesijos
  atnaujinimas gavus 401, klaidos kaip `ApiError` (su Problem Details ir `fieldErrors`).
- `auth.ts` – `authApi.register/login/logout/me/forgotPassword/resetPassword/updateProfile/changePassword`.
- `households.ts` – `householdsApi.mine/get/update/members`; `admin.ts` – `adminApi.users/setRole`.
- `types.ts` – backend'o DTO tipai.

```ts
import { authApi, api, ApiError, type Contract } from "@/lib/api";

const user = await authApi.login({ email, password });
const contracts = await api.get<Contract[]>(`/api/households/${user.householdId}/contracts`);
```
