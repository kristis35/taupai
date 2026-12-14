#!/bin/sh
# E2E API: švari DB kiekvienam paleidimui, netikras Claude API, atskira saugykla. Paleidžia Playwright (webServer).
set -eu
cd "$(dirname "$0")/../.."

PGHOST="${E2E_PGHOST:-localhost}" PGUSER="${E2E_PGUSER:-saskaitu_agentas}" PGPASSWORD="${E2E_PGPASSWORD:-saskaitu_agentas}"
export PGHOST PGUSER PGPASSWORD
DB="${E2E_DATABASE:-saskaitu_e2e}"
psql -d postgres -v ON_ERROR_STOP=1 -q -c "DROP DATABASE IF EXISTS \"$DB\" WITH (FORCE)" -c "CREATE DATABASE \"$DB\""

STORAGE="${E2E_STORAGE:-/tmp/saskaitu-e2e}"
rm -rf "$STORAGE"

export ASPNETCORE_ENVIRONMENT=Development
export ASPNETCORE_URLS=http://localhost:5109
export ConnectionStrings__Default="Host=$PGHOST;Port=5432;Database=$DB;Username=$PGUSER;Password=$PGPASSWORD"
export Database__MigrateOnStartup=true
export Jwt__SigningKey=e2e-signing-key-0123456789abcdef0123456789
export Cors__AllowedOrigins=http://localhost:3000
export SessionCookies__Secure=false
export Admin__Emails="${E2E_ADMIN_EMAIL:-e2e-admin@saskaituagentas.lt}"
export Documents__StoragePath="$STORAGE/documents"
export DataProtection__KeysPath="$STORAGE/keys"
export Ai__ApiKey=mock-key
export Ai__PollInterval=00:00:01
export ANTHROPIC_BASE_URL="http://127.0.0.1:${MOCK_ANTHROPIC_PORT:-4010}"
export NO_PROXY="127.0.0.1,localhost${NO_PROXY:+,$NO_PROXY}"
export no_proxy="$NO_PROXY"
export RateLimiting__AuthPermitsPerMinute=1000
export RateLimiting__AuthStrictPermitsPerMinute=1000
export Antivirus__Mode="${E2E_ANTIVIRUS_MODE:-Disabled}"

exec dotnet run --project backend/src/SaskaituAgentas.Api --no-launch-profile -c "${E2E_DOTNET_CONFIGURATION:-Debug}"
