# Reporte de Pruebas y Validación — SISPRO v4.7.0

> **Fecha:** 03-12-2026  
> **Framework:** xUnit + .NET 10 (`Release`, `net10.0-windows10.0.19041.0`)  
> **Resultado Global:** **95 aprobadas / 0 fallidas / 0 omitidas** (`0` errores y `0` advertencias en `Debug` y `Release`; `0` supresiones; `0` vulnerabilidades NuGet en los 5 proyectos).

---

## 1. Resumen por Categoría

| Categoría | Archivo de Pruebas | Casos | Resultado | Cobertura Verificada |
|---|---|---:|---|---|
| **Unit Testing** | `Unit/CoreUnitTests.cs` | 23 | 23/23 OK | RUT chileno módulo 11, PBKDF2-HMAC-SHA256, migración hash VB6, jerarquía RBAC, validadores y `AssetNodeTypes`. |
| **Integration Testing** | `Integration/DatabaseIntegrationTests.cs` | 4 | 4/4 OK | Integridad de 7.284 OTs, 214 proveedores y 1.824 activos, árbol 10 niveles (bloqueo nivel 11), esquema idempotente y respaldo `BackupTo`. |
| **Sync, Concurrency & Dates** | `Integration/SyncConcurrencyAndDatesTests.cs` | 3 | 3/3 OK | Bus reactivo `SisproSyncHub`, `PRAGMA data_version`, concurrencia optimista `row_version`, rangos de fecha y orden descendente global. |
| **Functional (Portable, Logs y Hardening)** | `Functional/PortableAndDiagnosticsTests.cs` | 7 | 7/7 OK | Redacción regex `AppLogger`, escritura de bitácoras diarias, aislamiento estricto de `AppRuntimePaths`/`AppSettingsStore` en Modo Portable, bloqueo de enumeración inactiva y cambio de clave en `AuthService`, protección de `Activo`/firma en `MaintainerService`, reversión multi-BD en `SystemConfigService` y carga por lotes `GetByIds`. |
| **Functional (Exportaciones Multiformato)** | `Functional/MultiFormatExportTests.cs` | 6 | 6/6 OK | Excel/PDF/Word/CSV válidos con selección dinámica de columnas, ajuste completo multilínea sin recortes, prevención de suma duplicada en `ValorNeto`, OTs internas, seguridad de fórmulas CSV, `<w:tblGrid>` DOCX y paginación PDF multipágina. |
| **Functional (Importación Access `.mdb`)** | `Functional/MdbImportTests.cs` | 8 | 8/8 OK | Análisis comparativo, actualización incremental, sobrescritura de vacíos, reescritura completa (`RewriteAllFromMdb`), limpieza segura (`CleanOperationalDatabase`), RBAC y validación UI STA. |
| **Functional (Navegación, Config, Valor Neto, Estados y CRUD)** | `Functional/NavigationConfigNetValueAndCrudTests.cs` | 7 | 7/7 OK | Visibilidad `MostrarValorNeto`, los 6 estados de OT (ingreso, edición y clic derecho masivo), CRUD completo Externa/Interna, `SystemConfigService`, módulos eliminados y barra superior simplificada. |
| **Functional (OT/Seguridad)** | `Functional/EndToEndWorkflowTests.cs` | 2 | 2/2 OK | Flujo E2E OT → Excel; bloqueo fuerza bruta, prevención SQLi y protección último Administrador. |
| **Functional (Solicitantes y Firmas)** | `Functional/RequestersSignaturesAndApproversTests.cs` | 2 | 2/2 OK | Alta `Solicitante OT` + firma PDF rasterizada (`Windows.Data.Pdf`), CRUD `RequesterManagerControl` y exportaciones. |
| **Functional (Masivos y Dependencias)** | `Functional/BulkOperationsAndExtendedWorkOrderTests.cs` | 3 | 3/3 OK | Exportación masiva sin duplicar ítems, persistencia extendida y dependencias de mantenedores. |
| **Functional (Usuarios)** | `Functional/UserManagementModuleTests.cs` | 5 | 5/5 OK | Aprovisionamiento `barriagada`, CRUD completo, eliminación lógica y auditoría segura. |
| **Functional (Grupos y Lotes)** | `Functional/GroupsAndBatchOperationsTests.cs` | 3 | 3/3 OK | Semilla de 5 grupos, CRUD, dependencias, movimientos e historial. |
| **Functional (Árbol de Activos)** | `Functional/AssetTreeAdministrationTests.cs` | 5 | 5/5 OK | CRUD Administrador, niveles, ciclos/>10, desactivación en cascada y exportación 4 formatos. |
| **Functional (Perfiles y Firmantes)** | `Functional/ProfilesSignersAndUiFeaturesTests.cs` | 3 | 3/3 OK | CRUD Perfiles de Usuarios, catálogo unificado de firmantes (`Solicitantes`+`Usuarios`+`Mant_Personal`) y UI STA. |
| **UI STA (Menús, Auditoría, Capturas y Sorting)** | `UI/*.cs` | 9 | 9/9 OK | `WinFormsUiAuditTests` (`4`, incl. `AboutDialog` v4.7.0 y bloqueo pre-login en `SettingsDialog`), `GridSortingAndPaginationTests` (`3`), `ContextMenuHelperTests` (`1`) y `ScreenshotCaptureTests` (`1`, 19 capturas actualizadas). |
| **Regression & Stress** | `Regression/LegacyBugRegressionTests.cs`, `Stress/PerformanceStressTests.cs` | 5 | 5/5 OK | Regresiones históricas VB6, búsqueda de `7.803` ítems en `7.284` OTs (< 2,5 s), 16 lecturas concurrentes y exportación de 1.500 filas. |
| **TOTAL** | — | **95** | **100 % OK** | **0 errores, 0 advertencias, 0 fallidas, 0 omitidas.** |

---

## 2. QA Limpio de Instalador Inno Setup `7.1.1` y Edición Portable (`v4.7.0`)

- **Auditoría Binaria PE (`Build-Release.ps1`)**: `SISPRO.exe` (`12` imports), `e_sqlite3.dll` (`1` import), `coreclr.dll` (`14` imports), `hostfxr.dll` (`10` imports) y `hostpolicy.dll` (`11` imports) verificado **100 % libres de dependencias nativas externas**.
- **QA 1 — Inno Setup `7.1.1` (`SISPRO_Setup_v4.7.0_win-x64.exe` en `C:\temp\SISPRO_QA_v470`)**:
  - Instalación silenciosa `/VERYSILENT`: `ExitCode = 0`; presentes `SISPRO.exe` + `Data\sispro.db`; `0` archivos `portable.mode`, `*.pdb` o `*.xml`.
  - Actualización encima: `Data\sispro.db` preservada bit a bit (`SHA-256: f4123e08623eb1dda8daae53073c26d764a525c577b5774a74268c4d47809654`).
  - Desinstalación silenciosa (`unins000.exe`): `ExitCode = 0`, ejecutables removidos y `Data\sispro.db` preservada intacta.
- **QA 2 — Edición Portable (`SISPRO_Portable_v4.7.0_win-x64.zip` en entorno limpio)**:
  - Ejecución de `SISPRO.exe` con `DOTNET_ROOT=""`, `PATH` mínimo de Windows y `%LOCALAPPDATA%` trampa aislado: arranque correcto, bitácora creada en `Portable\Logs\sispro_*.log` con modo `Portable (autocontenido en carpeta local)` y **0 archivos escritos en `%LOCALAPPDATA%` trampa**.
