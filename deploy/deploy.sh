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

# 3. Monitoring agent: NRPE with our checks (non-fatal: a failure here never blocks a deployment)
setup_monitoring_agent() {
  local monitor_ip
  monitor_ip=$(param monitor_ip 2>/dev/null) || { echo "No monitor_ip parameter yet: skipping the monitoring agent."; return 0; }

  export DEBIAN_FRONTEND=noninteractive
  if ! dpkg -s nagios-nrpe-server > /dev/null 2>&1; then
    apt-get update -y
    apt-get install -y nagios-nrpe-server monitoring-plugins-basic
  fi

  cat > /usr/lib/nagios/plugins/check_mem <<'PLUGIN'
#!/bin/bash
# Usage: check_mem <warn_percent_available> <crit_percent_available>
WARN=${1:-15}
CRIT=${2:-8}
TOTAL=$(awk '/MemTotal/ {print $2}' /proc/meminfo)
AVAIL=$(awk '/MemAvailable/ {print $2}' /proc/meminfo)
PCT=$(( AVAIL * 100 / TOTAL ))
MSG="Memory available ${PCT}% ($(( AVAIL / 1024 )) of $(( TOTAL / 1024 )) MB) | available_pct=${PCT}%"
if [ "$PCT" -lt "$CRIT" ]; then echo "CRITICAL - $MSG"; exit 2; fi
if [ "$PCT" -lt "$WARN" ]; then echo "WARNING - $MSG"; exit 1; fi
echo "OK - $MSG"
exit 0
PLUGIN

  cat > /usr/lib/nagios/plugins/check_containers <<'PLUGIN'
#!/bin/bash
# Are the web, db and caddy containers running, and is none of them unhealthy?
OUT=$(docker ps 2>/dev/null) || { echo "CRITICAL - docker ps failed (is the nagios user in the docker group?)"; exit 2; }
NAMES=$(echo "$OUT" | awk 'NR>1 {print $NF}')
MISSING=""
for name in web db caddy; do
  echo "$NAMES" | grep -q -- "-$name-" || MISSING="$MISSING $name"
done
if [ -n "$MISSING" ]; then echo "CRITICAL - containers not running:$MISSING"; exit 2; fi
if echo "$OUT" | grep -q "unhealthy"; then echo "CRITICAL - an application container is unhealthy"; exit 2; fi
echo "OK - web, db and caddy containers are running"
exit 0
PLUGIN
  chmod 755 /usr/lib/nagios/plugins/check_mem /usr/lib/nagios/plugins/check_containers

  mkdir -p /etc/nagios/nrpe.d
  cat > /etc/nagios/nrpe.d/tracker.cfg <<'NRPE'
command[tracker_disk]=/usr/lib/nagios/plugins/check_disk -w 20% -c 10% -p /
command[tracker_load]=/usr/lib/nagios/plugins/check_load -r -w 0.8,0.7,0.6 -c 1.5,1.2,1.0
command[tracker_mem]=/usr/lib/nagios/plugins/check_mem 15 8
command[tracker_containers]=/usr/lib/nagios/plugins/check_containers
NRPE

  grep -q '^include_dir=/etc/nagios/nrpe.d' /etc/nagios/nrpe.cfg || echo 'include_dir=/etc/nagios/nrpe.d/' >> /etc/nagios/nrpe.cfg
  sed -i "s/^allowed_hosts=.*/allowed_hosts=127.0.0.1,::1,$monitor_ip/" /etc/nagios/nrpe.cfg
  usermod -aG docker nagios   # lets the container check run "docker ps"
  systemctl enable nagios-nrpe-server
  systemctl restart nagios-nrpe-server
  echo "Monitoring agent ready: NRPE accepts the Nagios server at $monitor_ip"
}

# 4. Log in to ECR and pull the new image
aws ecr get-login-password --region "$REGION" | docker login --username AWS --password-stdin "${IMAGE%%/*}"
docker compose pull web

# 5. Start or update the containers
docker compose up -d --remove-orphans

# 6. Install or refresh the monitoring agent
setup_monitoring_agent || echo "WARNING: the monitoring agent setup failed; the deployment continues."

# 7. Wait until the application can reach the database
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