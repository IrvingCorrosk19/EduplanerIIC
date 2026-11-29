# KronoSchool Design System

Identidad SaaS educativa propia. Referencias de calidad (Metronic / Sneat / Tabler) **sin copiar plantillas comerciales**.

## Principios

Modernidad, confianza institucional, densidad útil, simplicidad y consistencia.

## Tokens

| Token | Valor |
|---|---|
| Primary | `#2563EB` |
| Secondary / muted | `#64748B` |
| Background | `#F8FAFC` |
| Surface | `#FFFFFF` |
| Sidebar | `#0F172A` |
| Text | `#0F172A` |
| Success | `#16A34A` |
| Warning | `#D97706` |
| Danger | `#DC2626` |
| Border | `#E2E8F0` |
| Radius | 8–12 px |
| Font | Inter |

Archivo: `wwwroot/css/eduplaner-design-system.css`

## Iconografía

**Font Awesome 6** es la línea oficial actual (ya usada en menús y vistas).  
No se mezcló Lucide para evitar dos sistemas en paralelo.

## Componentes cubiertos por CSS global

Botones, cards, tablas, formularios, select, badges, alerts, modales, tabs, paginación, DataTables, Select2, SweetAlert, navbar, sidebar, footer, login.

## Modo oscuro

Opt-in con el botón de luna del navbar (`#epThemeToggle`). Guarda `ep-theme` en `localStorage`. Afecta tokens de fondo/texto/bordes. No altera cálculos ni datos.

## Archivos de implementación

- `wwwroot/css/eduplaner-design-system.css`
- `wwwroot/js/eduplaner-shell.js` (ítem activo del menú, tooltips en compacto, tema)
- `Views/Shared/_EduplanerHead.cshtml`
- `Views/Shared/_EduplanerFooter.cshtml`
