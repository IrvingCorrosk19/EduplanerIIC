# Informe de certificación visual — KronoSchool

**Rama:** `feature/eduplaner-visual-redesign`  
**Fecha:** 29 de noviembre de 2026  
**Ambiente:** solo `http://localhost:5172` + Postgres local `schoolmanagement`  
**Alcance:** exclusivamente visual. Sin merge, sin push a `main`, sin despliegue.

Este informe cierra la fase de certificación visual a partir de `INFORME_VALIDACION_FINAL_KRONOSCHOOL.md`. **No se declara aprobación al 100 %.**

---

## 1. Veredicto

| Criterio | Resultado |
|----------|-----------|
| Compilación | **PASS** — `dotnet build`: 0 errores, 2 advertencias NU1903 AutoMapper (preexistentes, no actualizado) |
| Diff de lógica | **PASS** — `Controllers/`, `Services/`, `Models/`, `Migrations/` sin cambios |
| Identidad KronoSchool + créditos | **PASS** en login y shells autenticados |
| Selector de tema en login móvil | **PASS** — sin superposición (medición DOM: botón y tarjeta no se cruzan) |
| Logo claro / oscuro | **PASS** |
| Vistas prioritarias (Playwright, 7 resoluciones × 2 temas) | **PASS** HTTP 200 en las 126 combinaciones ejecutadas |
| Inventario total de `.cshtml` | **NO 100 %** — muchas vistas heredan el shell y **no** se abrieron una a una |
| `/Schedule/Index` (docente) | **FAIL** HTTP 500 preexistente (no se tocó el controlador) |
| `/Attendance/Index` | **FAIL** timeout de carga (no se tocó el controlador) |
| Combos de Formato para Carpetas | Chrome **PASS**; catálogo de grado vacío para `admin@local.com` (**dato**, no CSS) |
| Producción / Render / `main` | No modificado, no desplegado |

**Listo para revisión visual humana y autorización de despliegue. No autorizado a merge ni producción.**

---

## 2. Correcciones visuales de este cierre

Solo CSS, JS de chrome y partials de marca. Sin controladores.

| Hallazgo previo | Acción | Evidencia |
|-----------------|--------|-----------|
| Selector de tema encima de la tarjeta en login 390px | `body.ep-auth { padding-top: 3.35rem }` + `.ks-auth-theme` con `z-index` y sombra | `Evidencias_Certificacion_Visual_KronoSchool/manual/login-390-light.png` y `…-dark.png`. DOM: `overlap: false` |
| Icono de tema siempre luna | `eduplaner-shell.js` sincroniza luna (claro) / sol (oscuro) | Login 1920 oscuro: sol en la esquina |
| Cards / toolbars / DataTables / Select2 / SweetAlert blancos en oscuro | Ampliar bloque `[data-theme="dark"]` (wrapper, header, alerts semánticos, tablas striped, muted) | Staff Directory y Carnet UI en oscuro: superficies oscuras |
| Créditos | Partial centralizado, año dinámico | `© 2026 KronoSchool. Todos los derechos reservados.` / `Desarrollado por Irving Corro.` |
| Logotipo | Lockup dual claro/oscuro (ya en identidad; revalidado) | Login aside y tarjeta móvil |

---

## 3. Datos académicos locales (funcionalidad existente)

Nada de SQL directo ni desactivación de seguridad. Endpoints ya existentes, sesión autenticada.

| Dato | Cómo se configuró | Resultado |
|------|-------------------|-----------|
| Docente de prueba | `POST /SaveAssignments` (`TeacherAssignment`) | GEOGRAFÍA 7 P y GEOGRAFÍA 10 A2 |
| Estudiante de prueba | `POST /StudentAssignment/UpdateGroupAndGrade` | Grado 10 · Grupo A · Mañana |
| Acceso de plataforma | Club de Padres: `POST /ClubParents/Carnet/MarkPaid` y `POST /ClubParents/Platform/Activate` | Estudiante entra a Dashboard, estado **Activo** (ya no AccessPending) |
| Consejería | `POST /CounselorAssignment/CreateAjax` + antiforgery | Consejero Local → 10 A |
| Actividad | UI `/TeacherGradebook` → `CreateActivity` | **1T y 2T inactivos** (regla de negocio respetada). **3T PASS:** «Mapa de América Central» / Ejercicios diarios. Grupo 10 A2 con lista real (Aguilar, Aizprua, Álvarez, …) |
| Catálogo restaurado | Sin alterar | 1891 estudiantes, 170 staff, grados 7–12, 1166 asignaciones de materia |

Usuarios locales (contraseña `Admin123!`): ver sección 2 de `INFORME_VALIDACION_FINAL_KRONOSCHOOL.md`.

---

## 4. Pruebas ejecutadas (resumen)

Herramienta: **Playwright Chromium** headless, 7 viewports × claro/oscuro, `fullPage: true`.  
Registro: `Evidencias_Certificacion_Visual_KronoSchool/capture-log.json` (190 filas).

| Bloque | Combinaciones | PASS | FAIL | NOT RUN |
|--------|---------------|------|------|---------|
| Prioritarias (login, gradebook, directorios, User, Compose, FormatoCarpetas, carnet UI, credencial UI) | 126 (9 rutas × 7 × 2) | 126 | 0 | 0 |
| Muestra de inventario (1366 y 390 × 2 temas) | 64 | 56 | 8 | — |
| Resto de `.cshtml` (CRUD, pagos, prematriculación, impresos, etc.) | — | — | — | **NOT RUN** vista a vista |

Los 8 FAIL son siempre:

- `/Schedule/Index` HTTP **500** (1366 y 390, claro y oscuro)
- `/Attendance/Index` **timeout 35 s** (mismos 4 cortes)

No se corrigieron: exigirían controlador/servicio, fuera de alcance.

### Limitación de evidencia

En páginas **altas** (directorios, User/Index, Carnet UI) el `fullPage` de Playwright recoserá el sidebar `position:fixed` y parecerá que el menú pisa el título. Los dashboards que caben en un viewport (`admin-home`, `student-home` a 1366) muestran el layout correcto, con contenido a la derecha del sidebar. No se cambió el margen de AdminLTE para «arreglar» el artefacto de captura.

---

## 5. Compilación y Git

```
dotnet build  →  0 Error(s), 2 Warning(s) NU1903 AutoMapper 16.1.1
```

Advertencias preexistentes (no se actualizó AutoMapper):

- GHSA-6vhm-j9h7-f9gh
- GHSA-gpwp-5797-mjff

`git diff --stat` sobre `Controllers`, `Services`, `Models`, `Migrations`: **vacío**.  
Rama actual: `feature/eduplaner-visual-redesign`.

---

## 6. Pendientes para el revisor

1. Revisar capturas en `Evidencias_Certificacion_Visual_KronoSchool/{light,dark}/{viewport}/`.
2. Decidir si el 500 de horarios y el timeout de asistencia se investigan en un ticket **funcional** aparte.
3. Formato para Carpetas: rellenar combos con el catálogo del año activo (dato, no chrome).
4. Autorizar o rechazar merge / Render. **Esta entrega no despliega.**

---

## 7. Entregables

| Archivo | Contenido |
|---------|-----------|
| `INFORME_CERTIFICACION_VISUAL_KRONOSCHOOL.md` | Este documento |
| `MATRIZ_VALIDACION_TOTAL_KRONOSCHOOL.md` | Inventario de vistas + Playwright |
| `MATRIZ_REGRESION_FUNCIONAL_KRONOSCHOOL.md` | Auth, roles, datos, reglas no tocadas |
| `Evidencias_Certificacion_Visual_KronoSchool/` | PNG + `capture-log.json` |
| `ENTREGABLES_CERTIFICACION_VISUAL_KRONOSCHOOL.zip` | Paquete para revisión |
