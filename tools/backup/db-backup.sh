#!/usr/bin/env bash
# Encrypted logical backup of the Courtside database.
#
#   DATABASE_URL       the database: a postgresql:// URI, or the .NET form the API uses
#                      (Host=...;Database=...;Username=...;Password=...). Neon's "-pooler" host is
#                      switched to the direct endpoint, which pg_dump needs.
#   BACKUP_PASSPHRASE  passphrase for symmetric AES-256 encryption (keep it outside GitHub too)
#   OUT_DIR            where to write the backup (default: ./backup-out)
#   PG_DUMP / PG_RESTORE  override the client commands (the workflow runs them in a postgres:18 container)
#
# Writes courtside-<UTC timestamp>.dump.gpg and its .sha256. The plain dump never leaves OUT_DIR's
# temp file and is deleted on exit. The encrypted file is decrypted again and listed with pg_restore
# to prove it can be restored. Restore steps: docs/privacy/backup-and-restore.md.
set -euo pipefail

: "${DATABASE_URL:?DATABASE_URL is not set}"
: "${BACKUP_PASSPHRASE:?BACKUP_PASSPHRASE is not set}"
OUT_DIR="${OUT_DIR:-./backup-out}"
PG_DUMP="${PG_DUMP:-pg_dump}"
PG_RESTORE="${PG_RESTORE:-pg_restore}"

if [ "${#BACKUP_PASSPHRASE}" -lt 20 ]; then
  echo "BACKUP_PASSPHRASE must be at least 20 characters." >&2
  exit 1
fi

. "$(dirname "$0")/connection.sh"
DATABASE_URL="$(to_libpq "$DATABASE_URL")"

umask 077
mkdir -p "$OUT_DIR"
stamp="$(date -u +%Y%m%dT%H%M%SZ)"
name="courtside-${stamp}.dump"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

# Custom format: compressed, and pg_restore can restore single tables from it.
$PG_DUMP --format=custom --compress=9 --no-owner --no-privileges "$DATABASE_URL" > "$work/$name"

# The passphrase goes through a file descriptor, never the command line (which other processes can read).
gpg --batch --yes --quiet --pinentry-mode loopback --passphrase-fd 3 \
    --symmetric --cipher-algo AES256 --s2k-digest-algo SHA512 --s2k-count 65011712 \
    --output "$OUT_DIR/$name.gpg" "$work/$name" 3<<<"$BACKUP_PASSPHRASE"

# Verify: decrypt to a temp file and make sure pg_restore can read its table of contents.
gpg --batch --quiet --pinentry-mode loopback --passphrase-fd 3 \
    --decrypt --output "$work/verify.dump" "$OUT_DIR/$name.gpg" 3<<<"$BACKUP_PASSPHRASE"
entries="$($PG_RESTORE --list < "$work/verify.dump" | grep -c ' TABLE DATA ' || true)"
if [ "$entries" -lt 1 ]; then
  echo "Backup verification failed: no table data in the dump." >&2
  exit 1
fi

(cd "$OUT_DIR" && sha256sum "$name.gpg" > "$name.gpg.sha256")
size="$(du -h "$OUT_DIR/$name.gpg" | cut -f1)"
echo "backup_file=$name.gpg"
echo "tables_with_data=$entries"
echo "size=$size"
