# Informe Fase 2 — rediseño visual individual de Eduplaner

Fecha: 2026-11-29  
Rama: `feature/eduplaner-visual-redesign`  
Alcance: exclusivamente visual. Sin merge a `main`, sin despliegue a Render.

## Resultado

La Fase 2 transforma el chrome de módulo (héroes, filtros, cards, tabs, tablas y encabezados) para que Eduplaner deje de verse como AdminLTE con un tema. El sistema de diseño de la Fase 1 se consolidó y se aplicó **rediseño estructural** a las 9 rutas prioritarias y a un conjunto amplio de índices de módulo.

**No se declara el trabajo como cerrado al 100 %.** Quedan vistas CRUD/upload/detalle que aún heredan tokens globales sin un hero propio, y las pruebas autenticadas en navegador quedaron bloqueadas por credenciales (ver FASE 2.5).

## FASE 2.1 — Inventario real

- Total de archivos `.cshtml`: **171**
- Matriz por vista: `MATRIZ_VALIDACION_VISUAL_POR_VISTA.md`
- Criterio: una vista no se marca terminada solo por heredar CSS global.

## FASE 2.2 — Rediseño individual (prioridad)

| Ruta | Cambio visual |
|------|----------------|
| `/TeacherGradebook/Index` | Encabezado de superficie (sin degradado AdminLTE), tabs como píldoras de producto, card-header del DS. IDs `notas-tab` / `resumen-tab` / `asistencia-tab` / `disciplina-tab` conservados. |
| `/SuperAdmin/StudentDirectory` | Hero `sm-page-hero`, filtros `sm-filter-card`, wrap `sm-staff-page`. Form GET, IDs y AJAX de fotos intactos. |
| `/SuperAdmin/StaffDirectory` | Ya tenía hero/filtros; alineado al DS (tokens + oscuro). |
| `/SuperAdmin/Index` | Dashboard de tiles SaaS (sin `card-header` de colores AdminLTE). Mismas acciones. |
| `/User/Index` | Hero de superficie, card-header sin degradado azul. IDs del formulario y DataTables conservados. |
| `/Messaging/Compose` | Shell centrado `compose-shell` + hero. `asp-action Compose`, Select2 e IDs intactos. |
| `/FormatoCarpetasReport/Index` | Hero + card de filtros. IDs `nivelEducativo`, `materiaId`, `grupoCombo`, `btn-vista`, `btn-excel` intactos. |
| `/StudentIdCard/ui` (`StudentIdCard/Index`) | Hero alineado a la izquierda con acción de configuración. Filtros/tabla masiva intactos. |
| `/InstitutionalCredential/ui` | Conserva `sm-staff-page` / `sm-page-hero`; tokens DS y oscuro. |

También se modernizó chrome de: Messaging Inbox/Sent/Detail, Reportes, AcademicCatalog, AcademicAssignment, ListSchools, ListAdmins, SystemSettings, ActivityLog, AprobadosReprobados, Hábitos y actitudes, ChangePassword, Director, TeacherAssignment, StudentAssignment, SubjectAssignment, StudentProfile, StudentReport, TeacherGradebookDuplicate, OrientationReport.

Vistas `Layout = null` (impresión, carnet público, recibos) **no** se restilizaron.

## FASE 2.3 — Identidad

Referencias de calidad (Metronic / Sneat / Tabler) usadas como criterio, no como plantillas copiadas.

Identidad Eduplaner: Inter, primario `#2563EB`, sidebar `#0F172A`, superficies blancas, radios 12px, héroes de card (no banners azules), tabs tipo píldora, filtros en card, tablas con overflow-x.

JS de AdminLTE (`pushmenu`, `treeview`, clases `wrapper` / `main-sidebar`) **conservado**.

## FASE 2.4 — Riesgos de la Fase 1

| Riesgo | Acción |
|--------|--------|
| Bootstrap duplicado (local + 5.3.0-alpha1 + 5.3.2 CSS/JS) | Una sola línea Bootstrap **5.3.2** en `_AdminLayout`, `_MainLayout`, `_SuperAdminLayout`, `_LoginLayout`, `_Layout`. |
| CSS inline vs global | Neutralización de degradados `#2563eb → #1e40af` en vistas de módulo; override DS para `card-header[style*="2563eb"]`. |
| Modo oscuro | Superficies forzadas en cards, modales, tablas, héroes, DataTables wrappers. |
| Tablas | `.ep-table-wrap` / `.table-responsive` con overflow-x. |
| Layouts | Misma cadena CSS/JS entre Admin / Main / SuperAdmin. |
| Modales | Márgenes y scroll en viewport ≤576px. |
| AdminLTE JS | Conservado a propósito. |

## FASE 2.5 — Pruebas reales en navegador

Entorno: `dotnet run --launch-profile http` → `http://localhost:5172`  
BD: `schoolmanagement` local (Postgres), aislada de Render.

Ejecutado:

- Login (claro): formulario, toggle de contraseña, remember-me, SweetAlert de error.
- Intento `superadmin@schoolmanager.com` / `Admin123!` → **autenticación fallida**.
- Intento `admin@local.com` / `Admin123!` → **autenticación fallida**.
- La BD restaurada no usa las claves de seed documentadas. No se crearon usuarios ni se alteraron hashes (restricción de no modificar datos).

**Bloqueo:** sin sesión no se pudieron recorrer módulos autenticados, roles, dark mode in-app, tablas internas, ni resoluciones 1920–360 sobre esas vistas.

No se marcan como **aprobadas** las pruebas de TeacherGradebook, directorios, mensajería, reportes ni dashboards.

Evidencias: `Evidencias_Fase2_RedesenoVisual/`.

Defecto visual observado (preexistente, no corregido porque el mensaje viene de autenticación): SweetAlert muestra `contrase&#xF1;a` en lugar de `contraseña`.

`/Auth/ForgotPassword` responde **404** (no hay acción de controlador). No se creó endpoint.

## FASE 2.6 — Validación Git y compilación

```
dotnet build  →  0 errores / 4 warnings NU1903 AutoMapper (preexistentes)
```

`git diff` **no** incluye:

- `Controllers/`
- `Services/`
- `Models/`
- `Migrations/`
- reportes PDF/Excel de impresión

Cambios limitados a vistas Razor, layouts, `wwwroot/css/eduplaner-design-system.css`, `wwwroot/js/eduplaner-shell.js` y documentos de esta fase.

## Criterio de finalización — estado honesto

| Criterio | Estado |
|----------|--------|
| Rediseño individual de vistas prioritarias | Hecho |
| Coherencia visual de plataforma (DS + chrome) | Hecho en shell y módulos tocados |
| Todas las ~169 vistas con layout propio de módulo | **Pendiente** en CRUD/upload/detalle |
| Funcionalidades existentes conservadas (código) | Sí (sin cambios de lógica) |
| Pruebas reales por rol y resolución | **Bloqueadas** por credenciales |
| Evidencias visuales | Parciales (login) |
| Cero DB / cero lógica | Cumplido en el diff de esta rama |

## Siguiente paso recomendado

1. Credencial de prueba en la BD local **sin tocar producción**.  
2. Recorrer las 9 rutas prioritarias + un índice por rol a 1920 / 1366 / 768 / 390.  
3. Segunda pasada de héroes en Create/Edit/Upload restantes.

## Entregables

- `INFORME_FASE_2_REDISENO_VISUAL.md`
- `MATRIZ_VALIDACION_VISUAL_POR_VISTA.md`
- `MATRIZ_REGRESION_FUNCIONAL.md`
- `Evidencias_Fase2_RedesenoVisual/`
- `ENTREGABLES_FASE_2_REDISENO_VISUAL.zip`
