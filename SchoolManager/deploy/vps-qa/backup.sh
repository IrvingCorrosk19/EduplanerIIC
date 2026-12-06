#!/bin/bash
set -euo pipefail
STAMP=$(date -u +%Y%m%dT%H%M%SZ)
OUT="/backups/kronoschool_qa_${STAMP}.dump"
docker exec kronoschool-qa-db pg_dump -U kronoschool_qa -Fc -d kronoschool_qa -f "${OUT}"
docker exec kronoschool-qa-db ls -lh "${OUT}"
echo "Backup escrito en el volumen kronoschool_qa_backups: ${OUT}"
