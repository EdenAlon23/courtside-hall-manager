# shellcheck shell=bash
# Shared by db-backup.sh and db-copy.sh.

# Accept the .NET (Npgsql) connection string too, and turn it into libpq "key='value'" form.
to_libpq() {
  local raw="$1"
  # Trim whitespace and one pair of surrounding quotes (a common copy-paste leftover).
  raw="$(printf '%s' "$raw" | sed -e 's/^[[:space:]]*//' -e 's/[[:space:]]*$//')"
  raw="${raw#\"}"; raw="${raw%\"}"; raw="${raw#\'}"; raw="${raw%\'}"
  case "$raw" in
    postgres://*|postgresql://*) printf '%s' "${raw/-pooler./.}"; return ;;
  esac
  local out="" part key value
  IFS=';' read -r -a parts <<< "$raw"
  for part in "${parts[@]}"; do
    [ -n "${part//[[:space:]]/}" ] || continue
    key="$(printf '%s' "${part%%=*}" | tr -d '[:space:]' | tr '[:upper:]' '[:lower:]')"
    value="${part#*=}"
    case "$key" in
      host|server) key=host; value="${value/-pooler./.}" ;;
      port) ;;
      database|db) key=dbname ;;
      username|userid|user) key=user ;;
      password|pwd) key=password ;;
      sslmode) # Npgsql writes VerifyFull / VerifyCA; libpq wants verify-full / verify-ca.
        value="$(printf '%s' "$value" | tr -d '[:space:]-' | tr '[:upper:]' '[:lower:]')"
        case "$value" in verifyfull) value=verify-full ;; verifyca) value=verify-ca ;; esac ;;
      channelbinding) key=channel_binding; value="$(printf '%s' "$value" | tr '[:upper:]' '[:lower:]')" ;;
      *) continue ;; # Npgsql-only options (Trust Server Certificate, Pooling, ...)
    esac
    value="${value//\\/\\\\}"; value="${value//\'/\\\'}"
    out+="$key='$value' "
  done
  case "$out" in *"sslmode="*) ;; *) out+="sslmode='require'" ;; esac
  printf '%s' "$out"
}
