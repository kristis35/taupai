# backend

Serverio dalis: ASP.NET Core Web API (.NET 10) + PostgreSQL per EF Core (Npgsql).

## Struktūra

```
backend/
├── SaskaituAgentas.slnx
├── dotnet-tools.json                 # lokalus dotnet-ef įrankis
└── src/SaskaituAgentas.Api/
    ├── Auth/                         # JWT, žetonai, prieigos prie namų ūkio filtras, el. paštas
    ├── Configuration/                # .env skaitytuvas, CORS, health checks, OpenAPI
    ├── Controllers/                  # HTTP sluoksnis (ploni kontroleriai)
    ├── Services/                     # verslo logika, ServiceResult
    ├── Repositories/                 # duomenų prieiga per EF Core
    ├── Storage/                      # privati dokumentų saugykla, failų tipo atpažinimas
    ├── Data/
    │   ├── AppDbContext.cs
    │   ├── Configurations/           # IEntityTypeConfiguration<T>
    │   ├── Migrations/               # EF Core migracijos
    │   └── DesignTimeDbContextFactory.cs
    ├── Models/                       # domeno esybės (User, Household, Provider, Contract, Document, žetonai)
    └── Dtos/                         # užklausų / atsakymų modeliai
```

Srautas: `Controller → Service → Repository → AppDbContext`. Priklausomybės registruojamos `Program.cs`.
Lentelių ir stulpelių pavadinimai DB – `snake_case` (EFCore.NamingConventions).

## Paleidimas lokaliai

Reikia [.NET 10 SDK](https://dotnet.microsoft.com/download) ir Docker.

```bash
# 1. PostgreSQL (iš repozitorijos šaknies)
docker compose -f infrastructure/docker/docker-compose.yml up -d

# 2. API (iš backend/)
cd backend
cp .env.example .env   # neprivaloma Development aplinkoje
dotnet tool restore
dotnet run --project src/SaskaituAgentas.Api
```

- API: <http://localhost:5109>
- Swagger UI: <http://localhost:5109/swagger> (OpenAPI schema – `/openapi/v1.json`). Prisijunkite per
  `POST /api/auth/login` – sesijos slapukas toliau siunčiamas automatiškai.
- Užklausų pavyzdžiai – `src/SaskaituAgentas.Api/SaskaituAgentas.Api.http`.

`Development` aplinkoje migracijos pritaikomos automatiškai paleidžiant (`Database:MigrateOnStartup`).

## Konfigūracija ir `.env`

Paleidžiant API ieško `.env` failo nuo darbinio katalogo aukštyn iki repozitorijos šaknies ir jo reikšmes įrašo į
aplinkos kintamuosius (jau nustatyti kintamieji neperrašomi). Raktai – ASP.NET Core konfigūracijos keliai su `__`
vietoje `:`. Šablonas – [`.env.example`](.env.example).

| Raktas | Paskirtis |
|--------|-----------|
| `ConnectionStrings__Default` | PostgreSQL prisijungimo eilutė |
| `Jwt__SigningKey` | JWT parašo raktas, ≥ 32 simboliai (**privalomas ne Development aplinkoje**) |
| `Jwt__AccessTokenMinutes`, `Jwt__RefreshTokenDays` | Žetonų galiojimas (numatytai 15 min / 30 d.) |
| `Cors__AllowedOrigins` | Frontend kilmės, atskirtos kableliais |
| `PasswordReset__ResetUrl` | Frontend puslapis, į kurį veda atkūrimo laiško nuoroda |
| `Swagger__Enabled` | Įjungti Swagger UI ne Development aplinkoje |
| `SessionCookies__Secure` | Slapukų `Secure` atributas (numatytai `true`; `Development` – `false`) |
| `SessionCookies__SameSite` | `Lax` (numatytai), `Strict` arba `None` (tik su `Secure=true`) |
| `SessionCookies__Domain` | Slapukų domenas; tuščias – tik API serveris (rekomenduojama) |
| `Admin__Emails` | El. paštai (per kablelį), kurie registruojantis / prisijungiant gauna `Admin` vaidmenį |
| `Documents__StoragePath` | Privačios dokumentų saugyklos katalogas (numatytai `storage/documents` API kataloge) |
| `Documents__MaxFileSizeBytes` | Didžiausias įkeliamo failo dydis (numatytai 10 MB, ne daugiau nei 50 MB) |
| `RateLimiting__AuthPermitsPerMinute` | `/api/auth/*` užklausų limitas vienam IP (numatytai 20/min) |

Nustatymai validuojami paleidžiant – pvz. per trumpas `Jwt:SigningKey` neleidžia API startuoti.

## Sveikatos patikros

| Kelias | Paskirtis |
|--------|-----------|
| `/health/live` | Liveness – procesas veikia (be priklausomybių) |
| `/health/ready` | Readiness – pasiekiama DB |
| `/health` | Visos patikros |

Atsakymas – JSON (`status`, `checks`); nesveikas – HTTP 503.

## Autentifikacija

- Registracija sukuria vartotoją **ir jo namų ūkį** (vartotojas tampa `Owner`). Vienas vartotojas – vienas namų ūkis.
- Slaptažodžiai maišomi `PasswordHasher` (PBKDF2). Minimalus ilgis – 8 simboliai.
- **Sesija – HttpOnly slapukuose** (JavaScript'ui nepasiekiami, todėl XSS negali pavogti žetonų):
  - `sa_access` – trumpalaikis JWT prieigos žetonas (15 min.), `Path=/`;
  - `sa_refresh` – ilgalaikis atnaujinimo žetonas (30 d.), `Path=/api/auth` (į kitus maršrutus nesiunčiamas).

  Abu `HttpOnly`, `SameSite=Lax`, `Secure` (išskyrus `Development` per `http://`). Atsakymų turinyje žetonų nėra –
  `login`/`register`/`refresh` grąžina tik vartotoją ir galiojimo laikus. DB saugomos tik atnaujinimo / atkūrimo
  žetonų SHA-256 maišos.
- **CSRF**: `SameSite=Lax` + keičiančios užklausos (POST/PUT/PATCH/DELETE) su svetima `Origin` antrašte atmetamos
  (403); leidžiamos tik `Cors__AllowedOrigins` kilmės ir pats API.
- Frontend'as ir API turi būti toje pačioje svetainėje (pvz. `localhost:3000` ir `localhost:5109`, arba
  `saskaituagentas.lt` ir `api.saskaituagentas.lt`), kitaip naršyklė `SameSite=Lax` slapukų nesiųs.
- `refresh` rotuoja žetoną; pakartotinai pateikus jau panaudotą žetoną atšaukiamos visos vartotojo sesijos
  (išskyrus per pirmas 30 s po rotacijos – tai lygiagrečios užklausos iš kelių kortelių, ne vagystė).
- `logout` atšaukia atnaujinimo žetoną ir ištrina slapukus.
- `forgot-password` visada grąžina 202 (neatskleidžia, ar paskyra yra). Nuoroda galioja 60 min., vienkartinė;
  pakeitus slaptažodį atjungiamos visos sesijos. **Laiškai kol kas tik rašomi į žurnalą** (`LoggingEmailSender`) –
  tikras siuntėjas bus prijungtas vėliau.
- Namų ūkio ir sutarčių maršrutai reikalauja prisijungimo ir leidžia prieigą tik prie savo namų ūkio
  (svetimas → 404). Namų ūkio nustatymus keisti ir jį ištrinti gali tik `Owner`.
- Slaptažodžio keitimas (`change-password`) reikalauja dabartinio slaptažodžio, atjungia kitas sesijas ir grąžina
  naujus žetonus esamai.

### Vaidmenys

Du nepriklausomi lygiai:

| Lygis | Reikšmės | JWT teiginys | Kam naudojamas |
|-------|----------|--------------|----------------|
| Sistemos vaidmuo (`User.Role`) | `Customer`, `Admin` | `role` | Autorizacijos politikos: `Customer` (klientų maršrutai, leidžia ir `Admin`), `Admin` (`/api/admin/*`) |
| Vaidmuo namų ūkyje (`User.HouseholdRole`) | `Owner`, `Member` | `household_role` | `[HouseholdAccess(RequireOwner = true)]` |

Pirmasis administratorius sukuriamas per `Admin__Emails` (pvz. `Admin__Emails=vardas@imone.lt`): toks vartotojas
gauna `Admin` registruodamasis arba kitą kartą prisijungdamas. Kitus administratorius galima paskirti per
`PUT /api/admin/users/{id}/role`. Vaidmens pakeitimas įsigalioja nuo kito prieigos žetono (≤ 15 min.).
Neturint reikiamo vaidmens grąžinamas 403.

## Migracijos

```bash
cd backend
dotnet ef migrations add <Pavadinimas> -p src/SaskaituAgentas.Api -o Data/Migrations
dotnet ef database update -p src/SaskaituAgentas.Api
```

## API (v0)

| Metodas | Kelias | Aprašymas |
|---------|--------|-----------|
| POST | `/api/auth/register` | Registracija (+ namų ūkis), nustato sesijos slapukus |
| POST | `/api/auth/login` | Prisijungimas |
| POST | `/api/auth/refresh` | Pratęsia sesiją pagal `sa_refresh` slapuką |
| POST | `/api/auth/logout` | Atsijungimas, ištrina slapukus |
| POST | `/api/auth/forgot-password` | Slaptažodžio atkūrimo nuoroda |
| POST | `/api/auth/reset-password` | Naujas slaptažodis pagal nuorodos žetoną |
| GET | `/api/auth/me` | Prisijungęs vartotojas 🔒 |
| PUT | `/api/auth/me` | Profilio keitimas (vardas, el. paštas) 🔒 |
| POST | `/api/auth/change-password` | Slaptažodžio keitimas 🔒 |
| GET | `/api/households/me` | Savo namų ūkis 🔒 |
| GET/PUT/DELETE | `/api/households/{id}` | Namų ūkis ir jo nustatymai (PUT, DELETE – tik `Owner`) 🔒 |
| GET | `/api/households/{id}/members` | Namų ūkio nariai 🔒 |
| GET | `/api/providers?category=` | Teikėjų katalogas (aktyvūs; pagal paslaugą) 🔒 |
| GET | `/api/households/{id}/contracts?category=&search=` | Namų ūkio sutarčių sąrašas 🔒 |
| POST | `/api/households/{id}/contracts` | Nauja sutartis 🔒 |
| GET | `/api/households/{id}/contracts/summary` | Mėnesinių išlaidų suvestinė: sumos, kategorijos, 12 mėn. prognozė, besibaigiančios nuolaidos 🔒 |
| GET | `/api/households/{id}/contracts/{contractId}` | Detali peržiūra: `{ contract, provider, documents }` 🔒 |
| PUT/DELETE | `/api/households/{id}/contracts/{contractId}` | Sutarties redagavimas / trynimas 🔒 |
| GET | `/api/households/{id}/documents?contractId=` | Namų ūkio dokumentai 🔒 |
| POST | `/api/households/{id}/documents` | Įkėlimas (`multipart/form-data`: `file`, `type`, `contractId?`) 🔒 |
| GET/DELETE | `/api/households/{id}/documents/{documentId}` | Dokumento metaduomenys / trynimas 🔒 |
| GET | `/api/households/{id}/documents/{documentId}/content?download=` | Peržiūra (`inline`) arba atsisiuntimas (`download=true`) 🔒 |

| GET | `/api/admin/users?search=&skip=&take=` | Vartotojų sąrašas 🔒 `Admin` |
| PUT | `/api/admin/users/{id}/role` | Vartotojo vaidmuo (`Customer` / `Admin`) 🔒 `Admin` |
| GET | `/api/admin/households/{id}/documents` | Bet kurio namų ūkio dokumentai 🔒 `Admin` |
| GET | `/api/admin/documents/{documentId}/content?download=` | Bet kurio dokumento turinys (prieiga žurnaluojama) 🔒 `Admin` |

🔒 – reikia sesijos slapuko `sa_access` (arba `Authorization: Bearer <JWT>`). Klaidos grąžinamos kaip Problem Details (RFC 9457).

Sutarčių kategorijos: `Electricity`, `Mobile`, `Internet`, `Tv`, `Subscription`.

### Teikėjai, sutartys, dokumentai

| Esybė | Lentelė | Esmė |
|-------|---------|------|
| `Provider` | `providers` | Bendras teikėjų katalogas: `name` (unikalus), `categories` (`text[]`), `website`, `isActive`. Pradiniai Lietuvos teikėjai įrašomi migracija (`ProviderSeed`). |
| `Contract` | `contracts` | Namų ūkio sutartis: `category`, `providerId` (neprivalomas, `SET NULL`), `providerName`, `planName`, `contractNumber`, `monthlyCost`, `startDate`, `endDate`, `discountEndDate`, `monthlyCostAfterDiscount`, `terminationFee`, `terminationTerms`, `notes`. |
| `Document` | `documents` | Įkeltas failas (`Bill` / `Contract` / `Other`): metaduomenys ir `storageKey`. Priklauso namų ūkiui (`CASCADE`), gali būti susietas su sutartimi (ištrynus sutartį – `SET NULL`). |

- Sutarties teikėjas nurodomas `providerId` (iš `GET /api/providers`) **arba** laisvu tekstu `providerName`, jei teikėjo
  kataloge nėra. Su `providerId` pavadinimas nukopijuojamas iš katalogo; teikėjas turi teikti nurodytą paslaugą (kitaip 400).
- Atsakyme `status` (`Active` / `ExpiringSoon` / `Expired`) ir `daysUntilEnd` apskaičiuojami pagal `endDate`, šiandienos
  datą (Europe/Vilnius) ir namų ūkio `renewalReminderDays`. `documentCount` – susietų dokumentų skaičius.
- Nuolaida: `monthlyCost` – kaina su nuolaida, galiojanti iki `discountEndDate` (imtinai); `monthlyCostAfterDiscount`
  nurodoma tik kartu su `discountEndDate`. Atsakyme `currentMonthlyCost` – šiandien mokama kaina, `daysUntilDiscountEnd` –
  dienų iki nuolaidos pabaigos. `terminationFee` (€) ir `terminationTerms` – išankstinio nutraukimo sąlygos.

Namų ūkio nustatymai: `name`, `city` (neprivaloma), `residentCount` (1–20, neprivaloma),
`renewalReminderDays` (1–180, numatytai 30 – prieš kiek dienų iki sutarties pabaigos priminti).

### Dokumentų įkėlimas ir saugykla

- Leidžiami tik **PDF, JPG ir PNG**. Tipas nustatomas pagal failo turinį („magic bytes“), ne pagal pavadinimą ar
  kliento `Content-Type`; kitoks turinys → 400. Dydis – iki `Documents:MaxFileSizeBytes` (numatytai 10 MB).
- Failai laikomi **privačioje saugykloje** (`Documents:StoragePath`) – ne `wwwroot`, statiškai neatiduodami. Katalogai
  kuriami su `0700`, failai – `0600` teisėmis. Raktas `{namų ūkis}/{dokumentas}` generuojamas serverio, todėl
  vartotojo pateiktas pavadinimas niekada netampa keliu; originalus (išvalytas) pavadinimas saugomas tik DB.
- Turinį gauna **tik savininkas** – to namų ūkio nariai (`/api/households/{id}/documents/...`, svetimas → 404) –
  **arba administratorius** (`/api/admin/documents/...`; kiekviena prieiga įrašoma į žurnalą).
- Atsakymai: `Cache-Control: private, no-store`, `X-Content-Type-Options: nosniff`, `Content-Disposition` su
  UTF-8 pavadinimu; atsisiuntimas (`download=true`) – `attachment` ir `Content-Security-Policy: sandbox`.
- Ištrynus dokumentą ar namų ūkį, failai pašalinami ir iš saugyklos.
- Saugykla – `IDocumentStorage` (dabar `LocalDocumentStorage`); produkcijoje katalogas turi būti nuolatiniame tome
  arba pakeistas S3 tipo privačia saugykla.
