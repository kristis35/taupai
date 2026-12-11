#!/bin/sh
# Paleidžia backup.sh kasdien BACKUP_HOUR_UTC valandą (konteineris „backup“ docker-compose.yml).
set -eu
apk add --no-cache openssl > /dev/null 2>&1 || true
HOUR="${BACKUP_HOUR_UTC:-1}"
echo "[backup] laukiama kasdienės kopijos $HOUR:00 UTC"
while true; do
  now=$(date -u +%s)
  next=$(( (now / 86400) * 86400 + HOUR * 3600 ))
  [ "$next" -le "$now" ] && next=$(( next + 86400 ))
  sleep $(( next - now ))
  /bin/sh /scripts/backup.sh || echo "[backup] KLAIDA: kopija nepavyko" >&2
done
