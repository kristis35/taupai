#!/bin/sh
# Viena atsarginė kopija: DB (pg_dump custom formatu) + dokumentai ir Data Protection raktai (/data).
# Be raktų dokumentų ir MFA paslapčių iššifruoti neįmanoma, todėl jie kopijuojami kartu.
# Jei nurodyta BACKUP_ENCRYPTION_PASSPHRASE – archyvas šifruojamas (AES-256, openssl).
set -eu

BACKUP_DIR="${BACKUP_DIR:-/backups}"
RETENTION_DAYS="${BACKUP_RETENTION_DAYS:-30}"
STAMP="$(date -u +%Y%m%dT%H%M%SZ)"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

mkdir -p "$BACKUP_DIR"
echo "[backup] $STAMP: pg_dump $PGDATABASE"
pg_dump --format=custom --no-owner --file="$WORK/database.dump"
pg_restore --list "$WORK/database.dump" > /dev/null # patikra, kad kopija skaitoma

if [ -d /data ]; then
  echo "[backup] dokumentai ir raktai"
  tar -C /data -cf "$WORK/data.tar" .
fi

ARCHIVE="$BACKUP_DIR/saskaitu-agentas-$STAMP.tar.gz"
tar -C "$WORK" -czf "$ARCHIVE.partial" .
if [ -n "${BACKUP_ENCRYPTION_PASSPHRASE:-}" ]; then
  command -v openssl > /dev/null || apk add --no-cache openssl > /dev/null
  openssl enc -aes-256-cbc -pbkdf2 -iter 200000 -salt -pass env:BACKUP_ENCRYPTION_PASSPHRASE \
    -in "$ARCHIVE.partial" -out "$ARCHIVE.enc.partial"
  rm "$ARCHIVE.partial"
  mv "$ARCHIVE.enc.partial" "$ARCHIVE.enc"
  ARCHIVE="$ARCHIVE.enc"
else
  mv "$ARCHIVE.partial" "$ARCHIVE"
fi
echo "[backup] sukurta $ARCHIVE ($(du -h "$ARCHIVE" | cut -f1))"

# Senesnės nei RETENTION_DAYS kopijos ištrinamos (taip pat ir ištrintų vartotojų duomenys jose).
find "$BACKUP_DIR" -name 'saskaitu-agentas-*.tar.gz*' -type f -mtime +"$RETENTION_DAYS" -print -delete

# Sėkmės žymė monitoringui / išorinei patikrai.
date -u +%s > "$BACKUP_DIR/last-success"
