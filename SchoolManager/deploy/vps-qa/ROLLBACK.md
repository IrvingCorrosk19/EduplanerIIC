# Rollback exclusivo de KronoSchool QA

No toca PreCare, Homestead, n8n ni otros proyectos.

```bash
# 1) Quitar el vhost (HTTPS y HTTP) y recargar Nginx
rm -f /etc/nginx/sites-enabled/kronoschool-qa.conf
nginx -t && systemctl reload nginx

# 2) Detener solo los contenedores de KronoSchool QA
cd /opt/kronoschool-qa
docker compose --project-name kronoschool_qa down

# Opcional: borrar volúmenes e imagen de KronoSchool QA (destructivo solo para QA)
# docker compose --project-name kronoschool_qa down -v
# docker image rm kronoschool-qa-app:local || true
# rm -rf /opt/kronoschool-qa

# 3) Verificar que el resto sigue en pie
docker ps --format '{{.Names}} {{.Status}}' | grep -E 'precare_|homestead|n8n|asambleas|westmont|nexora|restbar|compliance'
```

El certificado Let's Encrypt `kronoschool-qa.164.68.99.83.nip.io` (si existe) se puede dejar o borrar con:

```bash
certbot delete --cert-name kronoschool-qa.164.68.99.83.nip.io
```

No reiniciar el VPS. No ejecutar `docker system prune`.
