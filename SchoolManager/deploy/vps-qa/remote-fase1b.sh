#!/bin/bash
set -euo pipefail
mkdir -p /opt/kronoschool-qa/publish
tar -C /opt/kronoschool-qa/publish -xzf /tmp/ksqa_fase1b_publish.tgz
cd /opt/kronoschool-qa
docker compose --project-name kronoschool_qa build kronoschool-qa-app
docker compose --project-name kronoschool_qa up -d --no-deps kronoschool-qa-app
sleep 18
curl -fsS http://127.0.0.1:5180/health
echo
docker tag kronoschool-qa-app:local kronoschool-qa-app:rollback-fase1-matricula-20261206
echo DONE
