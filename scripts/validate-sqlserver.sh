#!/usr/bin/env bash
# AutoWorkshop SQL Server validation run (Linux).
#
# Full sequence (each step reported PASS/FAIL, exit code non-zero on any failure):
#   1. Preflight: sqlcmd / dotnet / curl present, server reachable
#   2. Create the target database if it does not exist yet
#   3. Safety BACKUP of the existing database (before any migration)
#   4. dotnet build + dotnet test (full suite)
#   5. dotnet publish (API)
#   6. Start API with Database:AutoMigrate=true against the target DB, poll /api/health
#   7. Post-migration BACKUP
#   8. Restore the fresh backup into <DB>_Verify (with MOVE clauses), verify tables
#   9. Start API against the verify DB, poll /api/health
#  10. __EFMigrationsHistory sanity (count + latest migration id)
#
# The verify database is only ever dropped/recreated when its name ends in "_Verify".
#
# Usage:
#   SQLUSER=sa SQLPASSWORD='Strong!Pass' ./scripts/validate-sqlserver.sh
#   ./scripts/validate-sqlserver.sh --skip-tests --skip-restore
#
# Environment:
#   SQLSERVER (default localhost)  SQLDB (default AutoWorkshopDb)
#   VERIFYDB (default <SQLDB>_Verify, must end with _Verify)
#   BACKUP_DIR (default /var/backups/autoworkshop)
#   SQLUSER / SQLPASSWORD (SQL auth; required on Linux - trusted auth needs Kerberos)
#   SQLCMD_EXTRA (extra sqlcmd args, e.g. "-C" for mssql-tools18 self-signed certs)
#   APIKEY (random-generated when unset)   API_PORT (default 5101)
#   DROP_VERIFY=1 to drop the verify database at the end (default: keep it)
set -uo pipefail

SERVER="${SQLSERVER:-localhost}"
DB="${SQLDB:-AutoWorkshopDb}"
VERIFYDB="${VERIFYDB:-${DB}_Verify}"
BACKUP_DIR="${BACKUP_DIR:-/var/backups/autoworkshop}"
API_PORT="${API_PORT:-5101}"
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
LOG="$ROOT/sqlserver-validation.log"
API_LOG="$ROOT/api-validation.log"
cd "$ROOT"

SKIP_TESTS=0; SKIP_PUBLISH=0; SKIP_RESTORE=0
for arg in "$@"; do
  case "$arg" in
    --skip-tests) SKIP_TESTS=1 ;;
    --skip-publish) SKIP_PUBLISH=1 ;;
    --skip-restore) SKIP_RESTORE=1 ;;
    *) echo "Unknown argument: $arg" >&2; exit 2 ;;
  esac
done

PASS_N=0; FAIL_N=0
declare -a RESULTS=()
note() { echo "[$(date '+%H:%M:%S')] $*" | tee -a "$LOG"; }
ok()   { PASS_N=$((PASS_N+1)); RESULTS+=("PASS  $1"); note "PASS  $1"; }
bad()  { FAIL_N=$((FAIL_N+1)); RESULTS+=("FAIL  $1"); note "FAIL  $1"; }

# Safety guards for every identifier/path that ends up inside T-SQL.
valid_ident() { [[ "$1" =~ ^[A-Za-z0-9_]+$ ]]; }
sqlq() { printf '%s' "$1" | sed "s/'/''/g"; }   # escape single quotes for T-SQL literals

AUTH=(-E)
if [ -n "${SQLUSER:-}" ]; then AUTH=(-U "$SQLUSER" -P "${SQLPASSWORD:-}"); fi
# Intentional word splitting of SQLCMD_EXTRA (e.g. "-C").
# shellcheck disable=SC2086
sqlcmd_run() { sqlcmd -S "$SERVER" "${AUTH[@]}" ${SQLCMD_EXTRA:-} "$@"; }
sql_scalar() { # $1 = query -> trimmed scalar output, empty on error
  sqlcmd_run -b -h -1 -W -Q "SET NOCOUNT ON; $1" 2>/dev/null | tr -d '\r' | sed -e 's/[[:space:]]*$//' -e '/^$/d' | head -n 1
}

API_PID=""
APIKEY="${APIKEY:-}"
[ -z "$APIKEY" ] && APIKEY="$(openssl rand -hex 24 2>/dev/null || head -c 24 /dev/urandom | od -An -tx1 | tr -d ' \n')"
start_api() { # $1 = database name
  local db="$1" conn
  if [ -n "${SQLUSER:-}" ]; then
    conn="Server=$SERVER;Database=$db;User Id=$SQLUSER;Password=${SQLPASSWORD:-};TrustServerCertificate=True"
  else
    conn="Server=$SERVER;Database=$db;Trusted_Connection=True;TrustServerCertificate=True"
  fi
  note "Starting API against [$db] (log: api-validation.log) ..."
  env ConnectionStrings__Default="$conn" Database__Provider=SqlServer Database__AutoMigrate=true \
      Api__ApiKey="$APIKEY" ASPNETCORE_ENVIRONMENT=Production \
      dotnet "$ROOT/publish/api/AutoWorkshop.Api.dll" --urls "http://127.0.0.1:$API_PORT" \
      >"$API_LOG" 2>&1 &
  API_PID=$!
}
wait_health() { # $1 = timeout seconds
  local deadline=$((SECONDS + ${1:-120}))
  while [ "$SECONDS" -lt "$deadline" ]; do
    if curl -fsS --max-time 3 "http://127.0.0.1:$API_PORT/api/health" >/dev/null 2>&1; then return 0; fi
    if ! kill -0 "$API_PID" 2>/dev/null; then note "API exited early - see $API_LOG"; return 1; fi
    sleep 2
  done
  return 1
}
stop_api() {
  if [ -n "$API_PID" ]; then kill "$API_PID" 2>/dev/null; wait "$API_PID" 2>/dev/null; API_PID=""; fi
}
trap stop_api EXIT

# Builds MOVE clauses for restoring $1 (backup file) into $VERIFYDB.
# Prints nothing; result in global MOVE_CLAUSES. Returns non-zero when the
# FILELISTONLY output cannot be parsed.
build_move_clauses() {
  local bak="$1" rows logical physical type rest dir base sep newpath
  rows="$(sqlcmd_run -b -W -w 65535 -s "|" -h -1 -Q "RESTORE FILELISTONLY FROM DISK = N'$(sqlq "$bak")'" 2>/dev/null)"
  MOVE_CLAUSES=""
  while IFS='|' read -r logical physical type rest; do
    [ -z "${logical:-}" ] && continue
    case "$logical" in '('*) continue ;; esac   # "(1 rows affected)" noise
    [ -z "${physical:-}" ] && continue
    if [[ "$physical" == *\\* ]]; then
      sep='\'; dir="${physical%\\*}"; base="${physical##*\\}"
    else
      sep='/'; dir="${physical%/*}"; base="${physical##*/}"
    fi
    newpath="${dir}${sep}${VERIFYDB}_${base}"
    MOVE_CLAUSES+=", MOVE N'$(sqlq "$logical")' TO N'$(sqlq "$newpath")'"
  done <<< "$rows"
  [ -n "$MOVE_CLAUSES" ]
}

main() {
  : > "$LOG"
  note "AutoWorkshop SQL Server validation"
  note "Server=$SERVER Database=$DB VerifyDatabase=$VERIFYDB BackupDir=$BACKUP_DIR"

  # --- 1. Preflight ---------------------------------------------------------
  local missing=0
  for tool in sqlcmd dotnet curl; do
    command -v "$tool" >/dev/null 2>&1 || { note "Missing tool: $tool"; missing=1; }
  done
  [ "$missing" -eq 0 ] && ok "tools present (sqlcmd, dotnet, curl)" || bad "tools present (sqlcmd, dotnet, curl)"
  if ! valid_ident "$DB" || ! valid_ident "$VERIFYDB"; then
    bad "database names are simple identifiers"
    note "ABORT: invalid database name(s)."; return 1
  fi
  case "$VERIFYDB" in *_Verify) ok "verify database name guard (*_Verify)" ;;
    *) bad "verify database name guard (*_Verify)"; note "ABORT: VERIFYDB must end with _Verify"; return 1 ;; esac
  if [ "$VERIFYDB" = "$DB" ]; then bad "verify database differs from target database"; return 1; fi

  local version
  version="$(sqlcmd_run -b -h -1 -W -Q "SET NOCOUNT ON; SELECT @@VERSION" 2>/dev/null | head -n 1 | cut -c1-80)"
  if [ -n "$version" ]; then ok "SQL Server reachable: $version"; else bad "SQL Server reachable"; note "ABORT: cannot connect - check server, credentials, firewall (1433)."; return 1; fi

  # --- 2. Create target database if needed ----------------------------------
  local dbid
  dbid="$(sql_scalar "SELECT DB_ID(N'$(sqlq "$DB")')")"
  if [ -z "$dbid" ] || [ "$dbid" = "NULL" ]; then
    if sqlcmd_run -b -Q "CREATE DATABASE [$DB]" >/dev/null 2>&1; then ok "database [$DB] created"; else bad "database [$DB] created"; fi
  else
    ok "database [$DB] already exists (id=$dbid)"
  fi

  # --- 3. Safety backup before migrations -----------------------------------
  if sql_scalar "SELECT DB_ID(N'$(sqlq "$DB")')" >/dev/null; then
    if SQLSERVER="$SERVER" SQLDB="$DB" BACKUP_DIR="$BACKUP_DIR" SQLUSER="${SQLUSER:-}" SQLPASSWORD="${SQLPASSWORD:-}" \
         bash "$ROOT/scripts/backup-database.sh" >>"$LOG" 2>&1; then
      ok "pre-migration safety backup"
    else bad "pre-migration safety backup"; fi
  fi

  # --- 4. Build + test --------------------------------------------------------
  if [ "$SKIP_TESTS" -eq 1 ]; then
    note "SKIP  build+tests (--skip-tests)"
  else
    if dotnet build AutoWorkshop.sln -c Release --nologo >>"$LOG" 2>&1; then ok "dotnet build (Release)"; else bad "dotnet build (Release)"; fi
    if dotnet test AutoWorkshop.sln -c Release --nologo --no-build >>"$LOG" 2>&1; then ok "dotnet test (full suite)"; else bad "dotnet test (full suite) - see log"; fi
  fi

  # --- 5. Publish API ---------------------------------------------------------
  if [ "$SKIP_PUBLISH" -eq 1 ] && [ -f "$ROOT/publish/api/AutoWorkshop.Api.dll" ]; then
    note "SKIP  publish (--skip-publish, existing output reused)"
  elif dotnet publish src/AutoWorkshop.Api -c Release -o publish/api --nologo >>"$LOG" 2>&1; then
    ok "dotnet publish API"
  else
    bad "dotnet publish API"
  fi

  # --- 6. AutoMigrate + health on target DB -----------------------------------
  if [ -f "$ROOT/publish/api/AutoWorkshop.Api.dll" ]; then
    start_api "$DB"
    if wait_health 240; then ok "API healthy on target DB (migrations applied)"; else bad "API healthy on target DB - see api-validation.log"; fi
    stop_api
  else
    bad "API healthy on target DB (no published API)"
  fi

  # --- 7+8. Post-migration backup + restore-verify ----------------------------
  if [ "$SKIP_RESTORE" -eq 1 ]; then
    note "SKIP  backup/restore-verify (--skip-restore)"
  else
    if SQLSERVER="$SERVER" SQLDB="$DB" BACKUP_DIR="$BACKUP_DIR" SQLUSER="${SQLUSER:-}" SQLPASSWORD="${SQLPASSWORD:-}" \
         bash "$ROOT/scripts/backup-database.sh" >>"$LOG" 2>&1; then
      ok "post-migration backup"
    else bad "post-migration backup"; fi

    local bak
    bak="$(ls -1t "$BACKUP_DIR/$DB"-*.bak 2>/dev/null | head -n 1)"
    if [ -n "$bak" ] && build_move_clauses "$bak"; then
      local restore_sql
      restore_sql="IF DB_ID(N'$(sqlq "$VERIFYDB")') IS NOT NULL BEGIN ALTER DATABASE [$VERIFYDB] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$VERIFYDB]; END; RESTORE DATABASE [$VERIFYDB] FROM DISK = N'$(sqlq "$bak")' WITH REPLACE, STATS = 5$MOVE_CLAUSES;"
      if sqlcmd_run -b -Q "$restore_sql" >>"$LOG" 2>&1; then
        ok "restore-verify into [$VERIFYDB] (with MOVE)"
        local tables
        tables="$(sqlcmd_run -b -h -1 -W -d "$VERIFYDB" -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.tables" 2>/dev/null | tr -d ' \r')"
        if [ -n "$tables" ] && [ "$tables" -gt 30 ] 2>/dev/null; then ok "verify DB table count ($tables)"; else bad "verify DB table count (got '${tables:-empty}')"; fi
      else
        bad "restore-verify into [$VERIFYDB]"
      fi
    else
      bad "restore-verify (cannot parse FILELISTONLY for '$bak')"
    fi

    # --- 9. Health on verify DB ---------------------------------------------
    if [ -f "$ROOT/publish/api/AutoWorkshop.Api.dll" ]; then
      start_api "$VERIFYDB"
      if wait_health 120; then ok "API healthy on verify DB"; else bad "API healthy on verify DB - see api-validation.log"; fi
      stop_api
    fi
    if [ "${DROP_VERIFY:-0}" = "1" ]; then
      sqlcmd_run -b -Q "IF DB_ID(N'$(sqlq "$VERIFYDB")') IS NOT NULL BEGIN ALTER DATABASE [$VERIFYDB] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$VERIFYDB]; END" >/dev/null 2>&1 \
        && note "verify database dropped (DROP_VERIFY=1)" || note "WARN: could not drop verify database"
    else
      note "NOTE: verify database [$VERIFYDB] kept for inspection (DROP_VERIFY=1 to drop it)"
    fi
  fi

  # --- 10. Migration history sanity -------------------------------------------
  local mig_count mig_latest
  mig_count="$(sqlcmd_run -b -h -1 -W -d "$DB" -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM __EFMigrationsHistory" 2>/dev/null | tr -d ' \r')"
  mig_latest="$(sqlcmd_run -b -h -1 -W -d "$DB" -Q "SET NOCOUNT ON; SELECT TOP 1 MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId DESC" 2>/dev/null | tr -d '\r')"
  if [ -n "$mig_count" ] && [ "$mig_count" -gt 0 ] 2>/dev/null; then
    ok "EF migrations applied: $mig_count (latest: $mig_latest)"
  else
    bad "EF migrations applied (history table missing/empty)"
  fi

  note "================ SUMMARY ================"
  local r
  for r in "${RESULTS[@]}"; do note "$r"; done
  note "PASS=$PASS_N FAIL=$FAIL_N  (full log: sqlserver-validation.log)"
  [ "$FAIL_N" -eq 0 ]
}

if [[ "${BASH_SOURCE[0]}" == "$0" ]]; then
  main "$@"
  exit $?
fi
