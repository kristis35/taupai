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
| `Ai__ApiKey` | Anthropic (Claude API) raktas dokumentų duomenų ištraukimui; tuščias – imamas `ANTHROPIC_API_KEY`, o be jo ištraukimas išjungtas |
| `Ai__Model` | Modelis (numatytai `claude-opus-5-5`) |
| `Ai__MaxConcurrency` | Kiek dokumentų apdorojama vienu metu (numatytai 2) |
| `Ai__MaxAttempts` | Kiek kartų bandoma apdoroti dokumentą, kol užduotis baigiama klaida (numatytai 4; kartojamos tik laikinos klaidos) |
| `Ai__RetryBaseDelay` / `Ai__RetryMaxDelay` | Pauzė prieš pakartojimą, dvigubinama kiekvieną kartą (numatytai `00:00:30` / `00:15:00`) |
| `Ai__RequestTimeout` | Vienos Claude API užklausos laiko limitas (numatytai `00:05:00`) |
| `Ai__JobLease` | Kiek laiko užduotis rezervuojama apdorojančiai API kopijai; nukritus – perimama kitos (numatytai `00:15:00`) |
| `Ai__PollInterval` | Kas kiek laiko tikrinama užduočių eilė DB (numatytai `00:00:10`) |
| `RateLimiting__AuthPermitsPerMinute` | `/api/auth/*` užklausų limitas vienam IP (numatytai 20/min) |
| `RateLimiting__AuthStrictPermitsPerMinute` | Prisijungimas, MFA kodai, slaptažodžio atkūrimas (numatytai 10/min vienam IP) |
| `RateLimiting__UploadsPer10Minutes` | Dokumentų įkėlimai vienam vartotojui (numatytai 30 / 10 min.) |
| `RateLimiting__ExpensivePer10Minutes` | AI ištraukimas, palyginimai, keitimo užklausos vienam vartotojui (numatytai 30 / 10 min.) |
| `RateLimiting__GlobalPermitsPerMinute` | Bendras limitas vienam vartotojui / IP (numatytai 300/min) |
| `Mfa__RequiredForAdmins` | Ar `/api/admin/*` reikalauja MFA patvirtintos sesijos (numatytai `true`) |
| `Mfa__Issuer`, `Mfa__ChallengeMinutes` | Pavadinimas autentifikavimo programėlėje; kiek galioja antrasis prisijungimo žingsnis (5 min.) |
| `Lockout__MaxFailedAttempts`, `Lockout__LockoutMinutes` | Paskyros užrakinimas po nesėkmingų prisijungimų (10 kartų → 15 min.) |
| `Antivirus__Mode` | `Disabled` arba `ClamAv`; ne Development aplinkoje `Disabled` neleidžia startuoti, nebent `Antivirus__AllowDisabledInProduction=true` |
| `Antivirus__Host`, `Antivirus__Port`, `Antivirus__Timeout` | `clamd` adresas (numatytai `localhost:3310`, 60 s) |
| `Documents__EncryptAtRest` | Šifruoti dokumentus saugykloje (numatytai `true`) |
| `DataProtection__KeysPath` | Šifravimo raktų katalogas (MFA paslaptys, dokumentai). **Be jų duomenų neatkursite – įtraukti į kopijas** |
| `Retention__*` | Duomenų saugojimo terminai, žr. [`docs/duomenu-saugojimas.md`](../docs/duomenu-saugojimas.md) |
| `Database__MigrateOnStartup` | Pritaikyti migracijas paleidžiant (bet kurioje aplinkoje) |
| `Logging__Format` | `json` – vienos eilutės JSON žurnalai (produkcijai) |
| `ReverseProxy__Enabled`, `ReverseProxy__KnownNetworks` | Pasitikėti `X-Forwarded-*` antraštėmis iš nurodytų tinklų (už Caddy) |
| `Metrics__Enabled` | Prometheus metrikos `/metrics` |

Nustatymai validuojami paleidžiant – pvz. per trumpas `Jwt:SigningKey` neleidžia API startuoti.

## Sveikatos patikros

| Kelias | Paskirtis |
|--------|-----------|
| `/health/live` | Liveness – procesas veikia (be priklausomybių) |
| `/health/ready` | Readiness – pasiekiama DB |
| `/health` | Visos patikros (įskaitant ClamAV – nepasiekiamas rodomas kaip `Degraded`) |
| `/metrics` | Prometheus metrikos (jei `Metrics__Enabled`; per Caddy neprieinama) |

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

## Saugumas (REL-01, REL-02)

- **Savininko patikra**: kiekvienas namų ūkio maršrutas tikrina, ar objektas priklauso vartotojo namų ūkiui
  (`[HouseholdAccess]` + užklausos su `HouseholdId`); svetimas objektas → 404, ne 403 (neatskleidžiama, kad jis yra).
  Kiekvienai užklausai sesijos vaidmuo, namų ūkis ir MFA būsena palyginami su DB (`SessionValidator`), todėl
  atimtos teisės ar ištrinta paskyra galioja iš karto, nelaukiant žetono pabaigos.
- **MFA (TOTP, RFC 6238)**: įjungiama nustatymuose (QR kodas + 10 vienkartinių atsarginių kodų). Administratoriui be
  MFA `/api/admin/*` grąžina 403, o frontend'as rodo įjungimo langą. Prisijungus su įjungtu MFA `login` grąžina 202
  `{ mfaRequired: true }` ir trumpalaikį `sa_mfa` slapuką; sesija išduodama tik po `mfa/verify`. Panaudotas kodas
  antrą kartą nepriimamas. Paslaptys DB šifruojamos (ASP.NET Data Protection). Administratorius gali atstatyti kito
  vartotojo MFA (`POST /api/admin/users/{id}/mfa/reset`, žurnaluojama).
- **Užklausų limitai**: žr. `RateLimiting__*`; viršijus – 429 su `Retry-After`. Po 10 nesėkmingų prisijungimų paskyra
  užrakinama 15 min.
- **Failai**: tipas pagal turinį, dydžio limitas, PDF be JavaScript / automatinių veiksmų / įterptų failų, nešifruoti,
  ribotas puslapių ir paveikslėlio matmenų skaičius (`ContentInspector`). Tada ClamAV (`INSTREAM`): rastas virusas →
  400, skeneris nepasiekiamas → 503 (failas nesaugomas, *fail closed*). Saugykloje failai šifruojami.
- **HTTP**: saugumo antraštės (CSP API atsakymams, `X-Frame-Options: DENY`, `Referrer-Policy`, HSTS per Caddy).

## Privatumas (REL-03)

- `GET /api/account/export` – visų vartotojo ir namų ūkio duomenų kopija JSON (BDAR 15 ir 20 str.); vidiniai
  administratorių komentarai ir paslaugos mokesčiai neįtraukiami.
- `DELETE /api/account` (`{ password }`) – `Owner` ištrina visą namų ūkį su dokumentais (jei vykdoma keitimo užklausa –
  409, pirmiausia ją atšaukti), `Member` – tik save.
- Registracijai būtinas sutikimas su sąlygomis (`acceptTerms`); įrašoma versija ir laikas. Pasikeitus
  `LegalDocuments.Version`, vartotojas mato juostą ir patvirtina iš naujo (`POST /api/account/accept-terms`).
- **Privatumo politika ir sąlygos – juodraščiai**, kuriuos turi peržiūrėti teisininkas
  (`frontend/src/app/(legal)/`; laužtiniuose skliaustuose – trūkstami įmonės duomenys).
- Saugojimo terminai ir automatinis valymas – [`docs/duomenu-saugojimas.md`](../docs/duomenu-saugojimas.md).

## Testai

```bash
# Reikia PostgreSQL (kaip infrastructure/docker); kiekvienas testų rinkinys kuria laikiną DB
dotnet test --project backend/tests/SaskaituAgentas.Api.Tests
```

Unit testai: taupymo skaičiavimas ir pasiūlymų tinkamumas, TOTP, failų patikra. Integraciniai (tikras API +
PostgreSQL, netikras AI ir antivirusas): savininko patikra, MFA, užrakinimas, limitai, failai, privatumas ir pilnas
kliento kelias. Kitą DB galima nurodyti `TEST_DATABASE`. E2E naršyklės testai – [`e2e/`](../e2e).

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
| POST | `/api/auth/mfa/verify` | Antrasis prisijungimo žingsnis (`{ code }` – TOTP arba atsarginis kodas) |
| GET | `/api/auth/mfa` | MFA būsena 🔒 |
| POST | `/api/auth/mfa/setup` | Nauja MFA paslaptis ir QR nuoroda 🔒 |
| POST | `/api/auth/mfa/enable` | Įjungti MFA (`{ code }`), grąžina atsarginius kodus 🔒 |
| POST | `/api/auth/mfa/disable` | Išjungti MFA (`{ password, code }`) 🔒 |
| POST | `/api/auth/mfa/recovery-codes` | Nauji atsarginiai kodai (`{ code }`) 🔒 |
| GET | `/api/auth/me` | Prisijungęs vartotojas 🔒 |
| PUT | `/api/auth/me` | Profilio keitimas (vardas, el. paštas) 🔒 |
| POST | `/api/auth/change-password` | Slaptažodžio keitimas 🔒 |
| GET | `/api/legal` | Galiojanti sąlygų / privatumo politikos versija |
| GET | `/api/account/export` | Visų duomenų kopija (JSON) 🔒 |
| DELETE | `/api/account` | Paskyros ištrynimas (`{ password }`) 🔒 |
| POST | `/api/account/accept-terms` | Sutikimas su naujausia sąlygų versija 🔒 |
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
| GET | `/api/extraction/capabilities` | Ar AI ištraukimas įjungtas ir kokioms paslaugoms 🔒 |
| POST | `/api/households/{id}/documents/{documentId}/extraction` | Paleisti AI duomenų ištraukimą (`{ category? }`), 202 🔒 |
| GET | `/api/households/{id}/documents/{documentId}/extraction` | Ištraukimo būsena, AI rezultatas, patikimumas ir patikros būsena 🔒 |
| POST | `/api/households/{id}/documents/{documentId}/extraction/cancel` | Atšaukti eilėje laukiantį apdorojimą 🔒 |
| PUT | `/api/households/{id}/documents/{documentId}/extraction/review` | Patvirtinti / pataisyti (`Confirm`, `result`, `applyToContract`) arba atmesti (`Reject`) AI duomenis 🔒 |
| GET | `/api/households/{id}/extractions` | Namų ūkio dokumentų apdorojimo užduotys ir laukiantys patikros 🔒 |
| GET | `/api/admin/users?search=&skip=&take=` | Vartotojų sąrašas 🔒 `Admin` |
| PUT | `/api/admin/users/{id}/role` | Vartotojo vaidmuo (`Customer` / `Admin`) 🔒 `Admin` |
| POST | `/api/admin/users/{id}/mfa/reset` | Atstatyti vartotojo MFA (praradus telefoną) 🔒 `Admin` |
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

### AI duomenų ištraukimas iš dokumentų

Iš įkeltos sąskaitos ar sutarties (elektra, mobilusis ryšys, internetas) ištraukiami tiekėjas, planas, kaina,
naudojimas ir sutarties datos – tik tie, kurie dokumente pateikti (kitų laukų reikšmė `null`).

- **Teksto ištraukimas** (`Extraction/DocumentTextExtractor.cs`, PdfPig): PDF su teksto sluoksniu AI siunčiamas kaip
  tekstas (pigiau, tekstas išsaugomas `extracted_text`). Skenuotas PDF (teksto mažiau nei `Ai:MinPdfTextChars`) ir
  JPG/PNG siunčiami kaip failas – AI pats atpažįsta tekstą. `textSource` atsakyme: `PdfText` arba `File`.
- **AI** (`Extraction/AnthropicDocumentAiExtractor.cs`): Claude API su struktūrizuotu atsakymu (JSON schema), todėl
  atsakymas visada atitinka schemą. Įjungtas serverio pusės atsarginis modelis (`fallbacks: "default"`), jei
  saugumo filtras atsisakytų apdoroti dokumentą. Dokumento turinys laikomas nepatikimais duomenimis.
- **Schemos** (`Extraction/ExtractionSchemas.cs`) – atskiros elektrai, mobiliajam ryšiui ir internetui. Bendra dalis:
  `documentKind`, `matchesCategory`, `provider`, `planName`, `contractNumber`, `customerNumber`, `documentDate`,
  `billingPeriod`, `pricing` (mėnesio kaina, mokėtina suma, nuolaida), `contractTerms` (pradžia, pabaiga, terminas,
  pratęsimas, įspėjimas, nutraukimo mokestis), `confidence`, `notes`. Paslaugai būdingi `plan` ir `usage`:
  - elektra – kainos tipas, laiko zonos, kaina už kWh (dieninė / naktinė / persiuntimo), pastovusis mokestis;
    suvartota kWh (iš viso, dieninė, naktinė, per metus), sumos už energiją ir persiuntimą;
  - mobilusis ryšys – numerių skaičius, duomenys / pokalbiai / SMS (arba neriboti), ES tarptinklinis, 5G;
    išnaudota, papildomi mokesčiai, įrenginio įmokos;
  - internetas – technologija, greičiai (Mb/s), duomenų limitas, TV, įrangos nuoma; išnaudota, papildomi mokesčiai.
- **Patikra** (`ExtractionResultSanitizer`): netikros datos, neigiami skaičiai ir tušti tekstai pakeičiami `null`.
- **Apdorojimo užduotys** (`ExtractionProcessor`, `ExtractionWorker`): `POST` grąžina 202 (`Pending`). Užduotys
  saugomos DB; darbuotojai (`Ai:MaxConcurrency`) jas rezervuoja `UPDATE … FOR UPDATE SKIP LOCKED` užklausa
  (`locked_until`), todėl galima paleisti kelias API kopijas, o nukritusios kopijos užduotis perimama pasibaigus
  rezervacijai. Stabdant API nebaigta užduotis grąžinama į eilę. Kol apdorojama, pakartotinis `POST` → 409;
  laukiančią užduotį galima atšaukti (`…/extraction/cancel`). Kategorija – iš užklausos arba susietos sutarties;
  TV ir prenumeratoms → 400. Be API rakto → 503.
- **Klaidos**: kiekviena klaida turi kodą (`errorCode`) ir vartotojui skirtą pranešimą (`error`). Laikinos
  (`AiUnavailable` – 429 / 5xx / tinklas / laiko limitas, `InvalidResponse`, `Unexpected`) kartojamos su didėjančia
  pauze (`nextAttemptAt`, iki `Ai:MaxAttempts` bandymų); kitos (`Refused`, `TooLarge`, `UnsupportedFile`,
  `FileMissing`, `AiError`, `AiNotConfigured`) užduotį baigia `Failed` iš karto.
- **Patikimumas**: AI grąžina bendrą `confidence` ir `uncertainFields` (laukų keliai, kuriais abejoja); jie saugomi
  stulpeliuose `confidence`, `uncertain_fields`.
- **Vartotojo patikra** (`PUT …/extraction/review`): `Confirm` su visais duomenimis – patikrinama pagal schemą,
  išsaugoma `verified_result_json` (AI rezultatas `result_json` lieka nepakeistas), pakeisti laukai –
  `corrected_fields`, būsena `Confirmed` arba `Corrected`; `applyToContract` – susietos sutarties laukai
  (teikėjas, planas, kaina, datos, nuolaida, nutraukimo sąlygos), kuriuos atnaujinti patvirtintomis reikšmėmis
  (per tą pačią validaciją kaip sutarties redagavimas). `Reject` – `Rejected`. Paleidus ištraukimą iš naujo patikra
  nunulinama.
- Rezultatas saugomas lentelėje `document_extractions` (`jsonb`), ištrinamas kartu su dokumentu.
  Dokumentų sąraše grąžinami `extractionStatus` ir `verificationStatus`.
