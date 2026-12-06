#!/bin/bash
set -euo pipefail
cd /opt/kronoschool-qa
mkdir -p /opt/kronoschool-qa/publish
tar -C /opt/kronoschool-qa/publish -xzf /tmp/ksqa_operacion_publish.tgz
test -f /opt/kronoschool-qa/publish/SchoolManager.dll
docker tag kronoschool-qa-app:local kronoschool-qa-app:rollback-visual-20261206 || true
TS=$(date -u +%Y%m%dT%H%M%SZ)
docker exec kronoschool-qa-db pg_dump -U kronoschool_qa -d kronoschool_qa -Fc -f /backups/kronoschool_qa_visual_pre_${TS}.dump || true
docker compose --project-name kronoschool_qa build kronoschool-qa-app
docker compose --project-name kronoschool_qa up -d --no-deps kronoschool-qa-app
sleep 28
curl -fsS http://127.0.0.1:5180/health || (sleep 14 && curl -fsS http://127.0.0.1:5180/health)
echo
echo DONE
