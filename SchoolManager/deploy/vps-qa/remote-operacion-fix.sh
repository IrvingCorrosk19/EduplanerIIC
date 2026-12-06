#!/bin/bash
set -euo pipefail
cd /opt/kronoschool-qa
mkdir -p /opt/kronoschool-qa/publish
tar -C /opt/kronoschool-qa/publish -xzf /tmp/ksqa_operacion_publish.tgz
test -f /opt/kronoschool-qa/publish/SchoolManager.dll
docker compose --project-name kronoschool_qa build kronoschool-qa-app
docker compose --project-name kronoschool_qa up -d --no-deps kronoschool-qa-app
sleep 28
curl -fsS http://127.0.0.1:5180/health || sleep 12 && curl -fsS http://127.0.0.1:5180/health
echo
echo DONE
