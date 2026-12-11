# infrastructure

Diegimas, atsarginės kopijos ir monitoringas (REL-06). Talpinimo tiekėjas dar nepasirinktas, todėl viskas
paremta Docker Compose ir veikia bet kuriame Linux serveryje (VPS) su Docker.

| Katalogas | Kas |
|-----------|-----|
| `docker/` | Vietinė PostgreSQL kūrimui |
| `production/` | Produkcijos `docker-compose.yml`, `Caddyfile` (HTTPS), `.env.example` |
| `scripts/` | `backup.sh`, `backup-loop.sh`, `restore.sh` |
| `monitoring/` | Prometheus konfigūracija ir įspėjimų taisyklės |
| `../.github/workflows/` | CI (`ci.yml`) ir diegimas (`deploy.yml`) |

## Architektūra

```
internetas ──443──▶ caddy ──/api/*, /health/*──▶ api (ASP.NET) ──▶ postgres
                      │                            ├──▶ clamav (virusų skenavimas)
                      └──── visa kita ───────────▶ web (Next.js)
backup (kasdien) ──▶ pg_dump + api-data tomas ──▶ ./backups ──▶ (išorinė kopija – jūsų pasirinkta vieta)
prometheus + blackbox (neprivaloma, --profile monitoring)
```

Frontend ir API viename domene, todėl sesijos slapukai veikia be CORS. Viešai atidaryti tik 80 ir 443 prievadai.

## Pirmas paleidimas serveryje

1. Serveris su Docker Engine ir Compose (≥ 2 GB RAM; ClamAV naudoja ~1 GB). Domeno A/AAAA įrašai → serveris.
2. `git clone` į `/opt/taupai` (arba kitą katalogą – tada `DEPLOY_PATH` Secret).
3. `cd infrastructure/production && cp .env.example .env`, užpildykite (slaptažodžius generuokite `openssl rand`).
   `BACKUP_ENCRYPTION_PASSPHRASE` laikykite ir ne serveryje (slaptažodžių tvarkyklėje).
4. Jei GHCR paketai privatūs: `docker login ghcr.io` su PAT (`read:packages`).
5. `docker compose up -d` – Caddy pats gauna Let's Encrypt sertifikatą. Patikra: `https://<domenas>/health/ready`.
6. Užsiregistruokite su `ADMIN_EMAILS` adresu ir įjunkite MFA (be jo administravimas neprieinamas).

## CI/CD

- **CI** (`ci.yml`, kiekvienam PR ir `main`): backend build (`-warnaserror`), unit + integraciniai testai su
  PostgreSQL, migracijų patikra; frontend `npm audit`, lint, build, `tsc`; E2E (Playwright, netikras Claude API);
  Docker atvaizdai. Į `main` – atvaizdai publikuojami `ghcr.io/<savininkas>/taupai-api|web` su žymomis `latest` ir
  `sha-<commit>`.
- **Deploy** (`deploy.yml`, paleidžiamas rankiniu būdu Actions skiltyje): SSH į serverį → `docker compose pull` →
  atsarginė kopija → `up -d` → sveikatos patikra. Reikia Secrets `DEPLOY_HOST`, `DEPLOY_USER`, `DEPLOY_SSH_KEY`,
  `DEPLOY_KNOWN_HOSTS` (aplinka `production` – joje galima įjungti patvirtinimą prieš diegimą). Be jų darbas
  praleidžiamas. Atstatyti ankstesnę versiją – paleisti su ankstesne `sha-…` žyma.
- Migracijos pritaikomos API paleidimo metu (`Database__MigrateOnStartup=true`), todėl prieš kiekvieną diegimą
  daroma kopija.

## Žurnalai

API rašo vienos eilutės JSON (`Logging__Format=json`) su trace ID, vartotojo ID (ne el. paštu), IP, keliu, būsena ir
trukme. Docker `json-file` rotuoja (20 MB × 10 kiekvienam konteineriui). Peržiūra: `docker compose logs -f api`.
Jei reikia centralizuoto saugojimo – prijunkite Loki / Better Stack / Grafana Cloud agentą prie Docker žurnalų.

## Monitoringas

`docker compose --profile monitoring up -d` paleidžia Prometheus (tik `127.0.0.1:9090`, žiūrėti per SSH tunelį) ir
blackbox (tikrina `/health/ready`). Taisyklės `monitoring/alerts.yml`: API nepasiekiamas, DB nepasiekiama, > 5 % 5xx,
lėtos užklausos, daug 429. **Įspėjimų siuntimas dar neprijungtas** – reikia Alertmanager su el. paštu / Slack arba
išorinės paslaugos (pvz. UptimeRobot, tikrinančios `https://<domenas>/health/ready`).

## Atsarginės kopijos

- Konteineris `backup` kasdien `BACKUP_HOUR_UTC` daro `pg_dump` ir `api-data` tomo (dokumentai + šifravimo raktai)
  archyvą į `BACKUP_HOST_DIR`, šifruoja AES-256 (jei nurodyta slaptafrazė), trina senesnes nei
  `BACKUP_RETENTION_DAYS`. Sėkmės laikas – `BACKUP_HOST_DIR/last-success`.
- **Kopijos tame pačiame serveryje neapsaugo nuo serverio praradimo.** Nukopijuokite `BACKUP_HOST_DIR` kitur, pvz.
  cron + `rclone sync ./backups remote:taupai-backups` (S3 / Backblaze B2 / Hetzner Storage Box), su tokiu pat
  saugojimo terminu.
- Rankinė kopija: `docker compose run --rm --entrypoint /bin/sh backup /scripts/backup.sh`.
- **Atkūrimas** (perrašo DB ir dokumentus):

  ```bash
  docker compose stop api
  docker compose --profile restore run --rm restore /backups/saskaitu-agentas-<laikas>.tar.gz.enc
  docker compose up -d api
  ```

  Atkūrimą išbandykite bent kartą per ketvirtį bandomajame serveryje.
