#!/bin/bash
set -euo pipefail
cd /opt/kronoschool-qa
STAMP=$(date -u +%Y%m%dT%H%M%SZ)
docker exec kronoschool-qa-db pg_dump -U kronoschool_qa -Fc -d kronoschool_qa -f "/backups/kronoschool_qa_operacion_pre_${STAMP}.dump"
docker exec kronoschool-qa-db ls -lh "/backups/kronoschool_qa_operacion_pre_${STAMP}.dump"
docker cp /tmp/AddEnrollmentOperations.sql kronoschool-qa-db:/tmp/AddEnrollmentOperations.sql
docker exec -i kronoschool-qa-db psql -U kronoschool_qa -d kronoschool_qa -f /tmp/AddEnrollmentOperations.sql
docker cp /tmp/qa-operacion-seed.sql kronoschool-qa-db:/tmp/qa-operacion-seed.sql
docker exec -i kronoschool-qa-db psql -U kronoschool_qa -d kronoschool_qa -f /tmp/qa-operacion-seed.sql
mkdir -p /opt/kronoschool-qa/publish
tar -C /opt/kronoschool-qa/publish -xzf /tmp/ksqa_operacion_publish.tgz
test -f /opt/kronoschool-qa/publish/SchoolManager.dll
docker compose --project-name kronoschool_qa build kronoschool-qa-app
docker compose --project-name kronoschool_qa up -d --no-deps kronoschool-qa-app
sleep 22
curl -fsS http://127.0.0.1:5180/health
echo
docker tag kronoschool-qa-app:local kronoschool-qa-app:rollback-operacion-diseno-20261206
echo DUMP=/backups/kronoschool_qa_operacion_pre_${STAMP}.dump
echo DONE
