#!/bin/bash
set -euo pipefail
echo DUP_CHECK
docker exec kronoschool-qa-db psql -U kronoschool_qa -d kronoschool_qa -c "
SELECT student_id, academic_year_id, COUNT(*) 
FROM student_assignments
WHERE is_active = true AND academic_year_id IS NOT NULL
GROUP BY student_id, academic_year_id
HAVING COUNT(*) > 1;"
echo APPLY_SQL
docker cp /tmp/AddEnrollmentYearGuard.sql kronoschool-qa-db:/tmp/AddEnrollmentYearGuard.sql
docker exec kronoschool-qa-db psql -U kronoschool_qa -d kronoschool_qa -f /tmp/AddEnrollmentYearGuard.sql
echo EXTRACT
mkdir -p /opt/kronoschool-qa/publish
tar -C /opt/kronoschool-qa/publish -xzf /tmp/ksqa_fase1_publish.tgz
test -f /opt/kronoschool-qa/publish/SchoolManager.dll
echo BUILD
cd /opt/kronoschool-qa
docker compose --project-name kronoschool_qa build kronoschool-qa-app
docker compose --project-name kronoschool_qa up -d --no-deps kronoschool-qa-app
sleep 8
curl -fsS http://127.0.0.1:5180/health
echo
echo DONE
