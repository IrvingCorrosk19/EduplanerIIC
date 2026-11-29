# Inventario de vistas Eduplaner

Total aproximado: **169** archivos `.cshtml` en `Views/`.

## Cubiertas por el design system (layouts rediseñados)

Todas las vistas con `Layout = "_AdminLayout"` o `"_SuperAdminLayout"` heredan sidebar, navbar, tipografía, cards, tablas y formularios. Incluye, entre otras:

- Home/Dashboard
- TeacherGradebook/Index (Portal docente)
- User, Student, School, Subject, Attendance
- Messaging (Inbox, Compose, Detail, Sent)
- Reportes institucionales (FormatoCarpetas, AprobadosReprobados, CalificacionesInforme, Hábitos)
- SuperAdmin (Index, escuelas, directorios, settings)
- StudentIdCard/ui e InstitutionalCredential/ui (shell; no el PDF)
- Horarios, prematriculación, pagos, consejería, disciplina

## Vistas de autenticación rediseñadas de forma explícita

- `Auth/Login.cshtml`
- `Auth/ForgotPassword.cshtml`
- `Auth/Register.cshtml` y `ResetPassword.cshtml` (heredan `_LoginLayout`)

## Vistas intencionalmente no restilizadas (impresión / públicos)

`Layout = null`:

- `FormatoCarpetasReport/VistaPrevia.cshtml`
- `AprobadosReprobados/VistaPrevia.cshtml`
- `CalificacionesInforme/VistaPrevia*.cshtml`
- `HabitosActitudesReport/VistaPrevia.cshtml`
- `Payment/Receipt.cshtml`
- `Prematriculation/Certificate.cshtml`
- `StudentIdCard/PublicEmergencyInfo*.cshtml`
- `InstitutionalCredential/PublicMember*.cshtml`

Criterio de aceptación: **los PDF/Excel y carnets conservan su formato original**.

## Vistas de ejemplo priorizadas

| Ruta | Layout | Estado visual |
|---|---|---|
| `/Auth/Login` | Login | Rediseño completo |
| `/Home/Index` | Admin | Título + cards del sistema |
| `/TeacherGradebook/Index` | Admin | Shell + CSS propio existente + overlay |
| `/SuperAdmin/Index` | SuperAdmin | Shell + tarjetas |
| `/SuperAdmin/StudentDirectory` | SuperAdmin | Tablas/DataTables del sistema |
| `/SuperAdmin/StaffDirectory` | SuperAdmin | Igual |
| `/User/Index` | Admin | Igual |
| `/Messaging/Compose` | Admin | Formularios del sistema |
| `/FormatoCarpetasReport/Index` | Admin | Filtros en card |
| `/StudentIdCard/ui` | SuperAdmin | Shell |
| `/InstitutionalCredential/ui` | SuperAdmin | Shell |
