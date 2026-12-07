# Informe de Entrega — SISPRO v4.7.0 (.NET 10)

**Fecha:** 03-12-2026  
**Organización:** Cambiaso Hnos S.A.C. — Departamento Mantención (Placilla, Valparaíso)  
**Plataforma:** `.NET 10` (`C# 14` WinForms `net10.0-windows10.0.19041.0`) · SQLite 3 (WAL) · Inno Setup `7.1.1`  

---

## Novedades Principales en v4.7.0

### 1. Empaquetado Zero Dependencias e Instalación Autónoma (`C:\temp\` + Edición Portable)
- **Edición Portable autocontenida (`SISPRO_Portable_v4.7.0_win-x64.zip`)**:
  - Nueva detección automática de modo portable (`AppRuntimePaths`) mediante archivo marcador `portable.mode`, argumento `--portable` o variable `SISPRO_PORTABLE=1`.
  - Mantiene íntegramente `Data\sispro.db`, `Data\settings.json`, `Logs\` y `Temp\` dentro de la carpeta portable, sin requerir privilegios administrativos ni escribir en `%LocalAppData%\Cambiaso\SISPRO`.
- **Instalador Inno Setup `7.1.1` (`SISPRO_Setup_v4.7.0_win-x64.exe`)**:
  - Ruta predeterminada actualizada a **`C:\temp\`** con validación automática de creación de directorio y permisos reales de escritura en `[Code]` antes de iniciar la copia de archivos.
  - Excluye símbolos `.pdb`, `.xml` y marcador `portable.mode`, actualizando binarios sin sobrescribir `Data\sispro.db` (`onlyifdoesntexist uninsneveruninstall`).
  - Gráficos corporativos renovados (`wizard_banner.bmp`, `wizard_small.bmp`), textos de licencia/bienvenida simplificados y guía dedicada `LEEME_PORTABLE.txt`.
- **Auditoría Binaria PE**:
  - Verificación automática en `scripts\Build-Release.ps1` de que `SISPRO.exe`, `e_sqlite3.dll`, `coreclr.dll`, `hostfxr.dll` y `hostpolicy.dll` importan exclusivamente DLLs del sistema operativo Windows y API sets nativos.

### 2. Diagnóstico Estructurado, Seguridad RBAC y Rendimiento SQLite
- **Registrador diario y captura global de errores (`AppLogger`, `AppErrorHandler`, `Program`)**:
  - Logs diarios `Logs\sispro_YYYY-MM-DD.log` con rotación automática a 14 días y redacción automática de hashes (`PBKDF2$`, `LEGACY_VB6$`), claves, tokens `ghp_` y encabezados `Bearer`.
  - Diálogo `Acerca de` (`AboutDialog`) y vista `Configuración` ahora informan modo de ejecución activo, ruta de base de datos y carpeta de logs con tooltip completo.
- **Hardening RBAC y anti-enumeración (`AuthService`, `MaintainerService`, `SettingsDialog`, `SystemConfigService`, `MainForm`)**:
  - Verificación de contraseña previa a la comprobación de cuenta inactiva en login; bloqueo de cambio de clave en usuarios inactivos; bloqueo de acciones privilegiadas en `SettingsDialog` sin sesión de Administrador; preservación de `Activo` y firmas existentes en ediciones por no administradores; reversión de configuración temporal validada contra snapshot original de base de datos.
- **Optimización SQLite WAL y eliminación N+1 (`WorkOrderRepository`, `SchemaInitializer`, `AuditRepository`)**:
  - Carga por lotes en bloques de 400 IDs en `GetByIds`, nuevos índices `IX_OT_Estado_FechaDesc` y `IX_AuditLog_Modulo_FechaDesc`, comparaciones `COLLATE NOCASE` indexables y unificación de `SqliteConnectionStringBuilder` en respaldos.

### 3. Correcciones Transversales en Exportadores (Excel, PDF, Word, CSV) y UX WinForms
- **Integridad de exportación (`ExportSanitizer`, `DocumentExportService`, `ExcelExportService`, `PdfExportService`, `WordExportService`, `CsvExportService`)**:
  - Prevención de doble suma económica (`ValorNeto`) en reportes de búsqueda multilínea sin perder suma de totales en exportaciones de OTs únicas seleccionadas.
  - Títulos dinámicos **`ORDEN DE TRABAJO INTERNA`** vs **`ORDEN DE TRABAJO EXTERNA`** en PDF, Excel, Word e impresión.
  - Neutralización automática de fórmulas CSV peligrosas (`=`, `+`, `-`, `@`), `<w:tblGrid>` completo en tablas DOCX, escalado de montos altos y cabecera binaria estándar en PDF, y alturas multilínea calibradas en Excel.
- **Pulido UI/UX y trazabilidad total**:
  - Eliminación de activos gráficos huérfanos y código muerto; paridad de conteo en `AssetTreePanel`; formato `es-CL` y fuentes cacheadas en `ModernChartPanel`; soporte de tecla `Enter` en `MyPasswordControl`; reseteo de catálogo histórico de firmantes en `ClearEntryForm`; matriz completa de trazabilidad de archivos y mapa de integración técnica.

---

## Verificación de Calidad

- **Compilación `Debug` y `Release` (`--no-incremental`)**: **`0` errores, `0` advertencias** (`TreatWarningsAsErrors=true`, `WarningLevel=9999`, `AnalysisLevel=latest-recommended`, `0` supresiones).
- **Seguridad NuGet**: `0` paquetes vulnerables en los 5 proyectos (incluyendo dependencias transitivas).
- **Suite Automatizada (`Release`)**: **`95 / 95` pruebas `xUnit` aprobadas** (`0` fallidas, `0` omitidas).
- **Validación Limpia de Distribuciones**:
  - Instalador `SISPRO_Setup_v4.7.0_win-x64.exe` (`57.989.626` bytes): instalación silenciosa en `C:\temp\SISPRO_QA_v470`, actualización preservando `Data\sispro.db` bit a bit (`SHA-256: f4123e08623eb1dda8daae53073c26d764a525c577b5774a74268c4d47809654`) y desinstalación limpia.
  - Portable `SISPRO_Portable_v4.7.0_win-x64.zip` (`88.473.771` bytes): ejecución sin dependencias con `DOTNET_ROOT=""`, `PATH` mínimo de Windows y carpeta trampa `%LocalAppData%`, verificando logs locales dentro del directorio portable y **0 archivos** fuera de él.
- **Checksums `SHA-256` (compilación local determinista de código)**:
  - `SISPRO_Setup_v4.7.0_win-x64.exe`: `3efc2287d9b9c6c2a10c3aaf7993967e7f687cdd65e88f940a9f88a38e630404`
  - `SISPRO_Portable_v4.7.0_win-x64.zip`: `4ea916ed28eda3efa2004a298b7f25f181e502455f4eaecaa5f6eeb0ef05c18d`
