#!/usr/bin/env bash
# Copies the Courtside database into another Postgres database and proves that both hold the same data.
#
#   SOURCE_URL  libpq URI to read from (only read, never changed). Use Neon's direct, non-pooled endpoint
#   TARGET_URL  libpq URI to write to, also direct
#   OVERWRITE   "true" replaces the tables already in the target. Otherwise a non-empty target is refused
#   PG_DUMP / PG_RESTORE / PSQL  override the client commands (the workflow runs them in a postgres:18 container)
#
# The log of a public repository is public, so only table names and totals are printed, never rows.
set -euo pipefail

: "${SOURCE_URL:?SOURCE_URL is not set}"
: "${TARGET_URL:?TARGET_URL is not set}"
OVERWRITE="${OVERWRITE:-false}"
PG_DUMP="${PG_DUMP:-pg_dump}"
PG_RESTORE="${PG_RESTORE:-pg_restore}"
PSQL="${PSQL:-psql}"

# host:port/database, without the user, the password or Neon's "-pooler" suffix.
location() { sed -E 's#^[a-z]+://([^@/]*@)?##; s#\?.*$##; s#-pooler\.#.#' <<<"$1"; }
if [ "$(location "$SOURCE_URL")" = "$(location "$TARGET_URL")" ]; then
  echo "The source and the target are the same database." >&2
  exit 1
fi

query() { $PSQL "$1" -X -q -A -t -v ON_ERROR_STOP=1 -c "$2" </dev/null; }

umask 077
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

existing="$(query "$TARGET_URL" "select count(*) from pg_tables where schemaname = 'public'")"
if [ "$existing" -gt 0 ] && [ "$OVERWRITE" != "true" ]; then
  echo "The target already has $existing tables. Set OVERWRITE=true to replace them." >&2
  exit 1
fi

$PG_DUMP --format=custom --no-owner --no-privileges "$SOURCE_URL" > "$work/copy.dump"

# Dump first, clear second: a failed dump must not leave the target empty.
if [ "$existing" -gt 0 ]; then
  query "$TARGET_URL" "drop schema public cascade; create schema public"
fi
$PG_RESTORE --no-owner --no-privileges --exit-on-error --single-transaction -d "$TARGET_URL" < "$work/copy.dump"

# One line per table: name, row count and a hash of every row. Written to files, not to the log.
fingerprint() {
  local url="$1" table
  query "$url" "select quote_ident(tablename) from pg_tables where schemaname = 'public' order by 1" > "$work/tables"
  while IFS= read -r table; do
    query "$url" "set timezone = 'UTC'; select '$table', count(*), md5(coalesce(string_agg(md5(t::text), '' order by md5(t::text)), '')) from public.$table t"
  done < "$work/tables"
}
fingerprint "$SOURCE_URL" > "$work/source.txt"
fingerprint "$TARGET_URL" > "$work/target.txt"

if ! cmp -s "$work/source.txt" "$work/target.txt"; then
  echo "The copy differs from the source in these tables:" >&2
  diff "$work/source.txt" "$work/target.txt" | sed -nE 's/^[<>] ([^|]*)\|.*/  \1/p' | sort -u >&2
  echo "If the site was in use during the copy, run it again." >&2
  exit 1
fi
echo "tables_compared=$(wc -l < "$work/source.txt")"
echo "result=identical"
