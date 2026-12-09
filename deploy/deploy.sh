#!/bin/bash
# Runs on the application server, started by Systems Manager from the pipeline.
set -euo pipefail
export HOME=/root
export PATH="$PATH:/usr/local/bin"

: "${IMAGE:?IMAGE is required}"
: "${REGION:?REGION is required}"
PROJECT="${PROJECT:-water-electricity-tracker}"

cd /opt/tracker

param() {
  aws ssm get-parameter --region "$REGION" --name "/$PROJECT/$1" --with-decryption \
    --query Parameter.Value --output text
}

# 1. Read secrets and settings from Parameter Store into a root-only .env file
DB_PASSWORD=$(param db_password)
APP_TIMEZONE=$(param app_timezone)
DOMAIN=$(param domain)
BACKUP_BUCKET=$(param backup_bucket)

umask 077
cat > .env <<EOF
DB_PASSWORD=$DB_PASSWORD
APP_TIMEZONE=$APP_TIMEZONE
DOMAIN=$DOMAIN
BACKUP_BUCKET=$BACKUP_BUCKET
REGION=$REGION
IMAGE=$IMAGE
EOF
umask 022

# 2. Install the nightly backup script and its cron job
cat > /opt/tracker/backup.sh <<'BACKUP'
#!/bin/bash
# Nightly backup: SQL Server backup file -> private S3 bucket
set -euo pipefail
export HOME=/root
export PATH="$PATH:/usr/local/bin"
cd /opt/tracker
set -a; . ./.env; set +a

FILE="WaterElectricityTracker-$(date +%Y%m%d-%H%M%S).bak"

docker compose exec -T db mkdir -p /var/opt/mssql/backup
docker compose exec -T db /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$DB_PASSWORD" \
  -Q "BACKUP DATABASE [WaterElectricityTracker] TO DISK = N'/var/opt/mssql/backup/$FILE' WITH INIT"
docker compose cp "db:/var/opt/mssql/backup/$FILE" "/tmp/$FILE"
aws s3 cp "/tmp/$FILE" "s3://$BACKUP_BUCKET/$FILE" --region "$REGION"
rm -f "/tmp/$FILE"
docker compose exec -T db rm -f "/var/opt/mssql/backup/$FILE"
echo "Backup uploaded: s3://$BACKUP_BUCKET/$FILE"
BACKUP
chmod 755 /opt/tracker/backup.sh
echo '0 2 * * * root /opt/tracker/backup.sh >> /var/log/tracker-backup.log 2>&1' > /etc/cron.d/tracker-backup
chmod 644 /etc/cron.d/tracker-backup

# 3. Log in to ECR and pull the new image
aws ecr get-login-password --region "$REGION" | docker login --username AWS --password-stdin "${IMAGE%%/*}"
docker compose pull web

# 4. Start or update the containers
docker compose up -d --remove-orphans

# 5. Wait until the application can reach the database
for i in $(seq 1 30); do
  if curl -fsS http://127.0.0.1:8080/health/ready > /dev/null; then
    echo "Deployed $IMAGE. The site is at https://$DOMAIN"
    docker image prune -f
    exit 0
  fi
  sleep 5
done

echo "Health check failed. Last web logs:"
docker compose logs --tail 50 web
exit 1