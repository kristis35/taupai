#!/bin/sh
# Atkūrimas iš atsarginės kopijos (pvz. bandomajai aplinkai ar po avarijos).
#   docker compose stop api
#   docker compose --profile restore run --rm restore /backups/saskaitu-agentas-....tar.gz[.enc]
# DĖMESIO: perrašo DB turinį ir /data. Po atkūrimo: docker compose up -d api
set -eu
ARCHIVE="${1:?Nurodykite kopijos failą}"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

case "$ARCHIVE" in
  *.enc)
    apk add --no-cache openssl > /dev/null 2>&1 || true
    openssl enc -d -aes-256-cbc -pbkdf2 -iter 200000 -pass env:BACKUP_ENCRYPTION_PASSPHRASE -in "$ARCHIVE" -out "$WORK/backup.tar.gz"
    ;;
  *) cp "$ARCHIVE" "$WORK/backup.tar.gz" ;;
esac
tar -C "$WORK" -xzf "$WORK/backup.tar.gz"

echo "[restore] DB $PGDATABASE"
pg_restore --clean --if-exists --no-owner --dbname="$PGDATABASE" "$WORK/database.dump"

if [ -f "$WORK/data.tar" ]; then
  if [ -w /data ]; then
    echo "[restore] dokumentai ir raktai → /data"
    tar -C /data -xf "$WORK/data.tar"
  else
    echo "[restore] /data tik skaitymui – išskleiskite $WORK/data.tar į api-data tomą rankiniu būdu" >&2
  fi
fi
echo "[restore] baigta"
