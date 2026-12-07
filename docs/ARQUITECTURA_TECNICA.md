# Arquitectura Técnica — SISPRO v4.7.0 (.NET 10)

## 1. Visión General

**SISPRO** (Sistema Corporativo de Gestión de Proveedores, Órdenes de Trabajo Externas e Internas, Solicitantes y Control de Activos — Cambiaso Hnos S.A.C.) está construido en **C# 14 sobre .NET 10 (`net10.0` / `net10.0-windows10.0.19041.0`)** bajo una arquitectura limpia en capas con separación estricta de responsabilidades, tipado estricto (`Nullable=enable`, `TreatWarningsAsErrors=true`, `WarningLevel=9999`, `AnalysisLevel=latest-recommended`, `0` supresiones) y cero vulnerabilidades NuGet. Opera sobre **SQLite 3** en modo WAL (`data/sispro.db`), preservando el histórico operativo (`7.284` OTs, `7.803` ítems de detalle, `214` proveedores, `1.824` nodos de activos, `11` solicitantes históricos y `134` registros de `Mant_Personal`).

En `v4.7.0` se incorporan resolución centralizada de ejecución **Instalada vs Portable Zero Dependencias** (`AppRuntimePaths`), registrador diario estructurado con rotación y redacción de credenciales (`AppLogger`), manejador centralizado de excepciones UI (`AppErrorHandler`), carga por lotes SQLite para eliminar N+1, nuevos índices de búsqueda/auditoría, endurecimiento RBAC de punta a punta y unificación de reglas en los 4 exportadores.

```mermaid
flowchart TD
    UI["Sispro.UI (WinForms .NET 10 · PerMonitorV2 · AppErrorHandler)"]
    SRV["Sispro.Services (Lógica de Negocio · AppRuntimePaths · MDB Jet32 · Exportadores)"]
    DATA["Sispro.Data (Repositorios SQLite · Parametrizado · Batching · WAL)"]
    CORE["Sispro.Core (Entidades · DTOs · RBAC · PBKDF2 · Validadores · AppLogger)"]
    DB[("sispro.db (SQLite 3 · ACID + FK)")]
    MDB[("Archivo Access (.mdb) vía SysWOW64 Jet 4.0")]
    LOGS[("Logs/sispro_YYYY-MM-DD.log")]

    UI --> SRV
    UI --> CORE
    SRV --> DATA
    SRV --> CORE
    SRV -.-> MDB
    DATA --> CORE
    DATA --> DB
    CORE --> LOGS
```

---

## 2. Estructura de Proyectos (`SISPRO.sln`)

| Proyecto | Target | Responsabilidad Principal |
|---|---|---|
| `src/Sispro.Core` | `net10.0` | Entidades de dominio (`UserProfile`, `AssetNode`, `AssetNodeTypes`, `UserGroup`, `Requester`, `WorkOrder`), enumeraciones (`SignatureOption` `[Flags]`, `WorkOrderStatus`, `UserRoleLevel`, `DataChangeKind`), `AppLogger` (rotación 14 días y redacción), `AppMetadata`, DTOs (`MdbImportDtos`, `SignaturePersonOption`, `CoreDtos`, `ExportDtos`), interfaces, seguridad (`PasswordSecurity`, `PermissionPresets`) y validadores (`RutValidator`, `DomainValidator`). |
| `src/Sispro.Data` | `net10.0` | Fábrica de conexiones SQLite (`SqliteConnectionFactory` con `SqliteConnectionStringBuilder` y `BackupTo`), inicializador de esquema e índices idempotentes (`SchemaInitializer`), aprovisionador inicial (`InitialAdminProvisioner`) y 9 repositorios parametrizados (`WorkOrderRepository` con batching por lotes de 400 IDs, `AuditRepository`, `ProviderRepository`, `RequesterRepository`, `AssetTreeRepository`, `UserRepository`, `UserProfileRepository`, `GroupRepository`, `SystemConfigRepository`, `RepositoryHelpers`). |
| `src/Sispro.Services` | `net10.0-windows10.0.19041.0` | `AppRuntimePaths` (Modo Portable vs Instalado), `ServiceContext`, `SystemConfigService`, servicios transaccionales RBAC (`AuthService`, `MdbImportService`, `Jet32MdbTableReader`, `UserProfileService`, `WorkOrderService`, `MaintainerService`, `AssetTreeService`, `UserManagementService`, `GroupManagementService`), `SignatureFileService` (`Windows.Data.Pdf`), `WorkOrderSignatureLayout`, `SisproSyncHub`, `ExportSanitizer`, exportadores multiformato (`ExcelExportService`, `PdfExportService`, `WordExportService`, `CsvExportService`) e impresión (`PrintService`). |
| `src/Sispro.UI` | `net10.0-windows10.0.19041.0` | Interfaz WinForms corporativa (`Program`, `AppErrorHandler`, `CambiasoTheme`, `IconCatalog`, `ModernChartPanel`, `MdbImportDialog`, `AuditLogDialog`, `SettingsDialog`, `AboutDialog`, `WorkOrderDetailDialog`, `ContextMenuHelper`, `GridCheckboxSelectionController<T>`, `GridExportColumnHeaderController`, `SortableBindingList<T>`, `GridPagerBar`, `ExportUiHelper`, `UserProfileManagerControl`, `SignatureManagerControl`, `RequesterManagerControl`, `MaintainerDependenciesDialog`, `AssetTreePanel`, `AssetTreeEditorView`, `SystemSettingsControl`, `MyPasswordControl`, `UsersForm`, `WorkOrdersForm`, `MaintainersForm`, `MainForm`, `SplashForm`). |
| `tests/Sispro.Tests` | `net10.0-windows10.0.19041.0` | Suite `xUnit` completa (**95 pruebas**): Unit (`23`), Integration (`7`), Functional (`51`, incl. `PortableAndDiagnosticsTests`, `MultiFormatExportTests`, `MdbImportTests`, etc.), UI STA (`9`), Regression (`3`) y Stress (`2`). |

---

## 3. Subsistema de Importación Access (`.mdb`) en Aplicaciones x64

Dado que `SISPRO.exe` compila en arquitectura nativa `win-x64` y el motor `Microsoft.Jet.OLEDB.4.0` es exclusivamente de 32 bits en Windows:

1. `Jet32MdbTableReader` implementa `IMdbTableReader` invocando `C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe` con `-NoProfile -NonInteractive -EncodedCommand` y variables de entorno (`SISPRO_MDB_PATH`, `SISPRO_OUT_DIR`), empleando `OleDbConnectionStringBuilder` y lectura asíncrona de flujos estándar previa a `WaitForExit` para evitar interbloqueos.
2. Extrae limpiamente las tablas (`Proveedores` obligatoria; `Solicitante`, `OT_PROV`, `Detalle_ot` opcionales) hacia archivos temporales bajo `AppRuntimePaths.TempDirectory` eliminados en bloque `finally`.
3. `MdbImportService` permite análisis comparativo previo (`AnalyzeMdb`), actualización incremental (`ApplyImport`), reescritura atómica (`RewriteAllFromMdb`) y limpieza controlada de tablas operativas (`CleanOperationalDatabase`), respaldando la base en caliente antes de aplicar cambios.

---

## 4. Modelo de Datos Relacional (`sispro.db`)

Motor: **SQLite 3** (`PRAGMA foreign_keys = ON`, `PRAGMA journal_mode = WAL`, `busy_timeout = 5000ms`, `temp_store = MEMORY`, `cache_size = -16000`).

```mermaid
erDiagram
    Niveles ||--o{ Usuarios : "define perfil"
    Usuarios ||--|| Permisos : "posee permisos"
    Proveedores ||--o{ OrdenesTrabajo : "recibe"
    Solicitantes ||--o{ OrdenesTrabajo : "solicita"
    Activos ||--o{ Activos : "jerarquía 10 niveles"
    OrdenesTrabajo ||--|{ DetalleOT : "contiene"
    OrdenesTrabajo ||--o{ VistoBueno : "registra VB"
    Grupos ||--o{ Usuarios : "agrupa"
    Grupos ||--o{ MovimientosGrupo : "traza historial"
```

### Índices Principales
- `IX_Activos_Parent(parent_id, activo, descripcion)` — expansión rápida de subniveles.
- `IX_OT_Fecha(fecha_ot)`, `IX_OT_Numero(n_ot)`, `IX_OT_Prov(id_prov)`, `IX_OT_Sol(id_sol)`, `IX_OT_Arbol(id_n2, id_n3, id_n4, id_n5)` y `IX_OT_Estado_FechaDesc(estado, fecha_ot DESC, id_ot DESC)`.
- `IX_DetalleOT_IdOt(id_ot)`, `IX_AuditLog_Fecha(fecha_utc DESC)` y `IX_AuditLog_Modulo_FechaDesc(modulo, fecha_utc DESC)`.

---

## 5. Seguridad, RBAC, Modo Portable y Diagnóstico

- **Autenticación:** `PBKDF2-HMAC-SHA256` (100.000 iteraciones, salt 16 bytes, `FixedTimeEquals`), bloqueo temporal (30 s tras 5 intentos fallidos), cambio obligatorio en primer ingreso y defensa contra enumeración de cuentas inactivas.
- **Autorización en doble capa:** Validación en UI y revalidación directa en servicios (`AuthService.EnsureAdministrator` / `EnsurePermission`), protección de `SettingsDialog` sin sesión de Administrador y preservación de campos sensibles (`Activo`, firmas existentes) frente a usuarios no administradores.
- **Aislamiento Portable (`AppRuntimePaths`):** Al existir el archivo marcador `portable.mode` junto a `SISPRO.exe` (o `--portable` / `SISPRO_PORTABLE=1`), datos (`Data\`), configuración (`Data\settings.json`), bitácoras (`Logs\`) y temporales (`Temp\`) permanecen contenidos íntegramente en la carpeta portable.
- **Consultas SQL parametrizadas y memoria GDI+:** 100 % de los valores de usuario se pasan como parámetros SQLite (`$p`); fuentes estáticas cacheadas en `CambiasoTheme` y `ModernChartPanel`; íconos Lucide aislados por hilo STA en `IconCatalog`; `Dispose` verificado de recursos GDI+ y suscripciones `SisproSyncHub`.
