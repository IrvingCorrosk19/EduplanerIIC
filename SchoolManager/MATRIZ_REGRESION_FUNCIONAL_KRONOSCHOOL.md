# Matriz de regresión funcional — KronoSchool

**Fecha:** 29 de noviembre de 2026  
**Alcance de código:** visual. Esta matriz comprueba que las reglas de negocio **siguen vigentes** y que no se alteró la lógica.

Leyenda: PASS | FAIL | BLOCKED | NOT RUN

---

## 1. Controles que no se tocaron

| Área | ¿Diff Git? | Resultado |
|------|------------|-----------|
| `Controllers/` | Vacío | PASS (sin cambio) |
| `Services/` | Vacío | PASS |
| `Models/` | Vacío | PASS |
| `Migrations/` | Vacío | PASS |
| Cálculo / redondeo de notas | No modificado | PASS (no ejecutado recálculo masivo → no se afirma cobertura numérica) |
| Asistencia (reglas) | No modificado | PASS código; **FAIL** carga de `/Attendance/Index` (timeout) |
| Autenticación / roles / permisos | No modificado | PASS |
| PDF / Excel | No modificado | NOT RUN generación de archivos |
| Base de producción / Render | No usada | PASS aislamiento |
| AutoMapper | No actualizado | PASS restricción; ver NU1903 |

---

## 2. Autenticación y roles (ejecutado)

| Caso | Resultado | Notas |
|------|-----------|-------|
| Login `admin@local.com` | PASS | Dashboard IPT San Miguelito |
| Login `teacher.local@kronoschool.test` | PASS | Portal docente |
| Login `superadmin@schoolmanager.com` | PASS | Panel SuperAdmin |
| Login `estudiante.local@kronoschool.test` **después** de activar plataforma | PASS | Dashboard, estado Activo, menú Mis Calificaciones |
| Login `padre.local@kronoschool.test` | PASS | Club de Padres |
| Login `consejero.local@kronoschool.test` | PASS | Portal Orientación |
| Login `director.local@kronoschool.test` | PASS | Dashboard |
| Login `secretaria.local@kronoschool.test` | PASS | Dashboard |
| Admin → `/TeacherGradebook/Index` | PASS (ciclo previo) | **403** esperado, permiso conservado |
| GET `/Auth/ForgotPassword` | FAIL preexistente | 404, sin acción de controlador. No se añadió endpoint |

---

## 3. Datos sintéticos vía funcionalidad existente

| Caso | Endpoint / UI | Resultado |
|------|---------------|-----------|
| Asignar materias al docente | `POST /SaveAssignments` | PASS — GEOGRAFÍA 7 P y 10 A2 |
| Asignar grado/grupo al estudiante | `POST /StudentAssignment/UpdateGroupAndGrade` | PASS — 10 A Mañana |
| Pago de carnet | `POST /ClubParents/Carnet/MarkPaid` | PASS |
| Activar plataforma | `POST /ClubParents/Platform/Activate` | PASS — desbloquea al estudiante |
| Crear asignación de consejero | `POST /CounselorAssignment/CreateAjax` + token | PASS — 10 A |
| Crear actividad 1T | UI gradebook | **BLOCKED** por regla: trimestre 1T inactivo. No se forzó activación |
| Crear actividad 2T | UI gradebook | **BLOCKED** igual |
| Crear actividad 3T | `POST /TeacherGradebook/CreateActivity` | PASS — «Mapa de América Central» |
| Guardar notas / redondeo | — | NOT RUN (no se grabó una nota para no alterar cómputos de prueba más de lo pedido) |
| Tomar asistencia | `/Attendance/Index` | FAIL timeout de vista; no se alteró el servicio |

---

## 4. Seguridad (no se desactivó)

| Control | Resultado |
|---------|-----------|
| Antiforgery en CreateAjax / CreateActivity / ClubParents | PASS (peticiones con token) |
| ClubParents solo rol `clubparentsadmin` | PASS (flujo con padre.local) |
| Gradebook solo rol `teacher` | PASS (403 admin en ciclo previo) |
| SaveAssignments rechaza combo ya asignado a otro docente | PASS (mensaje de negocio; se eligió combo libre) |
| Trimestres inactivos impiden operaciones | PASS (1T/2T) |

---

## 5. Defectos funcionales observados (no introducidos por el CSS)

| ID | Descripción | Estado |
|----|-------------|--------|
| REG-SCH-500 | `/Schedule/Index` HTTP 500 con docente de prueba | FAIL — preexistente; fuera de alcance visual |
| REG-ATT-TO | `/Attendance/Index` no llega a `domcontentloaded` en 35 s | FAIL — preexistente |
| REG-FP-404 | ForgotPassword GET 404 | FAIL — preexistente |
| REG-FC-EMPTY | Combos de FormatoCarpetas vacíos para admin local | NOT RUN llenado; chrome PASS |
| NU1903 | AutoMapper 16.1.1 GHSA-6vhm-j9h7-f9gh y GHSA-gpwp-5797-mjff | Documentado; **no actualizado** |

---

## 6. Conclusión de regresión

La identidad visual **no** modificó controladores ni cálculos. Login, roles, asignaciones, pago/activación Club de Padres y alta de actividad en trimestre **activo** se comportan según las reglas actuales.

No hay certificación funcional al 100 %: horarios 500, asistencia timeout, ForgotPassword 404 y FormatoCarpetas sin catálogo para este admin quedan abiertos. Deben tratarse en tickets aparte **después** de la autorización de despliegue visual, o bloquear el deploy si el revisor los considera gate.
