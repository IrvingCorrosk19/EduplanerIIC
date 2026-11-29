# Matriz de validación total — KronoSchool

**Fecha:** 29 de noviembre de 2026  
**Evidencia:** `Evidencias_Certificacion_Visual_KronoSchool/`  
**Leyenda:** PASS | FAIL | BLOCKED | NOT RUN

Totales Playwright (sesiones reales): **190** filas en `capture-log.json` → **182 PASS**, **8 FAIL**, **0 BLOCKED**.  
Las vistas no abiertas se marcan **NOT RUN**. **No hay 100 % de aprobación.**

Resoluciones ejecutadas en el bloque prioritario: 1920×1080, 1440×900, 1366×768, 1024×768, 768×1024, 390×844, 360×800 × claro/oscuro.

---

## A. Vistas prioritarias (ejecutadas 7×2)

| Ruta | Rol | Claro | Oscuro | Resultado | Notas |
|------|-----|-------|--------|-----------|-------|
| `/Auth/Login` | anónimo | 7 vp | 7 vp | **PASS** | Tema sin overlap en 390; créditos; logo |
| `/TeacherGradebook/Index` | teacher | 7 vp | 7 vp | **PASS** | Combo GEOGRAFÍA 7 P / 10 A2. Playwright abre 7 P (sin alumnos). 10 A2 + actividad 3T en captura manual |
| `/SuperAdmin/StudentDirectory` | superadmin | 7 vp | 7 vp | **PASS** | 1891 registros |
| `/SuperAdmin/StaffDirectory` | superadmin | 7 vp | 7 vp | **PASS** | Sin toolbar blanca en oscuro |
| `/User/Index` | admin | 7 vp | 7 vp | **PASS** | Tabla con estudiantes reales |
| `/Messaging/Compose` | admin | 7 vp | 7 vp | **PASS** | Título KronoSchool |
| `/FormatoCarpetasReport/Index` | admin | 7 vp | 7 vp | **PASS** chrome | Combos de grado vacíos (dato) |
| `/StudentIdCard/ui` | superadmin | 7 vp | 7 vp | **PASS** | Listado real, carnets pagados |
| `/InstitutionalCredential/ui` | superadmin | 7 vp | 7 vp | **PASS** | Shell SuperAdmin |

Artefacto: `fullPage` en tablas largas recose el sidebar fijo. No se usa como FAIL de layout; los dashboards cortos (1366) muestran margen correcto.

---

## B. Muestra de inventario (1366 y 390 × 2 temas)

| Ruta | Rol | Resultado | Notas |
|------|-----|-----------|-------|
| `/Home/Index` | teacher, admin, student, director, secretaria, padre | **PASS** | Estudiante **Activo** (ya no AccessPending) |
| `/SuperAdmin/Index` | superadmin | **PASS** | |
| `/TeacherAssignment/Index` | admin | **PASS** | |
| `/StudentAssignment/Index` | admin | **PASS** | |
| `/CounselorAssignment/Index` | admin | **PASS** | Incluye Consejero Local 10 A |
| `/AcademicCatalog/Index` | admin | **PASS** | |
| `/AprobadosReprobados/Index` | admin | **PASS** | |
| `/OrientationReport/Index` | consejero | **PASS** | Portal Orientación |
| `/ClubParents/Students` | padre | **PASS** | |
| `/Schedule/Index` | teacher | **FAIL** | HTTP 500 × 4 (claro/oscuro × 1366/390). Preexistente |
| `/Attendance/Index` | admin | **FAIL** | Timeout 35 s × 4. Preexistente |

---

## C. Inventario individual de `Views/` (173 `.cshtml`)

Criterio: **PASS** solo si se navegó en esta certificación. El resto del shell rediseñado queda **NOT RUN** (heredan layout). Impresos `Layout = null` = **NOT RUN** a propósito (fuera de rebrand).

### Auth / error

| Vista | Resultado |
|-------|-----------|
| Auth/Login | PASS |
| Auth/ForgotPassword | NOT RUN (GET 404 preexistente; no se añadió acción) |
| Auth/Register | NOT RUN |
| Auth/ResetPassword | NOT RUN |
| Auth/AccessDenied | NOT RUN en esta pasada (sí en validación previa: 403 admin→gradebook) |
| Shared/Error | NOT RUN |

### Shell / partials

| Vista | Resultado |
|-------|-----------|
| Shared/_AdminLayout, _SuperAdminLayout, _LoginLayout, _MainLayout, _Layout | PASS (cubiertos por las rutas) |
| Shared/_KronoSchoolLogo, _KronoSchoolCredits, _EduplanerHead, _EduplanerFooter | PASS |
| Shared/_Menu, _ValidationScriptsPartial, _InformeInstitucionalFiltros | NOT RUN aislados |
| Shared/Partials/* | NOT RUN aislados |

### SuperAdmin

| Vista | Resultado |
|-------|-----------|
| SuperAdmin/Index | PASS |
| SuperAdmin/StudentDirectory | PASS |
| SuperAdmin/StaffDirectory | PASS |
| SuperAdmin/ListSchools, ListAdmins, CreateSchoolWithAdmin, EditSchool, EditUser | NOT RUN |
| SuperAdmin/SystemSettings, SystemStats, EmailApiSettings, Backup, ActivityLog | NOT RUN |

### Docente / académico

| Vista | Resultado |
|-------|-----------|
| TeacherGradebook/Index | PASS |
| TeacherGradebookDuplicate/Index | NOT RUN |
| TeacherAssignment/Index | PASS |
| StudentAssignment/Index, Upload | PASS Index; Upload NOT RUN |
| SubjectAssignment/Index, Upload | NOT RUN |
| AcademicAssignment/Index, Upload | NOT RUN |
| AcademicCatalog/Index | PASS |
| CounselorAssignment/Index | PASS |
| CounselorAssignment/Create, Edit | NOT RUN |
| Attendance/Index, Edit | FAIL Index; Edit NOT RUN |
| Schedule/Index, ByTeacher | FAIL Index; ByTeacher NOT RUN |
| ScheduleConfiguration/Index | NOT RUN |
| StudentSchedule/MySchedule | NOT RUN |
| TimeSlot/Index, Create, Edit | NOT RUN |
| TeacherWorkPlan/Index, Create, Edit | NOT RUN |
| Activity/Index (si aplica) | NOT RUN |

### Reportes

| Vista | Resultado |
|-------|-----------|
| FormatoCarpetasReport/Index | PASS |
| FormatoCarpetasReport/VistaPrevia | NOT RUN (impresión, Layout null) |
| AprobadosReprobados/Index | PASS |
| AprobadosReprobados/VistaPrevia | NOT RUN (impresión) |
| HabitosActitudesReport/Index | NOT RUN |
| HabitosActitudesReport/VistaPrevia | NOT RUN (impresión) |
| CalificacionesInforme/VistaPrevia* | NOT RUN (impresión) |
| Reportes/Index | NOT RUN |
| OrientationReport/Index | PASS |
| StudentReport/Index | NOT RUN |
| DisciplineReport/Index, Details | NOT RUN |
| Director/Director, DirectorWorkPlans/Index | NOT RUN (sí dashboard director) |

### Usuarios / escuela / catálogo

| Vista | Resultado |
|-------|-----------|
| User/Index | PASS |
| User/Create, Edit, Details, Delete | NOT RUN |
| Student/Index, Create, Edit, Details, Delete, AccessPending | NOT RUN (AccessPending ya no aplica al alumno de prueba) |
| StudentProfile/Index | NOT RUN |
| StudentOrientation/Index | NOT RUN |
| School/Index, Create, Edit, Details, Delete | NOT RUN |
| Subject, Area, Group, Specialty, SecuritySetting CRUD | NOT RUN |
| Home/Index | PASS (varios roles) |
| Home/Privacy | NOT RUN |
| ChangePassword/Index | NOT RUN |

### Mensajería / club padres / carnets

| Vista | Resultado |
|-------|-----------|
| Messaging/Compose | PASS |
| Messaging/Inbox, Sent, Detail | NOT RUN |
| ClubParents/Students | PASS |
| StudentIdCard/Index (ui) | PASS |
| StudentIdCard/Generate, Scan | NOT RUN |
| StudentIdCard/PublicEmergencyInfo* | NOT RUN (público / impresión) |
| InstitutionalCredential/Index (ui) | PASS |
| InstitutionalCredential/Generate | NOT RUN |
| InstitutionalCredential/PublicMember* | NOT RUN |
| IdCardSettings/Index | NOT RUN |
| StaffInstitutionalProfile/Index | NOT RUN |

### Pagos / prematriculación / email / admin extra

| Vista | Resultado |
|-------|-----------|
| Payment/* (Index, Register, Receipt, Reports, …) | NOT RUN |
| PaymentConcept/* | NOT RUN |
| Prematriculation/*, PrematriculationPeriod/* | NOT RUN |
| EmailConfiguration/*, Admin/EmailJobs, UserPasswordManagement | NOT RUN |
| AuditLog, Group, Area remaining CRUD | NOT RUN |

---

## D. Conteos

| Estado | Significado en esta matriz |
|--------|----------------------------|
| PASS | Ruta abierta, HTTP 200 (o 403 esperado en ciclos previos), chrome KronoSchool |
| FAIL | Schedule 500; Attendance timeout |
| BLOCKED | Ninguna en esta pasada |
| NOT RUN | No se navegó el `.cshtml` en esta certificación |

No se marca PASS lo no ejecutado.
