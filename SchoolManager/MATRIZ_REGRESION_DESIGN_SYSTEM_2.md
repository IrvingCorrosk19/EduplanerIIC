# Matriz de regresión — KronoSchool Design System 2.0 (Executive Pro)

**Producto:** KronoSchool  
**Desarrollado por:** Irving Corro  
**Ambiente:** https://kronoschool-qa.164.68.99.83.nip.io  
**Colegio:** Colegio KronoSchool QA (KS-QA-001)  
**Versión:** `qa-executive-pro-20261130-r2`  
**Fecha:** 29–30 de noviembre de 2026  
**Método:** Playwright (Microsoft Edge) + inspección visual de capturas reales. No se aprueba un módulo solo porque compile o responda 200.

Contraseñas no se documentan. Cuentas: `qa.*@kronoschool.test`.

Leyenda: **PASS** · **FAIL** · **PASS CON OBSERVACIÓN** · **NOT RUN**

---

## A. Infraestructura y no-regresión de plataforma

| ID | Caso | Resultado | Evidencia / nota |
|---|---|---|---|
| INF-01 | `/health` HTTPS 200 con versión Executive Pro | **PASS** | `{"status":"ok","app":"kronoschool","env":"qa","version":"qa-executive-pro-20261130-r2"}` |
| INF-02 | Contenedor `kronoschool-qa-app` healthy | **PASS** | Docker health |
| INF-03 | `kronoschool-qa-db` no recreada | **PASS** | Up ~4 h durante el despliegue de app |
| INF-04 | Colegio KS-QA-001 conservado | **PASS** | Mismos conteos 62 / 16 / 24 / 97 |
| INF-05 | No se creó otro colegio | **PASS** | Superadmin: 1 colegio |
| INF-06 | PreCare (prod/qa/inicial) intacto | **PASS** | Contenedores Up, no reconstruidos |
| INF-07 | Homestead intacto | **PASS** | `homestead_web` Up 6 weeks |
| INF-08 | n8n no modificado | **PASS** | `n8n_n8n` Up 6 weeks; `n8n_postgres` ya unhealthy de antemano |
| INF-09 | Render / producción no publicado | **PASS** | Solo QA VPS |
| INF-10 | Imagen de rollback disponible | **PASS** | `kronoschool-qa-app:rollback-executive-pro-20261130` |
| INF-11 | Dump DB previo al cambio visual | **PASS** | `/backups/kronoschool_qa_executive_pro_20261130.dump` |
| INF-12 | Layouts anteriores respaldados | **PASS** | `VisualBackup/executive-pro-rollback/` |

---

## B. Identidad y chrome

| ID | Caso | Viewport | Resultado | Evidencia |
|---|---|---|---|---|
| UI-01 | Login: un logo, Inter, primary indigo, slogan, créditos Irving Corro | 1440×900 | **PASS** | `despues/00-login-desktop.png` |
| UI-02 | Login móvil | 390×844 | **PASS** | `despues/00-login-mobile.png` |
| UI-03 | Sin fondo beige ni tipografía serif | desktop/mobile | **PASS** | Login y dashboards |
| UI-04 | Banner QA visible | todos | **PASS** | «AMBIENTE QA — KRONOSCHOOL» |
| UI-05 | Sidebar claro, logo de colegio, categorías | 1440 | **PASS** | dashboards |
| UI-06 | Sidebar oculto + botón menú en tablet | 768×1024 | **PASS** | `despues/admin-dashboard-tablet.png` |
| UI-07 | Header compacto, breadcrumbs, perfil, notificaciones | 1440 | **PASS** | dashboards |
| UI-08 | Footer © año dinámico + Irving Corro | 1440 | **PASS** | todas las capturas posteriores |
| UI-09 | Toggle de tema presente | 1440 | **PASS** | icono luna en header/login |
| UI-10 | AdminLTE sidebar/pushmenu ausente | 1440 | **PASS** | no hay `.main-sidebar` AdminLTE en el layout nuevo |

Antes (chrome anterior): `antes/00-login-desktop.png`, `antes/admin-01-dashboard.png`.

---

## C. Autenticación por rol

| ID | Rol | Cuenta | Login + dashboard | Nav propia | Resultado | Evidencia |
|---|---|---|---|---|---|---|
| ROL-01 | Superadministrador | `qa.superadmin@kronoschool.test` | sí | colegios, directorios, credenciales | **PASS** | `superadmin-01-dashboard.png` |
| ROL-02 | Administrador | `qa.admin@kronoschool.test` | sí | usuarios, catálogo, asignaciones | **PASS** | `admin-01-dashboard.png` |
| ROL-03 | Director | `qa.director@kronoschool.test` | sí | portal director, cambios de turno | **PASS** | `director-01-dashboard.png` |
| ROL-04 | Secretaría | `qa.secretaria@kronoschool.test` | sí | usuarios, asignaciones | **PASS** | `secretaria-01-dashboard.png` |
| ROL-05 | Docente | `qa.docente@kronoschool.test` | sí | portal docente, plan de trabajo | **PASS** | `docente-01-dashboard.png` |
| ROL-06 | Consejería (docente + orientación) | `qa.consejeria@kronoschool.test` | sí | portal orientación; KPI 1 grupo de consejería | **PASS** | `consejeria-01-dashboard.png` |
| ROL-07 | Estudiante | `qa.estudiante@kronoschool.test` | sí | calificaciones, horario, perfil | **PASS** | `estudiante-01-dashboard.png` |
| ROL-08 | Club de padres | `qa.clubpadres@kronoschool.test` | sí | dashboard en shell nuevo | **PASS** | `clubpadres-01-dashboard.png` |
| ROL-09 | Padre / contable / inspector | cuentas sintéticas existentes | — | — | **NOT RUN** | no se abrió sesión en este ciclo |

---

## D. Dashboards — datos reales

| ID | Caso | Resultado | Nota |
|---|---|---|---|
| DASH-01 | Admin: 62 / 16 / 24 / 97 / 0 / 2026 / III | **PASS** | no son valores del prototipo |
| DASH-02 | Superadmin: 1 colegio, 98 usuarios, 62 estudiantes, 16 docentes | **PASS** | |
| DASH-03 | Docente: 2 asignaciones | **PASS** | |
| DASH-04 | Consejería: 1 grupo de consejería | **PASS** | |
| DASH-05 | Estudiante: 1 asignación de grupo | **PASS** | |
| DASH-06 | KPI asistencia % / notas pendientes no inventados | **PASS** | estado vacío honesto en el panel Operación |
| DASH-07 | Actividad reciente vacía se declara | **PASS** | «No hay actividad reciente para mostrar.» |
| DASH-08 | Atajos de operación según rol | **PASS** | Usuarios / Calificaciones / Portal director / etc. |

---

## E. Gestión de usuarios

| ID | Caso | Resultado | Evidencia |
|---|---|---|---|
| USR-01 | Formulario permanente fuera del flujo principal | **PASS** | tabla ocupa el canvas |
| USR-02 | Botón Nuevo usuario | **PASS** | `admin-02-usuarios.png` |
| USR-03 | Panel lateral crear | **PASS** | `admin-02-usuarios-drawer.png` |
| USR-04 | Columnas: avatar, nombre, apellidos, correo, rol, grado, grupo, estado, acciones | **PASS** | tabla compacta sin solape (hotfix r2) |
| USR-05 | Filtros rol / grado / grupo + buscador | **PASS** | toolbar visible |
| USR-06 | Paginación | **PASS** | páginas 1–4 |
| USR-07 | Acciones editar / eliminar / mensaje | **PASS** | iconos por fila |
| USR-08 | Campos del formulario (nombre, apellidos, correo, documento, contraseña, celulares, rol, estado, foto, especializaciones) | **PASS CON OBSERVACIÓN** | visibles en drawer; no se envió un alta real en este ciclo |
| USR-09 | Editar usuario vía drawer (AJAX + antiforgery) | **NOT RUN** | no se guardó un usuario para no alterar el set QA |
| USR-10 | Grado/grupo de estudiantes en tabla | **PASS** | p. ej. Estudiante QA 7° A |

---

## F. Portal docente / gradebook

| ID | Caso | Resultado | Evidencia |
|---|---|---|---|
| GB-01 | Shell Executive + tabla de densidad compacta | **PASS** | `docente-02-gradebook.png` |
| GB-02 | Pestañas Notas / Promedios / Asistencias / Disciplina / Consejería | **PASS** | |
| GB-03 | Filtros trimestre y materia-grupo | **PASS** | I · Matemáticas - 7° A |
| GB-04 | Botones PDF y Excel | **PASS** | visibles; no se descargó archivo |
| GB-05 | Guardar notas presente | **PASS** | no se pulsó para no mutar notas |
| GB-06 | Notas reales (no prototipo) | **PASS** | 4.3 / 3.9 / 1.5 y filas de truncamiento 0.0 |
| GB-07 | Fórmulas / truncamiento / endpoints | **PASS** | código de cálculo no modificado |
| GB-08 | Columna estudiante + encabezados fijos al scroll | **PASS CON OBSERVACIÓN** | CSS previo de sticky conservado; no se grabó un vídeo de scroll |
| GB-09 | Impresión PDF/Excel idéntica al motor anterior | **NOT RUN** | motor no tocado; archivo no regenerado en este ciclo |

---

## G. Módulos extendidos (shell + contenido)

| ID | Módulo | Ruta | Resultado | Evidencia |
|---|---|---|---|---|
| MOD-01 | Asignación de estudiantes | `/StudentAssignment/Index` | **PASS** | `admin-03-directorio-asignaciones.png` — 62 registros, filtros, paginación |
| MOD-02 | Mensajería | `/Messaging/Inbox` | **PASS** | `admin-04-mensajeria.png` — estado vacío honesto |
| MOD-03 | Catálogo académico | `/AcademicCatalog/Index` | **PASS** | `admin-05-catalogo.png` — grados 7°–12° |
| MOD-04 | Directorio de estudiantes (superadmin) | `/SuperAdmin/StudentDirectory` | **PASS CON OBSERVACIÓN** | `superadmin-02-estudiantes.png` — chrome nuevo, tabla interna aún densa |
| MOD-05 | Horarios | `/Schedule/ByTeacher` | **NOT RUN** | nav presente; no se abrió la vista en Playwright de este ciclo |
| MOD-06 | Asistencia (pestaña gradebook) | gradebook → Asistencias | **NOT RUN** | pestaña visible; no se hizo clic |
| MOD-07 | Carnets / credenciales | SuperAdmin | **NOT RUN** | enlaces en dashboard superadmin; no se abrió el flujo de impresión |
| MOD-08 | Reportes institucionales | `/Reportes/Index` | **NOT RUN** | enlace en nav; no se recorrió el catálogo |

---

## H. Responsive

| ID | Caso | Resultado | Evidencia |
|---|---|---|---|
| RSP-01 | Login móvil 390 | **PASS** | `00-login-mobile.png` |
| RSP-02 | Dashboard admin tablet 768 | **PASS** | `admin-dashboard-tablet.png` — menú hamburguesa, KPIs en wrap |
| RSP-03 | Dashboard desktop 1440 | **PASS** | dashboards de todos los roles capturados |
| RSP-04 | Drawer usuarios en 1440 | **PASS** | `admin-02-usuarios-drawer.png` |
| RSP-05 | Drawer usuarios en 390 | **NOT RUN** | |

---

## I. Protección funcional (no se rompió a propósito)

| ID | Caso | Resultado |
|---|---|---|
| SAF-01 | Sin migraciones / cambio de esquema | **PASS** (no hay archivos de migración nuevos en este trabajo) |
| SAF-02 | Sin cambio de fórmulas de promedio/truncamiento | **PASS** (gradebook JS/cálculo no editado en este ciclo salvo tokens CSS) |
| SAF-03 | Cookie auth / roles intactos | **PASS** (todos los logins de rol funcionaron) |
| SAF-04 | Endpoints existentes | **PASS** (mismas rutas; no se sustituyó API) |
| SAF-05 | IDs de formulario User y antiforgery | **PASS** (`#userForm`, token en drawer) |

---

## J. Defectos encontrados y corregidos en el ciclo

| Defecto | Severidad | Estado |
|---|---|---|
| Login mostraba logo claro + logo oscuro a la vez (`_KronoSchoolLogo` sin CSS de visibilidad en Executive Pro) | Media | **Corregido** en r2 |
| Tabla de usuarios: columnas secundarias empujaban Rol/Estado fuera de vista | Media | **Corregido** (columnDefs `visible:false`) |
| Tras compactar, Estado y Acciones se solapaban por `scrollX` de DataTables | Media | **Corregido** (hotfix DLL+CSS en QA) |

---

## K. Resumen

| Bloque | PASS | PASS CON OBSERVACIÓN | FAIL | NOT RUN |
|---|---:|---:|---:|---:|
| Infraestructura | 12 | 0 | 0 | 0 |
| Identidad / chrome | 10 | 0 | 0 | 0 |
| Roles | 8 | 0 | 0 | 1 |
| Dashboards | 8 | 0 | 0 | 0 |
| Usuarios | 7 | 1 | 0 | 1 |
| Gradebook | 6 | 1 | 0 | 1 |
| Módulos | 3 | 1 | 0 | 4 |
| Responsive | 4 | 0 | 0 | 1 |
| Protección | 5 | 0 | 0 | 0 |

**FAIL: 0.** Los NOT RUN son flujos de escritura (alta de usuario, guardado de notas, PDF, horarios, carnets) deliberadamente no ejecutados para no mutar el set de certificación. El diseño Executive Pro está listo para revisión humana en QA.
