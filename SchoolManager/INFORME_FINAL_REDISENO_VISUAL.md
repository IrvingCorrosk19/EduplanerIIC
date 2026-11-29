# Informe final — rediseño visual Eduplaner (fase de shell + sistema de diseño)

## Resultado

Eduplaner deja de verse como un AdminLTE “recoloreado”. El shell (sidebar, navbar, footer), el login y todos los módulos que usan `_AdminLayout` / `_SuperAdminLayout` heredan el **Eduplaner Design System**: Inter, superficie clara, sidebar `#0F172A`, primario `#2563EB`, cards de 12px y tablas de producto SaaS.

No es un rediseño pixel a pixel de cada una de las 169 vistas; es una **transformación de plataforma**: una capa visual única sustituye el aspecto AdminLTE en toda la aplicación autenticada, sin tocar lógica.

## Archivos principales modificados

- `Views/Shared/_AdminLayout.cshtml`
- `Views/Shared/_SuperAdminLayout.cshtml`
- `Views/Shared/_MainLayout.cshtml`
- `Views/Shared/_LoginLayout.cshtml`
- `Views/Shared/_Layout.cshtml`
- `Views/Auth/Login.cshtml`
- `Views/Auth/ForgotPassword.cshtml`
- `Views/Home/Index.cshtml`
- `Views/SuperAdmin/Index.cshtml`
- `Views/FormatoCarpetasReport/Index.cshtml`
- `wwwroot/css/eduplaner-design-system.css` (nuevo)
- `wwwroot/js/eduplaner-shell.js` (nuevo)
- `Views/Shared/_EduplanerHead.cshtml` (nuevo)
- `Views/Shared/_EduplanerFooter.cshtml` (nuevo)

Respaldo previo: `VisualBackup/layouts/`.

## Dependencias

- **Reemplazadas visualmente:** paleta AdminLTE, footer azul/dorado, login dorado.
- **Pendientes / conservadas a propósito:** JS de AdminLTE, Font Awesome, DataTables, SweetAlert2, Bootstrap Icons en gradebook, vistas `Layout = null` de impresión.

## Confirmaciones de no-regresión estructural

- **Base de datos:** no modificada. Sin migraciones nuevas.
- **Lógica de negocio:** no modificada. Sin cambios en servicios, controladores, repositorios ni cálculos.
- **Roles y permisos:** las condiciones Razor del menú no se alteraron.
- **PDF / Excel / carnets:** vistas de impresión no restilizadas.

## Compilación

Exitosa (`0` errores).

## Riesgos

1. Algunas vistas tienen CSS inline que gana al design system.
2. Hay **dos** inclusiones de Bootstrap 5 en `_AdminLayout` (histórico). No se eliminaron para no romper JS.
3. El modo oscuro puede verse irregular en páginas con colores hardcodeados (p. ej. celdas del gradebook).
4. Font Awesome se mantuvo en lugar de Lucide para no romper el menú.

## Git

- Rama: `feature/eduplaner-visual-redesign`
- **No hay push a `main` ni a Render.**
- Merge a principal: requiere autorización explícita.

## Siguiente iteración (si se autoriza)

Pulido vista-a-vista de TeacherGradebook, directorios y mensajería; unificar CDNs de Bootstrap; capturas ANTES/DESPUÉS con la app en local.
