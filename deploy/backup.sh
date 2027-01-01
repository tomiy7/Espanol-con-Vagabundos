#!/usr/bin/env bash
# Kopija svih baza i Directus fajlova. Na serveru iz korena projekta, npr. svake noci (cron):
#   0 3 * * *  cd /srv/coursesite && ./deploy/backup.sh /srv/backups >> /var/log/coursesite-backup.log 2>&1
# Kopije sadrze licne podatke: folder je citljiv samo vlasniku, a jednu kopiju drzati van servera.
set -euo pipefail
umask 077

target="${1:?Usage: deploy/backup.sh <folder> [days to keep]}"
keep_days="${2:-14}"
compose=(docker compose --env-file "${ENV_FILE:-deploy/.env.prod}" -f docker-compose.yml -f docker-compose.prod.yml)

folder="$target/$(date +%Y-%m-%d_%H%M%S)"
mkdir -p "$folder.tmp"
trap 'rm -rf "$folder.tmp"' EXIT

for db in authdb coursesdb groupsdb notificationsdb paymentsdb; do
  "${compose[@]}" exec -T "$db" pg_dump -U postgres --format=custom "$db" > "$folder.tmp/$db.dump"
done
"${compose[@]}" exec -T directus tar -C /directus -cf - uploads > "$folder.tmp/directus-uploads.tar"

# Ime bez .tmp dobija samo potpuna kopija; tek tada se brisu stare.
mv "$folder.tmp" "$folder"
find "$target" -mindepth 1 -maxdepth 1 -type d -name '20??-??-??_??????*' -mtime "+$keep_days" -exec rm -rf {} +
echo "Backup finished: $folder"
