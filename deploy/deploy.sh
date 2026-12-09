#!/bin/bash
# Runs on the application server, started by Systems Manager from the pipeline.
set -euo pipefail
export HOME=/root
export PATH="$PATH:/usr/local/bin"

: "${IMAGE:?IMAGE is required}"
: "${REGION:?REGION is required}"
PROJECT="${PROJECT:-water-electricity-tracker}"

cd /opt/tracker

# 1. Read the secrets and settings from Parameter Store into a root-only .env file
DB_PASSWORD=$(aws ssm get-parameter --region "$REGION" --name "/$PROJECT/db_password" --with-decryption --query Parameter.Value --output text)
APP_TIMEZONE=$(aws ssm get-parameter --region "$REGION" --name "/$PROJECT/app_timezone" --query Parameter.Value --output text)

umask 077
cat > .env <<EOF
DB_PASSWORD=$DB_PASSWORD
APP_TIMEZONE=$APP_TIMEZONE
IMAGE=$IMAGE
EOF

# 2. Log in to ECR and pull the new image
aws ecr get-login-password --region "$REGION" | docker login --username AWS --password-stdin "${IMAGE%%/*}"
docker compose pull web

# 3. Start or update the containers
docker compose up -d --remove-orphans

# 4. Wait until the application can reach the database
for i in $(seq 1 30); do
  if curl -fsS http://localhost/health/ready > /dev/null; then
    echo "Deployed $IMAGE and the health check passed."
    docker image prune -f
    exit 0
  fi
  sleep 5
done

echo "Health check failed. Last web logs:"
docker compose logs --tail 50 web
exit 1