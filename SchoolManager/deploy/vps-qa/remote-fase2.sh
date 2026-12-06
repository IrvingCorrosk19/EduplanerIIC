#!/bin/bash
set -euo pipefail
cd /opt/kronoschool-qa
STAMP=$(date -u +%Y%m%dT%H%M%SZ)
docker exec kronoschool-qa-db pg_dump -U kronoschool_qa -Fc -d kronoschool_qa -f "/backups/kronoschool_qa_fase2_pre_${STAMP}.dump"
docker exec kronoschool-qa-db ls -lh "/backups/kronoschool_qa_fase2_pre_${STAMP}.dump"
docker cp /tmp/AddPrematriculationPhase2.sql kronoschool-qa-db:/tmp/AddPrematriculationPhase2.sql
docker exec -i kronoschool-qa-db psql -U kronoschool_qa -d kronoschool_qa -f /tmp/AddPrematriculationPhase2.sql
docker cp /tmp/qa-fase2-seed-school2.sql kronoschool-qa-db:/tmp/qa-fase2-seed-school2.sql
docker exec -i kronoschool-qa-db psql -U kronoschool_qa -d kronoschool_qa -f /tmp/qa-fase2-seed-school2.sql
mkdir -p /opt/kronoschool-qa/publish
tar -C /opt/kronoschool-qa/publish -xzf /tmp/ksqa_fase2_publish.tgz
docker compose --project-name kronoschool_qa build kronoschool-qa-app
docker compose --project-name kronoschool_qa up -d --no-deps kronoschool-qa-app
sleep 20
curl -fsS http://127.0.0.1:5180/health
echo
docker tag kronoschool-qa-app:local kronoschool-qa-app:rollback-fase2-prematricula-20261206
echo DONE
