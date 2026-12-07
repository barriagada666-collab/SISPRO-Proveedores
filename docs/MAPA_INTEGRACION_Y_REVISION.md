# Mapa de Integración y Revisión Integral — SISPRO v4.7.0

> Auditoría arquitectónica, de seguridad, rendimiento SQLite, exportadores multiformato, UX/UI WinForms, empaquetado Zero Dependencias y pipelines CI/CD.

---

## 1. Arquitectura de Capas y Dependencias Reales

```mermaid
flowchart TD
    Program["Sispro.UI / Program.cs (Arranque STA + AppRuntimePaths + Error Handling)"]
    UI["Sispro.UI (Forms / Dialogs / Controls / Theme + AppErrorHandler)"]
    SRV["Sispro.Services (Servicios RBAC · SystemConfig · MDB · SyncHub · Exporters · AppRuntimePaths)"]
    DATA["Sispro.Data (SqliteConnectionFactory · SchemaInitializer · 9 Repositorios SQLite WAL)"]
    CORE["Sispro.Core (Entidades · DTOs · Enums · PBKDF2 · Validadores · AppLogger · AppMetadata)"]
    DB[("sispro.db (SQLite 3 WAL + Índices)")]
    LOG[("Logs/sispro_YYYY-MM-DD.log (14 días, redactado)")]
    PORT["portable.mode / %LocalAppData%"]

    Program --> UI
    Program --> SRV
    Program --> CORE
    UI --> SRV
    UI --> CORE
    SRV --> DATA
    SRV --> CORE
    DATA --> CORE
    DATA --> DB
    SRV --> PORT
    CORE --> LOG
```

### Reglas de Dependencia Verificadas (`SISPRO.sln`)
- `Sispro.Core`: sin dependencias hacia capas superiores ni paquetes externos vulnerables.
- `Sispro.Data`: referencia únicamente a `Sispro.Core` + `Microsoft.Data.Sqlite 10.0.15` (`SQLitePCLRaw.lib.e_sqlite3 2.1.14`).
- `Sispro.Services`: referencia a `Sispro.Core` y `Sispro.Data` + `ClosedXML 0.105.1`, `DocumentFormat.OpenXml 3.1.1`, `System.Drawing.Common`.
- `Sispro.UI`: referencia a `Sispro.Core` y `Sispro.Services` (acceso directo mínimo y controlado vía `SisproApplicationContext`, sin lógica SQL directa en formularios).
- `Sispro.Tests`: referencia a los 4 proyectos productivos, verificando unidad, integración, funcionalidad, UI STA, regresión y estrés (`95/95`).

---

## 2. Revisión Módulo por Módulo (Ciclo v4.7.0)

| Módulo / Área | Archivos Clave Revisados | Hallazgos Resueltos en v4.7.0 | Estado |
|---|---|---|---|
| **Diagnóstico y Logs** | `AppLogger.cs`, `AppErrorHandler.cs`, `Program.cs` | Incorporado registrador diario con rotación automática (14 días), redacción regex (`PBKDF2$`, `LEGACY_VB6$`, claves, `ghp_`, `Bearer`) y manejador centralizado de errores (`Handle`, `HandleSilent`, `HandleCritical`), eliminando `Thread.Sleep(250)`. | **OK** |
| **Modo Portable e Instalado** | `AppRuntimePaths.cs`, `ServiceContext.cs`, `AboutDialog.cs`, `SystemSettingsControl.cs` | Separación estricta de rutas por archivo marcador `portable.mode` / `--portable` / `SISPRO_PORTABLE=1`: `Data\`, `Logs\` y `Temp\` se mantienen 100 % dentro de la carpeta portable sin tocar `%LocalAppData%`. | **OK** |
| **Seguridad y RBAC** | `AuthService.cs`, `MaintainerService.cs`, `SettingsDialog.cs`, `SystemConfigService.cs`, `UserManagementService.cs`, `GroupManagementService.cs`, `MainForm.cs` | Mitigada enumeración de cuentas inactivas en login; bloqueo de cambio de clave en cuenta inactiva; bloqueo estricto pre-login en `SettingsDialog`; preservación de `Activo` y firmas existentes en ediciones por no administradores; reversión de configuración temporal validada contra snapshot original de BD; `RefreshDashboard` gobernado por `WorkOrderService.Search`. | **OK** |
| **Persistencia y Rendimiento SQLite** | `SqliteConnectionFactory.cs`, `SchemaInitializer.cs`, `RepositoryHelpers.cs`, `WorkOrderRepository.cs`, `AuditRepository.cs`, `ProviderRepository.cs`, `RequesterRepository.cs`, `AssetTreeRepository.cs`, `UserRepository.cs`, `GroupRepository.cs` | Eliminado N+1 en `GetByIds` mediante carga por lotes en bloques de 400 IDs (`ChunkIds`); nuevos índices `IX_OT_Estado_FechaDesc` y `IX_AuditLog_Modulo_FechaDesc`; consultas case-insensitive indexadas vía `COLLATE NOCASE`; `BackupTo` con `SqliteConnectionStringBuilder`; reutilización de conexión en analítica; limpieza de columna obsoleta `tab_0_3_impresion_ot` en siembra. | **OK** |
| **Importación Access (`.mdb`)** | `Jet32MdbTableReader.cs`, `MdbImportService.cs`, `MdbImportDialog.cs`, `Migrate-MdbToSqlite.ps1` | Rutas relativas dinámicas y `OleDbConnectionStringBuilder`; lectura asíncrona previa a `WaitForExit` para evitar interbloqueos en tuberías PowerShell x86; prioridad de parseo de fechas `yyyy-MM-dd`/`dd-MM-yyyy` antes que `MM/dd/yyyy`; bloqueo completo de controles durante importación. | **OK** |
| **Exportadores e Impresión** | `ExportSanitizer.cs`, `DocumentExportService.cs`, `ExcelExportService.cs`, `PdfExportService.cs`, `WordExportService.cs`, `CsvExportService.cs`, `PrintService.cs` | Neutralización de fórmulas CSV (`=`, `+`, `-`, `@`); títulos dinámicos para OT Interna vs Externa (`GetWorkOrderDocumentTitle`); corrección de doble suma en `ValorNeto` por ítem en búsquedas (`SumInFooter: !isSearchList`); cabecera binaria PDF estándar; fuentes/anchos optimizados y escalado de montos altos en PDF; `<w:tblGrid>` explícito en todas las tablas DOCX; alturas dinámicas en Excel (`CountWrappedLines`) con centrado de firma única. | **OK** |
| **Interfaz WinForms y UX** | `WorkOrdersForm.cs`, `MaintainerDependenciesDialog.cs`, `UserProfileManagerControl.cs`, `SignatureManagerControl.cs`, `AdminResetPasswordDialog.cs`, `GroupEditorDialog.cs`, `ModernChartPanel.cs`, `AssetTreePanel.cs`, `MyPasswordControl.cs`, `IconCatalog.cs` | Limpieza de enumeraciones sin uso y campos muertos; reseteo de catálogo histórico de firmantes en `ClearEntryForm`; formato `es-CL` y fuentes cacheadas en gráficas; soporte `Enter` en `MyPasswordControl`; `WrapContents` y `AutoSize` en barras de botones; estado legible (`ToDisplayName()`) y tooltips en `MaintainerDependenciesDialog`; `AcceptButton`/`CancelButton` en `AssetNodePickerDialog`; paridad de conteo visible en `AssetTreePanel`. | **OK** |
| **Instalador, Portable y CI/CD** | `Setup_SISPRO.iss`, `Build-Release.ps1`, `wizard_banner.bmp`, `wizard_small.bmp`, `release.yml`, `ci.yml`, `Initialize-AdminUser.ps1` | Instalador Inno Setup `7.1.1` con ruta predeterminada `C:\temp\` y validación previa de creación y escritura en `[Code]`; exclusión de `portable.mode` y `*.pdb`/`*.xml`; nueva edición Portable ZIP; verificación automatizada de dependencias nativas PE; publicación conjunta de Instalador, ZIP Portable y `checksums_sha256.txt`; aprovisionamiento con hash vía variable de entorno efímera. | **OK** |

---

## 3. Limpieza de Activos Huérfanos y Trazabilidad Completa

- Eliminados definitivamente mediante `git rm`: `src/Sispro.UI/Assets/logo_cambiaso_badge.png` y `src/Sispro.UI/Assets/sispro_mark.svg` (ambos sin referencias en solución ni instalador).
- Código muerto eliminado: `PagedResult<T>`, `AppSettings.LegacyAccessTreePath`, `PdfExportService.DrawInfoCard`, `AppIcon.Invoice`, `AppIcon.HardHat`, barra `_exportProgress` no visible en `WorkOrdersForm`, y `Thread.Sleep(250)` en `Program.cs`.
- Matriz completa de trazabilidad de los **188 registros** (activos, nuevos, corregidos y eliminados): [MATRIZ_TRAZABILIDAD_ARCHIVOS.md](MATRIZ_TRAZABILIDAD_ARCHIVOS.md) / [MATRIZ_TRAZABILIDAD_ARCHIVOS.csv](MATRIZ_TRAZABILIDAD_ARCHIVOS.csv).
