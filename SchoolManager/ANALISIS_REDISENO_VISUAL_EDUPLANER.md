# Análisis del rediseño visual de Eduplaner

**Rama:** `feature/eduplaner-visual-redesign`  
**Fecha:** 29 de noviembre de 2026  
**Alcance:** solo presentación. Sin cambios de base de datos, controladores, servicios ni cálculos.

## Stack visual encontrado

| Recurso | Versión / estado | Decisión |
|---|---|---|
| Bootstrap | 5.1 local y 5.3.2/5.3.3 por CDN (duplicado en layouts) | Conservar. Objetivo ya es Bootstrap 5. No se forzó una unificación de CDN para no romper vistas. |
| AdminLTE | CSS + JS en `wwwroot/lib/adminlte` | **Capa de compatibilidad.** Se mantiene `pushmenu`, `treeview`, `wrapper`, `sidebar-mini`. |
| Font Awesome 6 | Local y CDN | Se conserva como única línea de iconos. Lucide/Tabler exigiría reescribir 169 vistas. |
| Bootstrap Icons | CDN en gradebook | Se deja (ya usado en Portal Docente). |
| DataTables 1.13.6 | CDN | Conservado. Restilizado por CSS. |
| Select2 / SweetAlert2 / jQuery | Existentes | Conservados. |
| Inter | Nuevo via Google Fonts | Tipografía del design system. |

## Layouts

| Layout | Uso | Rediseño |
|---|---|---|
| `_AdminLayout.cshtml` | Casi toda la app autenticada | Sidebar, navbar, footer, assets del design system |
| `_SuperAdminLayout.cshtml` | Superadmin, carnets, directorios | Igual |
| `_MainLayout.cshtml` | Layout secundario con `_Menu` | Assets + footer |
| `_LoginLayout.cshtml` | Login / recuperar / registro | Cuerpo `ep-auth` |
| `_Layout.cshtml` | Fallback (`_ViewStart`, AccessDenied) | Marca y pie |
| `Layout = null` | PDF, certificados, carnets públicos, recibos | **No se tocan** (formatos de impresión) |

## Qué se puede reemplazar vs. qué requiere compatibilidad

**Reemplazo visual seguro (CSS overlay):** cards, botones, tablas, formularios, badges, tabs, DataTables, footer, colores de AdminLTE.

**Requiere compatibilidad (no eliminar aún):**

- `data-widget="pushmenu"`
- `data-widget="treeview"`
- clases `main-sidebar`, `main-header`, `content-wrapper`, `nav-sidebar`, `nav-link`, `menu-open`
- IDs de JavaScript en TeacherGradebook, reportes, mensajería
- `unread-badge` / `unread-badge-top`

AdminLTE **no se eliminó**. Ninguna funcionalidad depende de su aspecto, pero sí de sus widgets JS.

## Respaldo

Copias previas en `VisualBackup/layouts/`. El historial Git de la rama es el respaldo principal.
