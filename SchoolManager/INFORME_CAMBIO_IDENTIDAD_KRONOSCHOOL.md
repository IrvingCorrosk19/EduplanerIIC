# Informe — cambio de identidad comercial a KronoSchool

Fecha: 2026-11-29  
Rama: `feature/eduplaner-visual-redesign`  
Alcance: identidad visual y comercial. Sin merge, sin despliegue.

## Marca

**Nombre comercial visible:** KronoSchool  
**Desarrollador:** Irving Corro  
**Nombre interno del proyecto:** `SchoolManager` (sin cambio)  
**Namespaces C#, rutas, endpoints, BD:** sin cambio

## Identidad gráfica

Sistema original (no se copió una plantilla comercial). Concepto: **tiempo + escuela** (Krono + School).

| Activo | Uso | Ruta |
|--------|-----|------|
| Isotipo | Menú, favicon, colapsado | `wwwroot/images/brand/kronoschool-mark.svg` |
| Isotipo oscuro | Sidebar / fondos oscuros | `wwwroot/images/brand/kronoschool-mark-dark.svg` |
| Logotipo claro | Login (panel), fondos claros | `wwwroot/images/brand/kronoschool-logo-light.svg` |
| Logotipo oscuro | Login (aside), fondos oscuros | `wwwroot/images/brand/kronoschool-logo-dark.svg` |
| Favicon | Pestaña del navegador | `wwwroot/images/brand/favicon.svg` |
| Raster de referencia | Exploración de marca | `wwwroot/images/brand/raster/` |

El isotipo es una **K** blanca sobre cuadrado `#2563EB` con un arco de reloj en cian (`#7DD3FC`): organización académica y puntualidad.

Los logotipos y nombres de **cada institución educativa** se conservan (`userSchool.Name`, `userSchool.LogoUrl`). KronoSchool solo aparece como respaldo cuando no hay escuela.

## Dónde se aplicó el nombre comercial

- Títulos HTML / pestaña: `… - KronoSchool` (`_AdminLayout`, `_MainLayout`, `_SuperAdminLayout`, `_LoginLayout`, `_Layout`).
- Login, registro, recuperación y restablecimiento de contraseña.
- Sidebar SuperAdmin / Main y fallback del sidebar institucional.
- Navbar (escuela o KronoSchool).
- Footer global y créditos del login.
- Páginas públicas de carnet/credencial (texto visible). El `href` a `https://eduplaner.net/` se **conservó** (dominio existente).
- Error  y acceso denegado.
- Metadatos: `application-name`, `apple-mobile-web-app-title`, `theme-color`.

## Créditos

En footer y login, con año dinámico:

```
© [AÑO] KronoSchool. Todos los derechos reservados.
Desarrollado por Irving Corro.
```

## Sistema de diseño

Nombre comercial: **KronoSchool Design System**.  
Archivo técnico (sin rename masivo): `wwwroot/css/eduplaner-design-system.css`.  
Partials técnicos: `_EduplanerHead`, `_EduplanerFooter`, `eduplaner-shell.js` (identificadores internos).

## Qué no se tocó (a propósito)

- Controladores, servicios, modelos, migraciones, namespaces.
- Rol visible **QL Services** (es un rol de usuario, no la marca del producto).
- Vistas de impresión `Layout = null` de reportes PDF/Excel (formato de reporte).
- Carpeta `VisualBackup/` (respaldo histórico, no se sirve).
- Configuración de Render, variables de entorno, conexión.
- Logotipos subidos por escuelas en `wwwroot/uploads/schools/`.

## Validación

| Prueba | Resultado |
|--------|-----------|
| Búsqueda visual Eduplaner/EduPlaner/EDUPLANER en `.cshtml`/CSS/JS de la app | Solo quedan nombres de partials técnicos `_EduplanerHead` / `_EduplanerFooter` |
| `git diff` en Controllers/Services/Models/Migrations | Vacío |
| `dotnet build` | 0 errores |
| Browser Tab login | Ejecutado (ver evidencias) |
| Módulos autenticados / dark mode in-app | Bloqueado: mismas credenciales seed inválidas en BD local |
| Responsive login | Viewport del Browser Tab (card móvil/tablet); aside de escritorio en ≥992px |

## Evidencias

`Evidencias_Identidad_KronoSchool/`

## Restricción de despliegue

No merge a `main`. No deploy en Render. Producción no modificada.
