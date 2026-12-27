#!/usr/bin/env bash
# SQL Server backup for AutoWorkshop + automatic rotation of old backups (Linux).
# Env: SQLSERVER (localhost), SQLDB (AutoWorkshopDb), BACKUP_DIR (/var/backups/autoworkshop),
#      KEEP (14), SQLUSER/SQLPASSWORD (SQL auth; unset = trusted connection).
set -euo pipefail
SERVER="${SQLSERVER:-localhost}"
DB="${SQLDB:-AutoWorkshopDb}"
DIR="${BACKUP_DIR:-/var/backups/autoworkshop}"
KEEP="${KEEP:-14}"
mkdir -p "$DIR"
STAMP="$(date +%Y%m%d-%H%M%S)"
FILE="$DIR/$DB-$STAMP.bak"

AUTH=(-E)
if [ -n "${SQLUSER:-}" ]; then AUTH=(-U "$SQLUSER" -P "${SQLPASSWORD:-}"); fi

echo "Backing up [$DB] from $SERVER -> $FILE"
sqlcmd -S "$SERVER" "${AUTH[@]}" -b -Q "BACKUP DATABASE [$DB] TO DISK = N'$FILE' WITH INIT, COMPRESSION, STATS = 10"
SIZE=$(du -h "$FILE" | cut -f1)
echo "$(date -Is) OK $FILE ($SIZE)" >> "$DIR/backup.log"
echo "Backup OK: $FILE ($SIZE)"

# Rotation: keep only the newest KEEP backups
ls -1t "$DIR/$DB"-*.bak 2>/dev/null | tail -n +$((KEEP + 1)) | while read -r old; do
  rm -f "$old"
  echo "$(date -Is) ROTATED OUT $old" >> "$DIR/backup.log"
  echo "Removed old backup: $old"
done
echo "Done. Kept last $KEEP backups in $DIR"
