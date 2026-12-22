# Changelog — SISPRO

Todos los cambios relevantes del proyecto **SISPRO (Sistema de Gestión de Proveedores y Órdenes de Trabajo — Cambiaso Hnos S.A.C.)** se documentan en este archivo siguiendo el estándar [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y [Semantic Versioning](https://semver.org/).

## [4.8.0] — 2026-12-22

### Agregado y Optimizado
- **CRUD Directo en Microsoft Access (`.mdb` / `.accdb`) para Proveedores (`SisproAccessWorker`, `Jet32AccessProviderGateway`, `AccessProviderService`, `AccessProvidersControl`)**:
  - Nuevo puente residente nativo de 32 bits (`Sispro.AccessWorker.exe`, `31.744` bytes, compilado en `/platform:x86` sobre `.NET Framework v4.0.30319` integrado en Windows 10/11 — Zero Dependencias) comunicado por tuberías UTF-8 JSON con `OleDbParameter` posicionales, reintentos ante bloqueos transitorios `.ldb`, `OLE DB Services=-4` (liberación inmediata de handles) y soporte `Jet.OLEDB.4.0` + `ACE.OLEDB.12.0`/`16.0`.
  - **Modo dual integrado en `Mantenedores → Proveedores`**: selector rápido entre **SQLite SISPRO (`sispro.db`)** y **Access Directo (`.mdb`)** conservando intacta la estructura de 7 pestañas, con sincronización dual opcional automática hacia `sispro.db`, propagación en vivo vía `SisproSyncHub` y respaldo automático previo de `.mdb` en acciones sensibles/destructivas.
  - **Validación estricta del esquema real Access**: longitudes máximas `nom_prov` (`50`), `dir_prov` (`100`), `fono_prov` (`50`), `fax_prov` (`50`) y `mail_prov` (`50`), asignación atómica de `id_prov = MAX(id_prov) + 1`, detección de conflictos de concurrencia por clave primaria compuesta `(id_prov, nom_prov)`, tolerancia controlada para correos heredados no estándar y bloqueo estricto de eliminación si existen OTs asociadas en `OT_PROV`.
- **Auditoría de Integridad, OTs Directas y Saneamiento Guiado (`AccessHealthSanitizeDialog`, `AccessProviderWorkOrdersDialog`)**:
  - Nuevo diálogo **Ver OTs / Reasignar** para consultar órdenes de trabajo directamente desde `OT_PROV`, `Solicitante` y `Detalle_ot` con reasignación transaccional entre proveedores Access previo respaldo.
  - Nuevo diálogo **Auditar / Sanear .mdb** con detección de proveedores duplicados (`BATERIAS TUBULAR S.A` `id=140` vs `191`), filas corruptas (`id_ot=0, id_prov=0, n_ot=0`), correos heredados no estándar (`19` registros en `OT_PROV.mdb`) y limpieza transaccional respaldada.
  - Nueva configuración persistente `AccessDatabasePath` y `SyncAccessChangesToSqlite` en `AppSettings`, `ConfiguracionSistema` y `SystemSettingsControl`.
- **Optimización de Rendimiento Medida**:
  - Lectura completa de 214 proveedores con conteo vivo `GROUP BY` sobre 7.285 filas de `OT_PROV`: reducida de `2.878,6 ms` (PowerShell CSV legado) a `477,0 ms` en frío (**6,0×**) y **`63,0 ms`** promedio en caliente (**45,7×** más rápido).
  - Lectura completa de importación (`Jet32MdbTableReader.ReadSnapshot` — 4 tablas / `15.310` filas): optimizada sobre la misma tubería JSON en memoria sin PowerShell ni archivos CSV temporales, bajando de `2.878,6 ms` a `407,2 ms` en caliente (**7,1×** más rápido).
- **Empaquetado Dual Nativo x64 y x86 Zero Dependencias (`Sispro.UI.csproj`, `Setup_SISPRO.iss`, `Build-Release.ps1`, `ci.yml`, `release.yml`)**:
  - Publicación `ReadyToRun` autocontenida y auditoría binaria PE32+/PE32 para ambas arquitecturas (`win-x64` y `win-x86`) generando instaladores Inno Setup `7.1.1` en `C:\temp\` y paquetes Portables ZIP independientes.

### Verificado
- **Compilación y Seguridad**: `Debug` y `Release` (`Any CPU`, `x64` y `x86`) con `0` errores, `0` advertencias, `0` supresiones y `0` vulnerabilidades NuGet.
- **Suite Automatizada (`Release`)**: **`101 / 101` pruebas `xUnit` aprobadas** (`0` fallidas, `0` omitidas), incluyendo integración real `.mdb`, `ReadSnapshot` sin PowerShell e interfaz STA (`AccessDirectCrudTests`).
- **Instaladores y Portables `win-x64` y `win-x86` validados**: instalación silenciosa, consulta Jet 4.0 con `DOTNET_ROOT=""`, desinstalación preservando `Data\sispro.db` y paquetes portables autocontenidos.

---

## [4.7.0] — 2026-12-03

### Agregado y Mejorado
- **Modo Portable Real Zero Dependencias y Diagnóstico Estructurado (`AppRuntimePaths`, `AppLogger`, `AppErrorHandler`, `Program`, `ServiceContext`)**:
  - Detección automática de ejecución portable mediante archivo marcador `portable.mode`, argumento `--portable` o variable `SISPRO_PORTABLE=1`: aísla `Data\`, `Data\settings.json`, `Logs\` y `Temp\` estrictamente dentro de la carpeta portable sin tocar `%LocalAppData%\Cambiaso\SISPRO`.
  - Nuevo registrador diario (`Logs\sispro_YYYY-MM-DD.log`) con retención de 14 días, redacción automática de hashes (`PBKDF2$`, `LEGACY_VB6$`), claves y tokens (`ghp_`, `Bearer`), y captura centralizada de excepciones globales y UI sin `Thread.Sleep(250)`.
  - `AboutDialog` y `SystemSettingsControl` ahora exponen el modo de ejecución activo, la ruta de BD y la carpeta de bitácoras.
- **Instalador Inno Setup `7.1.1` en `C:\temp\` y Edición Portable ZIP (`Setup_SISPRO.iss`, `Build-Release.ps1`, `release.yml`)**:
  - Ruta predeterminada actualizada a `C:\temp\` con validación automática en `[Code]` de creación de carpeta y permisos de escritura antes de instalar.
  - Exclusión de `portable.mode`, `*.pdb` y `*.xml`, gráficos corporativos BMP renovados a `v4.7.0` y nueva guía `LEEME_PORTABLE.txt` (`LEEME.txt` en ZIP portable).
  - Auditoría automatizada de tabla de importaciones PE Zero-Dependencias sobre binarios `win-x64` publicados y publicación conjunta en GitHub Release de Instalador, ZIP Portable y `checksums_sha256.txt`.
- **Trazabilidad Completa y Limpieza Arquitectónica**:
  - Generadas [MATRIZ_TRAZABILIDAD_ARCHIVOS.md](docs/MATRIZ_TRAZABILIDAD_ARCHIVOS.md), [MATRIZ_TRAZABILIDAD_ARCHIVOS.csv](docs/MATRIZ_TRAZABILIDAD_ARCHIVOS.csv), [MAPA_INTEGRACION_Y_REVISION.md](docs/MAPA_INTEGRACION_Y_REVISION.md) e [INFORME_AUDITORIA_Y_VALIDACION_v4.7.0.md](INFORME_AUDITORIA_Y_VALIDACION_v4.7.0.md).
  - Eliminados archivos huérfanos (`src/Sispro.UI/Assets/logo_cambiaso_badge.png`, `src/Sispro.UI/Assets/sispro_mark.svg`) y código muerto (`PagedResult<T>`, `LegacyAccessTreePath`, `DrawInfoCard`, `AppIcon.Invoice`, `AppIcon.HardHat`, `_exportProgress`).

### Seguridad y Correcciones
- **Endurecimiento RBAC y Seguridad**:
  - Verificación de contraseña previa a comprobar `!user.Activo` en `AuthService.Login` (mitiga enumeración de cuentas inactivas) y validación de cuenta activa en `ChangeOwnPassword`.
  - Bloqueo de controles privilegiados en `SettingsDialog` sin sesión Administrador; preservación de `Activo` y firmas existentes en `MaintainerService` ante modificaciones de no administradores; reversión temporal en `SystemConfigService` validada contra snapshot original de BD; `RefreshDashboard` gobernado por `WorkOrderService.Search`.
  - Aprovisionamiento en `scripts\Initialize-AdminUser.ps1` mediante variable de entorno efímera `SISPRO_PROVISION_HASH` (sin pasar hashes por línea de comandos) y rutas relativas en `Migrate-MdbToSqlite.ps1` con `OleDbConnectionStringBuilder`.
- **Persistencia SQLite y Exportadores / UI**:
  - Eliminado N+1 en `WorkOrderRepository.GetByIds` mediante batching en bloques de 400 IDs; nuevos índices `IX_OT_Estado_FechaDesc` y `IX_AuditLog_Modulo_FechaDesc`; consultas `COLLATE NOCASE` y respaldos con `SqliteConnectionStringBuilder`.
  - Prevención de doble suma económica en listados de búsqueda (`SumInFooter: !isSearchList`), títulos `ORDEN DE TRABAJO INTERNA` / `EXTERNA` unificados, neutralización de fórmulas CSV, `<w:tblGrid>` completo en todas las tablas DOCX, escalado de montos altos y cabecera binaria PDF, cálculo `CountWrappedLines` en Excel y pulido UI/UX en `WorkOrdersForm`, `MaintainerDependenciesDialog`, `ModernChartPanel`, `AssetTreePanel`, `MyPasswordControl`, `UserProfileManagerControl`, `SignatureManagerControl`, `AdminResetPasswordDialog` y `GroupEditorDialog`.

### Verificado
- **Compilación y Seguridad**: `Debug` y `Release` (`--no-incremental`) con `0` errores, `0` advertencias, `0` supresiones y `0` vulnerabilidades NuGet en los 5 proyectos.
- **Suite Automatizada (`Release`)**: `95 / 95` pruebas `xUnit` aprobadas (`0` fallidas, `0` omitidas).
- **Artefactos `v4.7.0` Validados en Entorno Limpio**:
  - Instalador `SISPRO_Setup_v4.7.0_win-x64.exe` (`57.989.626` bytes, `SHA-256: 3efc2287d9b9c6c2a10c3aaf7993967e7f687cdd65e88f940a9f88a38e630404`): instalación silenciosa en `C:\temp\SISPRO_QA_v470`, upgrade conservando `Data\sispro.db` bit a bit y desinstalación limpia.
  - Edición Portable `SISPRO_Portable_v4.7.0_win-x64.zip` (`88.473.771` bytes, `SHA-256: 4ea916ed28eda3efa2004a298b7f25f181e502455f4eaecaa5f6eeb0ef05c18d`): ejecución offline sin `.NET Runtime` externo y aislamiento verificado con `0` archivos escritos en `%LOCALAPPDATA%`.

---

## [4.6.3] — 2026-11-25

### Agregado y Mejorado
- **Selección Dinámica de Columnas a Exportar en Búsqueda de OT (`ExportDtos`, `GridExportColumnHeaderController`, `WorkOrdersForm`, `ExportUiHelper`, `DocumentExportService`)**:
  - Incorporados checkboxes vectoriales modernos en dos zonas (`48 px`) directamente sobre los encabezados de las 10 columnas de **Búsqueda de OT** (`N° OT`, `Fecha`, `Proveedor`, `Solicitante`, `Cant.`, `Detalle`, `Obs.`, `Valor Neto`, `Estado` y `Firmas`): clic en la casilla inferior activa/desactiva el campo para exportación sin alterar el ordenamiento; clic en el título superior ordena ascendente/descendente.
  - Nuevo botón rápido **`Campos (N/10)`** en la barra de acciones con perfiles predefinidos (`Marcar todas`, `Solo campos esenciales`), alternancia individual y campos adicionales opcionales (`Tipo OT` y `Ruta de Activo`).
  - Integrado tanto en **Exportar seleccionadas** (ampliado con **Word `.docx`** junto a `.xlsx`, `.pdf` y `.csv`) como en **Exportar Lista**, respetando exactamente los campos seleccionados y conservando compatibilidad total con invocaciones previas.
- **Ajuste Automático Completo de Celdas y Textos sin Recortes al Exportar (`PdfExportService`, `ExcelExportService`, `WordExportService`)**:
  - **PDF**: reemplazado el truncamiento de 1 línea (`…`) por distribución inteligente de anchos (`ComputeSmartColumnWidths`), ajuste multilínea completo en encabezados y celdas (`WrapTextToWidth`), altura dinámica por fila y paginación multipágina exacta (`Página X de Y`).
  - **Excel (`.xlsx`)**: activado `WrapText = true` en encabezados y datos con cálculo automático de anchos y alturas de fila para visualizar detalles y observaciones completos.
  - **Word (`.docx`)**: aplicado layout de tabla fijo con porcentajes proporcionales exactos (`5000 Pct`), alineación superior y saltos multilínea preservados.

### Verificado
- **Compilación y Análisis Estático**: `Debug` y `Release` (`--no-incremental`) con `0` errores, `0` advertencias, `0` supresiones y `0` vulnerabilidades NuGet.
- **Suite Automatizada (`Release`)**: `86 / 86` pruebas `xUnit` aprobadas (`0` fallidas, `0` omitidas), incluyendo 3 nuevas pruebas funcionales y STA UI sobre selección de columnas, envoltura completa sin recortes y encabezados interactivos.
- **Instalador `SISPRO_Setup_v4.6.3_win-x64.exe` (Inno Setup `7.1.1`)**: `58.045.042` bytes (`SHA-256`: `FB77252A9A03774B965A9CA9A32C978857E26C93721248D0516C9C4DF86FFA00`), validadas instalación silenciosa (`4.6.3.0`), preservación bit a bit de `Data\sispro.db` en actualización y desinstalación limpia.

---

## [4.6.2] — 2026-11-25

### Agregado y Mejorado
- **Importación Access (`.mdb`) con Reescritura Completa y Limpieza de `sispro.db` (`MdbImportDtos`, `MdbImportService`, `MdbImportDialog`)**:
  - Nueva opción **Reescribir todo desde cero al importar (`RewriteAllFromMdb`)**: limpia atómicamente `VistoBueno`, `DetalleOT`, `OrdenesTrabajo`, `Solicitantes` y `Proveedores` dentro de una sola transacción SQLite e importa todo el contenido del `.mdb` desde cero (deduplicando proveedores y solicitantes con preservación de capitalización), con respaldo automático previo (`backups/sispro_pre_mdb_rewrite_*.db`), auditoría `REESCRIBIR_BD_DESDE_MDB` y refresco vía `SisproSyncHub`.
  - Nuevo botón **Limpiar `sispro.db`** (`CleanOperationalDatabase`, exclusivo Administrador): vacía las tablas operativas dejando la base lista para una importación limpia desde cero, conservando intactos `Usuarios`, `Permisos`, `Niveles`, `Grupos`, `Activos`, `ConfiguracionSistema` y `AuditLog`, con respaldo previo (`backups/sispro_pre_limpieza_*.db`) y auditoría `LIMPIAR_BD_OPERATIVA`.
- **Estabilización de Publicación `win-x64` e Instalador `v4.6.2` (`Sispro.UI.csproj`, `Setup_SISPRO.iss`)**:
  - Agregado `<RuntimeIdentifiers>win-x64</RuntimeIdentifiers>` en `src/Sispro.UI/Sispro.UI.csproj` para eliminar `NETSDK1047` tras restauraciones `AnyCPU` / `dotnet list --vulnerable`.
  - Actualizados textos en español, licencia corporativa, pantalla informativa y banner del instalador a `v4.6.2`, e incorporada la carpeta de evidencias sanitizadas `docs/evidencias/v4.6.2/`.

### Verificado
- **Compilación y Análisis Estático**: `Debug` y `Release` (`--no-incremental`) con `0` errores, `0` advertencias, `0` supresiones y `0` vulnerabilidades NuGet.
- **Suite Automatizada (`Release`)**: `83 / 83` pruebas `xUnit` aprobadas (`0` fallidas, `0` omitidas).
- **Instalador `SISPRO_Setup_v4.6.2_win-x64.exe` (Inno Setup `7.1.1`)**: `58.014.333` bytes (`SHA-256`: `D36400B36B971CC5599E5D8BCEB97E7A1309EB40BFBC554F1FA2EA0BC00B63DF`), validadas instalación silenciosa (`4.6.2.0`), preservación de `Data\sispro.db` en actualización y desinstalación limpia.

---

## [4.6.1] — 2026-11-25

### Agregado y Mejorado
- **Gestión Completa de 6 Estados de OT (`DomainEnums`, `WorkOrderRepository`, `WorkOrderService`, `WorkOrderStatusUi`, `WorkOrdersForm`, `MainForm`, `WorkOrderDetailDialog`)**:
  - Catálogo ampliado de estados de OT con compatibilidad histórica en SQLite: **Abierta**, **En Curso**, **Modificada**, **Terminada**, **Cerrada** y **Anulada**, con colores semánticos e íconos Lucide en todas las vistas y exportaciones.
  - **Cambio de estado por clic derecho**: submenú **`Cambiar estado`** en **Búsqueda de OT** (soporta actualización individual y masiva sobre OTs seleccionadas con checkbox) y en la tabla de **Últimas Órdenes de Trabajo** del Dashboard (incorporando columna `Estado`), protegido por RBAC (`MenuOrdenesTrabajo && IngresoOt`), auditado (`CAMBIAR_ESTADO_OT` / `CAMBIAR_ESTADO_OT_LOTE`) y sincronizado en vivo vía `SisproSyncHub`.
  - **Selector de estado al ingresar y editar OT**: nuevo campo `Estado:` (`CmbEstadoEntry`) en **Ingreso / Edición de OT** y filtro combinable por **Estado** en **Búsqueda de OT**.
  - **Instalador corporativo en español (`Setup_SISPRO.iss`, `LICENCIA_SISPRO_ES.txt`, `INFO_INSTALADOR_ES.txt`, `wizard_banner.bmp`)**: Acuerdo de Licencia en español, pantalla informativa de novedades y requisitos de `v4.6.1`, textos de bienvenida actualizados y banner `Versión 4.6.1`.

### Verificado
- **Compilación y Calidad**: `Debug` y `Release` con `0` errores y `0` advertencias.
- **Suite Automatizada (`Release`)**: `81 / 81` pruebas `xUnit` aprobadas (`WorkOrderStatus_CreateEditRightClickMenuAndBatchUpdate_SupportsAllSixStatusesWithRbacAndAudit` + regresión completa) e inspección visual de capturas actualizadas.
- **Instalador `SISPRO_Setup_v4.6.1_win-x64.exe` (Inno Setup `7.1.1`)**: `57.994.042` bytes (`SHA-256`: `0AFB5E7D908CF5B614886FAF226A57A957E34310C4BC259BF2C44FE59412D605`).

---

## [4.6.0] — 2026-11-25

### Agregado y Mejorado
- **Reorganización del Menú Principal y Centralización en Mantenedores (`MainForm`, `MaintainersForm`, `SystemSettingsControl`, `MyPasswordControl`)**:
  - Centralizados **Editor de Árbol**, **Configuración** y **Mi Clave** como pestañas dedicadas dentro de **Mantenedores** junto a `Proveedores`, `Solicitantes`, `Firmas` y `Árbol de Activos`.
  - Retirado `Editor de Árbol` como ítem independiente de la barra lateral, respetando estrictamente RBAC (`Mi Clave` disponible para todo usuario autenticado; catálogos según `MenuMantenedor` o `Administrador`; `Editor de Árbol` y `Configuración` exclusivos de `Administrador`).
- **Barra Superior Derecha Simplificada (`MainForm`, `LoginForm`, `AboutDialog`, `AppMetadata`)**:
  - Retirados `Nueva OT`, `Configuración` y `Mi Clave` de la barra superior derecha, conservando únicamente **Cambiar usuario**, **Acerca de** y **Cerrar sesión**.
  - **Cambiar usuario** (`LoginForm(ctx, isSwitchUserMode: true)` + `MainForm.SwitchActiveSession`): permite autenticar otra cuenta sin cerrar la aplicación, actualizando de inmediato permisos, vistas en caché, cabecera, barra de estado y bitácora (`CAMBIO_USUARIO`).
  - **Acerca de** (`AboutDialog` + `AppMetadata`): ventana modal informativa alimentada dinámicamente desde los metadatos de compilación centralizados en `Directory.Build.props` (`SoftwareName`, `Version`, `ReleaseDate`, `DeveloperCompany`, `Description`).
- **Eliminación de `Generar / Imprimir OT` y `Exportar / Imprimir` (`WorkOrdersForm`, `UserPermissionsDialog`, `UserProfileManagerControl`, `PermissionPresets`, `WorkOrderService`)**:
  - Retirada la pestaña `Generar / Imprimir OT`, el botón `Exportar / Imprimir OT`, las opciones equivalentes de menú contextual y los permisos asociados (`ImpresionOt = false`), manteniendo intactos los motores compartidos de exportación y Vista Previa.
- **Control de Visibilidad de Valor Neto en OT Externa (`WorkOrdersForm`, `SchemaInitializer`, `WorkOrderRepository`, exportadores PDF/Word/Excel/CSV/Impresión)**:
  - Añadido checkbox **Mostrar valor neto en OT externa** (`OrdenesTrabajo.mostrar_valor_neto`, migración idempotente no destructiva con valor por defecto `1`).
  - Oculta/muestra el campo `Valor Neto ($)` inmediatamente sin recargar, no exige ingresarlo al estar desmarcado, **conserva intacto `valor_neto` en SQLite** sin borrar datos económicos, restaura automáticamente el estado guardado al editar OTs existentes y omite la sección `VALOR NETO` en plantillas PDF, Word, Excel, CSV e impresión/Vista Previa cuando está desmarcado.
- **Configuración del Sistema con `Probar`, `Aplicar` y `Guardar` (`SystemConfigRepository`, `SystemConfigService`, `SystemSettingsControl`)**:
  - Nueva tabla centralizada `ConfiguracionSistema` en SQLite (idempotente) cargada automáticamente al iniciar la aplicación.
  - **Probar**: valida parámetros, RUT e integridad SQLite (`PRAGMA quick_check`) sin alterar configuración activa ni BD.
  - **Aplicar**: aplica cambios temporalmente en la sesión en memoria (actualizando título con indicador `[Config. Temporal]`, barra de estado y conexión activa) sin sobrescribir la BD, con botón **Revertir Temp.**.
  - **Guardar**: solicita confirmación, persiste en `ConfiguracionSistema` + `settings.json`, audita (`GUARDAR_CONFIGURACION`) y publica sincronización inmediata (`SisproSyncHub`), sobreviviendo cierres de sesión y reinicios. Restringido estrictamente a `Administrador` en UI y backend.
- **Búsqueda de OT — CRUD Completo y Tipo de Orden (`WorkOrdersForm`, `WorkOrderDetailDialog`)**:
  - **Búsqueda de OT** como pestaña principal de `Trabajos Externos` con barra CRUD completa (**Nuevo**, **Consultar**, **Editar**, **Eliminar**).
  - Soporte para crear y distinguir OTs **Externa** e **Interna** (`OrdenesTrabajo.tipo_ot`, migración idempotente no destructiva con defecto `'Externa'`).
  - **Consultar** (`WorkOrderDetailDialog`): vista detallada de solo lectura con datos generales, proveedor, solicitante, ruta de activo, ítems, observaciones, estado de visibilidad de valor neto, firmantes y acceso directo a Vista Previa.

### Verificado
- **Compilación y Calidad**: `Debug` y `Release` con `0` errores y `0` advertencias (`TreatWarningsAsErrors=true`, `WarningLevel=9999`).
- **Suite Automatizada (`Release`)**: `80 / 80` pruebas `xUnit` aprobadas (`NavigationConfigNetValueAndCrudTests` + `WinFormsUiAuditTests` ampliada + regresión completa, `10 s`) e inspección visual de todas las pantallas nuevas y modificadas (`docs/screenshots/`).
- **Instalador `SISPRO_Setup_v4.6.0_win-x64.exe` (Inno Setup `7.1.1`)**: `58.006.777` bytes (`SHA-256`: `34FDA6DE164035C25168837DFD55B63C53A442285DF36A65F6C29DF039472958`).

---

## [4.5.0] — 2026-11-24

### Agregado y Mejorado
- **Importación y Comparación desde Base de Datos Microsoft Access (`.mdb`) (`Jet32MdbTableReader`, `MdbImportService`, `MdbImportDialog`)**:
  - Nueva funcionalidad exclusiva para perfil **Administrador** accesible desde **Mantenedores → Proveedores → `Importar MDB`** y **Configuración → `Importar MDB`**, compatible con aplicaciones `win-x64` mediante lector `IMdbTableReader` / `Jet32MdbTableReader` (`SysWOW64` PowerShell 32 bits + `Microsoft.Jet.OLEDB.4.0`, sin paquetes externos vulnerables).
  - **Análisis comparativo previo sin mutación de datos (`AnalyzeMdb`)**: muestra mediante 5 tarjetas KPI y grilla comparativa con filtros exactos **cuántos datos cambiarán** entre el `.mdb` y `sispro.db` (**Proveedores en MDB vs BD actual**, **Nuevos a agregar**, **Existentes a actualizar** con columnas exactas `Dirección / Teléfono / Fax / Correo` y vista `Actual → Nuevo`, **Sin cambios**, **Solicitantes nuevos/actualizados** y **OTs nuevas detectadas con sus ítems**).
  - **Actualización transaccional segura (`ApplyImport`)**: consolida duplicados por nombre en el `.mdb`, permite seleccionar si agregar nuevos proveedores, actualizar existentes (preservando por defecto los campos no vacíos y los datos propios de SISPRO como `Contacto`, `Correo Contacto`, `Observaciones` y `Firmas Digitales`), sincronizar solicitantes/OTs nuevas y generar respaldo automático previo en `backups/sispro_pre_mdb_*.db`, registrando bitácora (`IMPORTAR_MDB`) y publicando sincronización inmediata vía `SisproSyncHub`.
- **Optimización GDI+, Auditoría y Versionado Dinámico**:
  - Centralizadas todas las fuentes KPI/Hero/Splash/Auxiliares como instancias estáticas cacheadas en `CambiasoTheme`, añadido `Dispose` explícito de `ToolTip` en `MdbImportDialog` y eliminado `async void` (`BrowseMdbFileAsync`).
  - Incorporados los módulos **`Perfiles`** e **`Importación MDB`** en el filtro de `AuditLogDialog`.
  - Versionado dinámico leído desde el ensamblado en `MainForm`, `SplashForm` y `PrintService`.
- **Gráficas y Descripciones Simplificadas del Instalador (`v4.5.0`)**:
  - Actualizado `installer/Assets/wizard_banner.bmp` (`Versión 4.5`) y simplificadas las descripciones internas genéricas en `Directory.Build.props` e `installer/Setup_SISPRO.iss`.
  - Mejorada la lectura de `FileVersion` de Inno Setup 7 en `scripts/Build-Release.ps1` y `.github/workflows/release.yml`.

### Verificado
- **Compilación y Seguridad NuGet**: `Debug` y `Release` con `0` errores y `0` advertencias; `0` vulnerabilidades en los 5 proyectos.
- **Suite Automatizada (`Release`)**: `74 / 74` pruebas `xUnit` aprobadas (`MdbImportTests` + validación contra `OT_PROV.mdb` cuando está presente + `WinFormsUiAuditTests` ampliada, `9 s`) e inspección visual de `docs/screenshots/00_splash.png` y `15_importar_mdb.png`.
- **Instalador `SISPRO_Setup_v4.5.0_win-x64.exe` (Inno Setup `7.1.1`)**: `57.968.544` bytes (`SHA-256`: `13E206BFAFA1569AD1810129502AA80D3454C3595614A9E442DB5DECDD6435DA`), validada actualización silenciosa `v4.4.0 → v4.5.0` (preservación íntegra de `Data\sispro.db` con hash `F4123E08623EB1DDA8DAAE53073C26D764A525C577B5774A74268C4D47809654`) y desinstalación limpia.

---

## [4.4.0] — 2026-11-24

### Agregado y Mejorado
- **Selector de Firmantes con CheckBox + Lista Desplegable desde Personal y Usuarios (`WorkOrdersForm`, `WorkOrderRepository`, `WorkOrderService`, `WorkOrderSignatureLayout`)**:
  - Agregados CheckBox + `ComboBox` combinables para **Jefatura**, **Técnico** y **Supervisor** tanto en `Ingreso / Edición de OT` como en `Generar / Imprimir OT`, poblados y deduplicados desde `Solicitantes` activos, `Usuarios` activos y la nómina histórica `Mant_Personal` de `sispro.db` (`GetSignaturePersonnelCatalog`).
  - Migración idempotente de `OrdenesTrabajo` agregando `firma_jefatura`, `firma_tecnico` y `firma_supervisor` (`SchemaInitializer.MigrateOrdenesTrabajoSchema`), reflejando los nombres seleccionados (y vista previa digital si corresponde) en Excel, PDF, Word, Impresión y Vista Previa.
- **Perfiles de Usuarios Dinámicos (`UserProfile`, `UserProfileRepository`, `UserProfileService`, `UserProfileManagerControl`, `UsersForm`)**:
  - Nueva pestaña **Perfiles de Usuarios** en `UsersForm` con CRUD completo para que el Administrador cree, edite, active, desactive y elimine perfiles personalizados (`id_nivel >= 5`) definiendo sus permisos por defecto y protegiendo los 4 perfiles base del sistema (`Usuario`, `Supervisor`, `Jefatura`, `Administrador`) y perfiles con usuarios asignados.
  - Combos de perfil, filtros, cambio masivo (`BatchChangeProfile`, `BatchConfirmDialog`) y visualización (`User.PerfilDisplay`) sincronizados en tiempo real mediante `SisproSyncHub`.
- **Acciones Directas de OT (`WorkOrdersForm`, `ExportUiHelper`, `MainForm`, `MaintainerDependenciesDialog`)**:
  - Botón **Guardar y Exportar** habilitado permanentemente en `Ingreso / Edición de OT` (tanto al guardar una OT nueva como al actualizar y exportar una OT cargada).
  - Nuevo botón **Vista Previa** directamente en `Ingreso / Edición de OT`.
  - Nueva acción **"Visualizar OT (Vista Previa)"** en los menús contextuales de **clic derecho** de las grillas de OT (Dashboard, Búsqueda de OT, Ingreso/Edición de OT y diálogo de dependencias `MaintainerDependenciesDialog`).
- **Limpieza de `VB Supervisor` / `VB Jefatura` en la UI y Estabilización de Espaciados WinForms**:
  - Retiradas las aprobaciones, banners, filtros y columnas `VB Supervisor` (`VBS`) y `VB Jefatura` (`VBJ`) de `MainForm`, `WorkOrdersForm`, `UsersForm`, `UserPermissionsDialog` y `DocumentExportService.BuildWorkOrdersReport` (conservando la tabla histórica `VistoBueno` en SQLite sin pérdida de datos).
  - Reorganizados espaciados y layouts (`WorkOrdersForm`, `UsersForm`, `UserProfileManagerControl`) y reemplazado `SplitContainer` por `TableLayoutPanel` en `WorkOrdersForm` para eliminar `ExternalException (GDI+)` de `RepaintSplitterRect` y evitar todo recorte de textos o botones.

### Verificado
- **Compilación y Seguridad NuGet**: `Debug` y `Release` `0` errores, `0` advertencias; `0` paquetes vulnerables en los 5 proyectos (`dotnet list SISPRO.sln package --vulnerable --include-transitive`).
- **Suite Automatizada (`Release`)**: `68 / 68` pruebas `xUnit` aprobadas (`ProfilesSignersAndUiFeaturesTests` + suite previa, `9 s`) e inspección visual directa de las 14 capturas regeneradas en `docs/screenshots/` (incluyendo `14_perfiles_usuarios.png`).
- **Instalador `SISPRO_Setup_v4.4.0_win-x64.exe` (Inno Setup `7.1.1`)**: `57.891.122` bytes (`SHA-256`: `61B43AB4934864526FA5788C67C15E93F5711D60CA3E1C713501481A10EC6FFA`), validada actualización silenciosa `v4.3.0 → v4.4.0` (preservación íntegra de `Data\sispro.db` con hash `F4123E08623EB1DDA8DAAE53073C26D764A525C577B5774A74268C4D47809654`) y desinstalación limpia; automatizado en [`.github/workflows/release.yml`](.github/workflows/release.yml) con Node 24 y Inno Setup 7.

---

## [4.3.0] — 2026-11-24

### Agregado y Mejorado
- **Búsqueda y Exportación Masiva Exclusiva de Órdenes de Trabajo (`WorkOrdersForm`, `GridCheckboxSelectionController`, `ExportUiHelper`, `DocumentExportService`)**:
  - Columna de checkboxes por fila en `Búsqueda de OT`, casilla `"Seleccionar todos (página visible)"`, contador en vivo (`OT seleccionadas: N`), botón **Exportar seleccionadas** (deshabilitado cuando no hay selección) y **Limpiar selección**.
  - Selección persistente al ordenar columnas o cambiar de página/filtros de resultado, con confirmación previa indicando la cantidad exacta de OTs a exportar.
  - Nuevo generador `DocumentExportService.BuildSelectedWorkOrdersReport` que consolida exclusivamente las OTs seleccionadas sin duplicar ítems por orden, exportable en **Excel (`.xlsx`)**, **CSV (`.csv`)** y **PDF (`.pdf`)** vía `ExportUiHelper.ShowSelectedWorkOrdersExportMenu`.
- **Observación, Valor Neto ($) CLP Destacado y Persistencia de Firmas al Pie (`SchemaInitializer`, `WorkOrderService`, `WorkOrdersForm`)**:
  - Migración idempotente de `OrdenesTrabajo` agregando `observacion` (`TEXT NOT NULL DEFAULT ''`), `valor_neto` (`REAL NOT NULL DEFAULT 0`) y `firmas_mask` (`INTEGER NOT NULL DEFAULT 7`).
  - Nuevos campos en `Ingreso / Edición de OT`: **Observación de la OT** (inmediatamente bajo *Detalle*), **Valor Neto ($)** con tipografía destacada (`15pt` Bold), formateo `$ #,##0` y validación `>= 0` (`WorkOrderService.TryParseNetValue`), además de casillas de firma (`Jefatura`, `Técnico (Sol.)`, `Supervisor`) persistidas en `firmas_mask` y reflejadas tanto en documentos individuales como en la exportación masiva.
- **Gestión Masiva y Control de Integridad en 4 Mantenedores (`MaintainersForm`, `SignatureManagerControl`, `RequesterManagerControl`, `AssetTreePanel`, `AssetTreeEditorView`)**:
  - **Proveedores**, **Solicitantes**, **Firmas** (nueva pestaña dedicada con vista previa PNG/JPG/PDF) y **Árbol de Activos** equipados con checkboxes por registro, acciones masivas (**Consultar OT**, **Reasignar Rel.**, **Activar / Desactivar**, **Eliminar**) y sincronización inmediata.
  - Restricción estricta de operaciones destructivas, reasignaciones y cambios de estado exclusivamente a **Administradores** tanto en interfaz como en capa de servicios (`AuthService.EnsureAdministrator`, `MaintainerService`, `AssetTreeService`, `WorkOrderService.DeleteManyExplicitly`).
  - Nuevo diálogo modal `MaintainerDependenciesDialog` y asistente `MaintainerBatchUiHelper`: consulta de OTs dependientes, reasignación de proveedor, solicitante, firma, activo/subnodos (con protección contra ciclos y tope de 10 niveles), desactivación conservando historial, eliminación compatible sin romper historial y eliminación explícita de OTs asociadas con doble confirmación exclusiva para Administradores.

### Verificado
- **Compilación y Seguridad NuGet**: `Debug` y `Release` `0` errores, `0` advertencias; `0` paquetes vulnerables en los 5 proyectos (`dotnet list SISPRO.sln package --vulnerable --include-transitive`).
- **Suite Automatizada (`Release`)**: `65 / 65` pruebas `xUnit` aprobadas (`BulkOperationsAndExtendedWorkOrderTests` + suite previa) e inspección visual directa de las capturas regeneradas en `docs/screenshots/`.
- **Instalador `SISPRO_Setup_v4.3.0_win-x64.exe`**: `57.859.985` bytes (`SHA-256`: `C3F54BE3B15BE9D59670EC8C0A6A632346D6D09D8B7C5E128077A104F07F403E`), validada actualización silenciosa `v4.2.1 → v4.3.0` (preservación íntegra de `Data\sispro.db` con hash `F4123E08623EB1DDA8DAAE53073C26D764A525C577B5774A74268C4D47809654`) y desinstalación limpia.

---

## [4.2.1] — 2026-11-24

### Mejorado y Rediseñado
- **Rediseño integral de exportaciones e impresión de OT (`Excel`, `PDF`, `Word`, `Impresión` / `Vista Previa` y `CSV`)**:
  - **N° OT destacado en parte superior derecha**: bloque dorado institucional Cambiaso (`OT N°` / `OT EXTERNA N°`) con tipografía grande (`19pt`–`22pt` Bold) en los 4 formatos visuales.
  - **Datos del Solicitante completos y `Activo` reubicado**: `WorkOrderRepository` hidrata `nombre_sol`, `ape_pat_sol`, `ape_mat_sol` (`WorkOrder.SolicitanteDisplayNombre`) mostrando **Nombre Apellido**, correo y teléfono en *Datos del Solicitante*, y moviendo **Activo** desde *Datos del Proveedor* hacia *Datos del Solicitante* con ajuste multi-línea sin truncamientos.
  - **Limpieza de columnas y líneas obsoletas**: eliminadas al exportar/imprimir la línea `VB Supervisor: ... | VB Jefatura: ...`, `Estado:` en cabecera y las columnas `Guía / Estado`, `Estado` / `"Registrado"` y `Valor / Ref.` de la tabla de trabajos.
  - **Selector libre de firmas al pie + firma del solicitante como `Técnico`**: convertido `SignatureOption` a `[Flags]` (`SignatureOptionExtensions`), creado compositor compartido `WorkOrderSignatureLayout` y sustituidos los presets cerrados en `WorkOrdersForm` por 3 casillas independientes (`Jefatura`, `Técnico (Solicitante)`, `Supervisor`). Permite cualquier combinación con la firma del solicitante etiquetada como **Técnico** en medio, o desmarcar todas las casillas para dejar el pie vacío sin rayas ni textos residuales.
  - **Alineación UI de `Generar / Imprimir OT`**: campos alineados en grilla fija (`CreatePrintFieldsGrid`) mostrando todos los campos del solicitante (`Solicitante`, `Nombre`, `Correo`, `Teléfono`, `Activo`) y los 3 checkboxes de firma sin recortes.

### Verificado
- **Compilación y Pruebas**: `Debug` y `Release` `0` errores, `0` advertencias; `0` vulnerabilidades NuGet; `62 / 62` pruebas `xUnit` aprobadas + inspección visual de `11_generar_imprimir_ot.png`, PDF e Impresión reales.
- **Instalador `SISPRO_Setup_v4.2.1_win-x64.exe`**: `57.722.069` bytes (`SHA-256`: `6C68EAC97006A10FEBC5CE1167A55BAA6572D86FB689286266723710B14802B5`), validada actualización silenciosa `v4.2.0 → v4.2.1`, preservación de `Data\sispro.db`, arranque vivo de `SISPRO.exe` y desinstalación limpia.

---

## [4.2.0] — 2026-11-24

### Agregado
- **Gestión integral de "Solicitado Por" y Firma Digital (`PNG`, `JPG`, `PDF`)**:
  - Subpestaña dedicada `Solicitados Por y Firmas Digitales` en **Usuarios y Solicitantes** (`UsersForm`) y pestaña compartida `Solicitantes y Firmas` en **Mantenedores** (`MaintainersForm`) mediante el control unificado `RequesterManagerControl`.
  - Adjunto y vista previa de firma digital al crear/editar un usuario marcado con `Solicitante OT` en `UsersForm`, con sincronización automática sobre la tabla `Solicitantes`.
  - Nuevo servicio `SignatureFileService` (`net10.0-windows10.0.19041.0`) para validar `PNG`/`JPG`/`PDF` (máx. 10 MB) y rasterizar automáticamente la página 1 de PDFs a miniatura PNG mediante `Windows.Data.Pdf.PdfDocument` sin dependencias NuGet vulnerables.
  - Migración idempotente de esquema en `SchemaInitializer` (`firma_bytes`, `firma_nombre`, `firma_tipo`, `firma_preview_png`) preservando todos los solicitantes históricos (`11` totales / `9` activos).
  - Nuevas opciones de exportación e impresión en `WorkOrdersForm` (`Ambas Firmas + Solicitante` y `Firma del Solicitante`) con renderizado de la firma en `.xlsx`, `.pdf`, `.docx` e impresión directa.
- **Identificación visible de aprobadores `VB Supervisor` y `VB Jefatura`**:
  - Franja superior `APROBADORES OT VIGENTES` y columnas `VBS` / `VBJ` / `Solicitante / Firma` en `UsersForm`.
  - Resumen de aprobadores autorizados en Dashboard (`MainForm`), etiquetas detalladas con usuario y fecha/hora (`✓ Aprobado por <Usuario> (<fecha>)` o lista de autorizados si está `Pendiente`) en `WorkOrdersForm`, y columnas `VBS`/`VBJ` enriquecidas en grillas y exportaciones.
- **Dashboard centrado en Trabajos Externos**:
  - Nuevo banner Hero con el botón dorado principal **Nueva OT Externa** (`BtnHeroNewExternalOt`) y 5 KPIs clicables (`OTs Externas`, `Proveedores`, `Activos Reales`, `Pendientes VB`, `Solicitantes / Firmas`).

### Eliminado
- Eliminación integral de **Facturas y Guías** (`InvoicesForm`, `InvoiceService`, `InvoiceRepository`, `TaxCalculator`, tablas/DTOs/permisos/filtros asociados) y **Mantención Industrial** (`MaintenanceHubForm`, `MaintenanceService`, `MaintenanceRepository`, `MaintenanceDtos`, botón `"Explorar BD Mantención"` y KPIs internos), conservando intactos todos los datos de OTs externas (`7.284`), proveedores (`214`), activos (`1.824` / `1.823` activos), usuarios, grupos y solicitantes.

### Corregido y Verificado
- **Aislamiento GDI+ por hilo en `IconCatalog`**: caché de íconos Lucide, ícono de aplicación y logotipo indexada por `ManagedThreadId` para eliminar condiciones de carrera `InvalidOperationException: Object is currently in use elsewhere` en formularios e hilos STA concurrentes.
- **Validación en `Build-Release.ps1`**: verificación explícita de `$LASTEXITCODE` por etapa y restauración explícita `-r win-x64`.
- **Compilación y Pruebas**: Debug/Release `0` errores, `0` advertencias; `0` vulnerabilidades NuGet; `62 / 62` pruebas `xUnit` aprobadas.
- **Instalador `SISPRO_Setup_v4.2.0_win-x64.exe`**: `57.695.222` bytes (`SHA-256`: `28A697DDB61E263D845DECBC7CD00BA3CD825403231BF43BEAF33CC77C4D2ECE`), validada actualización silenciosa `v4.1.0 → v4.2.0`, preservación de `Data\sispro.db`, arranque vivo de `SISPRO.exe` y desinstalación limpia.

---

## [4.1.0] — 2026-11-23

### Correcciones Críticas, Menús Contextuales de Clic Derecho, CRUD del Árbol (Solo Administrador) y Botón Visible de OT Externa
- **Reparación crítica de exportaciones (`ContextMenuHelper` + `ExportUiHelper`)**: eliminado `ObjectDisposedException` (`Cannot access a disposed object. Object name: 'System.Windows.Forms.ContextMenuStrip'`) ocurrido al hacer clic en opciones de exportación. En WinForms, `Closed` se dispara antes que `Click`, por lo que ahora tanto la acción elegida como el `Dispose()` del menú se difieren vía `BeginInvoke` y las imágenes cacheadas de `IconCatalog` se desvinculan (`ClearImages`) antes de liberar el menú.
- **Menús de clic derecho en todo el sistema (`ContextMenuHelper.AttachToGrid` / `AttachToListBox` / `AssetTreePanel`)**:
  - **Árbol de Activos**: menú completo para **Administradores** (*Agregar nodo hijo…*, *Editar nodo…*, *Mover a otro nodo padre…*, *Activar nodo*, *Desactivar nodo*, *Eliminar nodo…*, separador, *Expandir rama*, *Contraer rama*, *Copiar ruta*, *Actualizar árbol*) y modo lectura segura para demás perfiles (+ *Buscar OTs de este nodo* en Trabajos Externos).
  - **Usuarios y Grupos (`UsersForm`)**: acciones contextuales en la grilla de usuarios (*Editar*, *Activar/Desactivar*, *Mover a grupo…*, *Cambiar perfil…*, *Restablecer contraseña…*, *Permisos…*, *Eliminar*) y en el panel de grupos (*Nuevo grupo…*, *Editar grupo…*, *Activar/Desactivar grupo*, *Historial de movimientos…*, *Eliminar grupo…*).
  - **Trabajos Externos, Facturas, Mantenedores y Dashboard**: menús contextuales rápidos sobre grillas de OTs recientes, resultados de búsqueda, detalles de OT ingreso/impresión, facturas/ítems asociados, proveedores y solicitantes (incluyendo *Activar/Desactivar* directo).
- **Módulo Especial `Editor de Árbol` (Exclusivo Administrador)**:
  - Nuevo servicio `AssetTreeService` (verificación RBAC estricta en BD, auditoría de intentos `ACCESO_NO_AUTORIZADO` y publicación en `SisproSyncHub`), catálogo estructural normalizado `AssetNodeTypes` (`Empresa`, `Planta`, `Sección / Área`, `Máquina`, `Módulo`, `Componente`), diálogos `AssetNodeEditorDialog` y `AssetNodeMoveDialog`, vista dedicada `AssetTreeEditorView` con leyenda de íconos, contador de anomalías, botón **Normalizar Niveles** y **Exportar Rama** (Excel, PDF, Word, CSV).
  - Bloqueo de eliminación para nodos con hijos o referencias en OTs/Mantención (`OrdenesTrabajo`, `Mant_OT`, `Mant_MP`, `Mant_TareasMP`, `Mant_Checklist`), prevención de ciclos al mover, límite estricto de 10 niveles y desactivación en cascada.
  - Removidos métodos de escritura sobre el árbol desde `MaintainerService` y bloqueada edición visual del árbol para perfiles no administradores en `MaintainersForm`.
- **Botón visible `+ Nueva OT Externa` y flujo rápido de exportación/impresión**:
  - Nuevos botones dorados visibles (`ButtonTone.Gold`) **+ Nueva OT Externa** en la barra superior de `MainForm`, en el Dashboard y en la franja superior de `WorkOrdersForm`, junto con **Exportar / Imprimir OT** y **Guardar y Exportar** en el pie del ingreso de OT.
- **Preservación de selecciones durante captura y sincronización**:
  - Corregido el reinicio involuntario del árbol y de los combos de proveedor/solicitante ante eventos `SyncHub` o al limpiar formularios (`BindCombo`, `InvoicesForm.LoadProviders`, `ClearEntryForm`, `ReloadPreservingSelection`), eliminando la doble recarga en `MainForm.OnSyncDataChanged`.
- **Corrección de jerarquía y búsquedas del árbol (`Activos`)**:
  - `AssetTreeRepository.GetPathToRoot` ahora ordena por profundidad recursiva real (`depth DESC`) en lugar de `nivel ASC`, evitando rutas corruptas en nodos heredados con anomalías de nivel; `WorkOrdersForm.ExecuteSearch` filtra por la profundidad real del nodo seleccionado y `SchemaInitializer` normaliza variantes tipográficas históricas de categoría (`MAQUINA`, `EMPRESA`).
- **Calidad, Ordenamiento, Paginación, Empaquetado y Pruebas**:
  - Catálogo `IconCatalog` ampliado a 55 íconos Lucide (`Copy`, `Expand`, `Collapse`, `ChevronLeft`, `ChevronRight`, `ChevronsLeft`, `ChevronsRight`) y metadato `Description` agregado en `Directory.Build.props`.
  - **Ordenamiento por columnas y Paginación Real (`SortableBindingList<T>` + `GridPagerBar`)**: todas las grillas ordenan fechas, montos, enteros y textos al hacer clic en encabezados resolviendo entidades vía `IGridRowSource<T>` (inmune al reordenamiento visual); corregido en `UsersForm` el mapeo fila→usuario (`Row.Tag` + `SortCompare` + sincronización en `Sorted` / `CurrentCellChanged` con `colSel` no ordenable). Paginación real SQL `COUNT(*) + LIMIT/OFFSET` (`SearchInternalWorkOrdersPaged` sobre 43.989 OTs y `SearchSuppliesPaged` sobre 2.462 insumos SAP) más paginación UI en `WorkOrdersForm`, `InvoicesForm`, `AuditLogDialog` y `GroupHistoryDialog`.
  - Endurecimiento integral de exportaciones (`ExportSanitizer`): limpieza centralizada de caracteres de control XML, codificación `Windows-1252` nativa en PDF (preservando `€`, `—`, `–`, tildes y `ñ`), paginación multipágina en documentos PDF de OT extensa, ancho explícito de encabezado en Word con IDs determinísticos de imagen, creación de directorio destino en Excel de OT, y eliminación de 5 envoltorios muertos en `ExcelExportService`.
  - Endurecimiento UI/Diálogos: protección `!anchor.IsDisposed` en acciones diferidas de `ContextMenuHelper`, filtros `"Árbol de Activos"` / `"Configuración"` + resumen de búsqueda + menú clic derecho en `AuditLogDialog`, validación de empresa y RUT con auditoría y `AcceptButton`/`CancelButton` en `SettingsDialog`, e ícono estándar `AppIcon.Exit` al cerrar `GroupHistoryDialog`.
  - Debug y Release compilando con **0 errores, 0 advertencias y 0 vulnerabilidades NuGet**; suite ampliada a **64/64 pruebas xUnit aprobadas**; ciclo completo de instalación `v4.0.0 → v4.1.0`, ejecución real de `SISPRO.exe` y desinstalación verificado en `C:\Temp`.

## [4.0.0] — 2026-11-23

### Reingeniería Integral, Gestión Dinámica de Usuarios y Grupos, Exportaciones Multiformato y Preparación para Producción
- **Validación formal 100% de migración `OT_PROV.mdb`**: informe reconciliado tabla por tabla (`docs/REPORTE_MIGRACION_OT_PROV.md`) contabilizando las 11 tablas, 5 consultas/vistas guardadas, 4 claves foráneas y las huellas SHA-256 de los `.mdb` originales intactos.
- **Módulo `GESTIÓN DE GRUPOS` y 5 categorías iniciales**: tablas `Grupos` y `MovimientosGrupo`, semilla idempotente (`MECÁNICOS`, `ELÉCTRICOS`, `ELECTRÓNICOS`, `EXTERNOS`, `OPERADORES`), categorías personalizadas, asignación de responsable, protección ante borrado con dependencias históricas y visor `GroupHistoryDialog` con Date Pickers y exportación.
- **Interfaz moderna de 3 Áreas en `GESTIÓN DE USUARIOS Y GRUPOS` (`UsersForm`)**:
  - **Área 1**: Panel de grupos con íconos Lucide por especialidad, contadores vivos, acciones CRUD y zona destino **Drag & Drop**.
  - **Área 2**: Grilla con columna de **CheckBoxes**, columna **Grupo**, filtros combinados + **Date Pickers (`dd-MM-yyyy`)**, orden cronológico descendente y origen **Drag & Drop**.
  - **Área 3**: Barra de operaciones individuales y por lotes (`Activar`, `Desactivar`, `Eliminar`, `Mover`, `Cambiar Perfil`, `Exportar`, `Imprimir`, `Refrescar`) con confirmación previa detallada (`BatchConfirmDialog`) que resalta cuentas protegidas (sesión activa y último Administrador) y registra auditoría por cada ítem.
- **Sincronización inmediata y concurrencia optimista**: bus reactivo `SisproSyncHub` disparado post-commit, detección de escrituras concurrentes entre sesiones vía `PRAGMA data_version` (cada 2,5 s) y control de conflictos `row_version` (`ConcurrencyConflictException`) en `Usuarios` y `Grupos`.
- **Date Pickers estandarizados (`dd-MM-yyyy`) y orden descendente global**: nuevo control `DateRangeFilterControl` (`Todos`, `Hoy`, `Últ. Semana`, `Últ. Mes`, `Este Año`, `Rango`) con validación `Desde <= Hasta` y día final inclusivo (`23:59:59`) aplicado a Órdenes de Trabajo, Facturas/Guías, Mantención Industrial, Gestión de Usuarios, Historial de Grupos y Auditoría, con `ORDER BY fecha DESC, id DESC` desde SQLite.
- **Motor corporativo de exportaciones multiformato (`DocumentExportService`)**:
  - **Excel (`.xlsx`)**: banner Cambiaso con logotipo, filtros aplicados, formatos chilenos y fórmulas reales `=SUM(...)`.
  - **PDF (`.pdf`)**: generador vectorial PDF 1.4 nativo multipágina con logo, totales, numeración `Página X de Y` y firmas de OT.
  - **Word (`.docx`)**: documentos OpenXML estilizados con logo, tablas corporativas y pie numerado.
  - **CSV (`.csv`)**: UTF-8 con BOM RFC-4180 sin elementos gráficos.
- **Recursos gráficos e Instalador Inno Setup `v4.0.0`**: regeneración de `sispro.ico` multi-resolución (7 tamaños 16–256 px en 32-bit RGBA), `logo_cambiaso_badge.png`, `sispro_mark.svg`, `wizard_banner.bmp` (164×314) y `wizard_small.bmp` (55×58); `Setup_SISPRO.iss` con ruta predeterminada `C:\Temp` (editable), metadatos corporativos completos y pruebas reales verificadas de instalación, actualización y desinstalación.
- **Calidad y pruebas**: compilaciones Debug y Release con **0 errores, 0 advertencias y 0 vulnerabilidades NuGet**, **44/44 pruebas automatizadas xUnit aprobadas** e Informe Final de Entrega (`docs/INFORME_FINAL_ENTREGA.md`, secciones A–S).

## [3.0.0] — 2026-11-23

### Migración Integral de Datos Industriales + Modernización Visual Analítica
- **Importación completa de `OT_PROV.mdb` (producción 2010–2026) + `BD MANTENCION.mdb` + `PERSONAL_MANTENCION.mdb`** en base SQLite unificada `data/sispro.db` (`36,79 MB`, `PRAGMA integrity_check = ok`, `0` violaciones FK, más de **343.400 registros reales**):
  - **SISPRO Proveedores**: `7.284` órdenes de trabajo externas, `7.803` ítems de detalle, `214` proveedores activos, `11` solicitantes (`9` activos + `2` históricos rescatados para `1.506` OTs), `4` usuarios (`L Reyes`, `L Reyes M`, `BORIS` migrado a PBKDF2 con cambio obligatorio, y `barriagada` Administrador inicial).
  - **Árbol de Activos Industrial Real (`1.824` nodos)**: importado íntegramente desde `ACTIVO` + `N1_N2..N1_N10` con ficha técnica completa (`Código SAP`, `Fabricante`, `Modelo`, `Serie`, `Tipo Equipo`, `Estado Operativo`, `Categoría`, `Prioridad`, `Observación`), resolviendo rutas reales (ej. `PLANTA PE \ RECUPERADO \ LINEA LAV. 3 \ Molino Rapid 400`).
  - **Tablas de Mantención Industrial (`Mant_*`)**: `43.989` OTs internas (`Mant_OT`), `780` planes preventivos (`Mant_MP`), `7.704` ciclos MP (`Mant_CicloMP`), `208.121` tareas MP (`Mant_TareasMP`), `2.462` insumos SAP (`Mant_Insumos`), `3.886` consumos (`Mant_InsumosUtilizados`), `134` técnicos (`Mant_Personal`), `43` fichas RRHH (`Mant_PersonalRRHH`), `58.847` asignaciones técnicas, `99` registros EPP, `56` OTs externas históricas, `33` oficios, `41` motivos de falla y `48` tareas checklist.
- **Nuevo Módulo `Mantención Industrial`** (`MaintenanceHubForm`): explorador de 5 pestañas con búsquedas indexadas, visor técnico detallado (técnicos e insumos por OT), drill-down de ciclos/tareas MP y exportación a Excel (`.xlsx`).
- **Panel de Control Modernizado con Gráficas Vectoriales en Vivo** (`ModernChartPanel.cs`):
  - 5 tarjetas KPI con insignias vectoriales Lucide (`OTs Proveedores`, `Proveedores`, `Activos Reales`, `OTs Mantención`, `Planes MP / Insumos`).
  - 3 gráficas GDI+ High-DPI con antialiasing: **Evolución Anual de OTs** (barras verticales con gradiente), **Distribución por Planta** (gráfico de anillo/Donut) y **Top 6 Proveedores** (barras horizontales de ranking).
- **Ficha Técnica Editable de Activos** integrada en `Mantenedores → Árbol de Activos` (`MaintainersForm`).
- **Catálogo Lucide ampliado** (`Wrench`, `BarChart`, `Package`, `HardHat`, `ClipboardCheck`, `Factory`, `TrendingUp`, `Cpu`, `UserPlus`, `Cancel`, `Eraser`) y consistencia visual en todo el proyecto.
- **Optimización de rendimiento**: consultas limitadas (`MaxRows`) en Dashboard (`< 5 ms`), índices compuestos en `Mant_OT`, `Mant_Insumos` y `OrdenesTrabajo`, manteniendo **37/37 pruebas xUnit aprobadas** (incluyendo estrés sobre los 7.803 detalles y 43.989 OTs internas) con **0 errores y 0 advertencias**.

## [2.1.0] — 2026-11-23

### Agregado — Módulo Profesional GESTIÓN DE USUARIOS (CRUD + RBAC Estricto)
- **Formulario rediseñado `GESTIÓN DE USUARIOS`** distribuido en dos secciones (`DATOS DEL USUARIO` y `LISTADO DE USUARIOS`) con los 12 campos completos (ID automático, Usuario, Nombre, Apellido, Correo electrónico, Teléfono, Perfil, Contraseña, Confirmar contraseña, Estado, Fecha de creación y Último acceso).
- **10 botones operativos con iconografía vectorial Lucide**: `Nuevo`, `Guardar`, `Editar`, `Actualizar`, `Eliminar` (eliminación lógica), `Cambiar Contraseña`, `Cancelar`, `Limpiar`, `Buscar` y `Refrescar`, además de `Permisos RBAC`, `Imprimir` y `Excel`.
- **Grilla con búsqueda, filtros combinados e indicadores visuales**: filtrado simultáneo por texto (nombre, apellido, usuario, correo o ID), por perfil y por estado (`Activo` / `Inactivo`) con insignias de color diferenciadas.
- **Eliminación lógica (`activo = 0`)**: desactiva usuarios preservando íntegros todos los registros históricos (`VistoBueno`, `AuditLog`) e impide desactivar la propia cuenta o al último Administrador activo.
- **Gestión segura de contraseñas**: diálogo administrativo `AdminResetPasswordDialog` y flujo de **cambio obligatorio de contraseña en el primer inicio de sesión** (`debe_cambiar_clave = 1`, `ChangePasswordDialog` en modo forzado).
- **Aprovisionamiento seguro e idempotente de Administrador inicial**: `InitialAdminProvisioner` + script `scripts/Initialize-AdminUser.ps1` (hash `PBKDF2-HMAC-SHA256` de 100.000 iteraciones con salt aleatorio CSPRNG y cero credenciales hardcodeadas en el código fuente).
- **Control de acceso exclusivo para Administrador**: validación en UI (`MainForm`, `UsersForm`) y revalidación contra base de datos en `UserManagementService` (bloqueando llamadas directas de otros perfiles y registrando `ACCESO_NO_AUTORIZADO`).
- **Auditoría ampliada**: registro de `CREAR_USUARIO`, `MODIFICAR_USUARIO`, `CAMBIO_PERFIL`, `ACTIVAR_USUARIO`, `DESACTIVAR_USUARIO`, `CAMBIO_CLAVE_ADMIN`, `CAMBIO_CLAVE_PRIMER_ACCESO`, `CAMBIO_CLAVE_CANCELADO`, `INIT_ADMIN_PROVISIONED` y `ACCESO_NO_AUTORIZADO` sin almacenar secretos.
- **Esquema SQLite evolucionado sin duplicar tablas**: migración no destructiva de `Usuarios` con `codigo_id` (ID numérico único automático), `debe_cambiar_clave` y `fecha_modificacion`.
- **Suite de pruebas ampliada a 37/37 pruebas xUnit**, incluyendo auditoría automatizada de ausencia de contraseñas en texto plano en `src/`.

## [2.0.0] — 2026-11-23

### Migración Completa a .NET 10
- Migración íntegra desde Visual Basic 6 (`.vbp`, `.frm`, `.bas`, OCX ActiveX de 32 bits) hacia **C# sobre .NET 10 (`net10.0-windows`)** con Windows Forms nativo y soporte High-DPI (`PerMonitorV2`).
- Arquitectura profesional en capas:
  - `Sispro.Core`: Entidades de dominio, DTOs, validadores (RUT chileno módulo 11, IVA 19%, correo, políticas de contraseña) y seguridad criptográfica.
  - `Sispro.Data`: Motor SQLite embebido (`Microsoft.Data.Sqlite` 10.0.15 + `SQLitePCLRaw.lib.e_sqlite3` 2.1.14 parcheado contra GHSA-2m69-gcr7-jv3q) con modo WAL, claves foráneas estrictas, índices y consultas 100% parametrizadas.
  - `Sispro.Services`: Servicios de negocio, exportación Excel sin dependencia de Office COM (`ClosedXML` 0.105.1), impresión nativa `.NET 10` (`PrintDocument`) y bitácora de auditoría.
  - `Sispro.UI`: Interfaz corporativa División Mantención Industrial Cambiaso (paleta Azul Petrol `#0A263C` / `#0E4163`, Cyan `#0089B6` y Dorado `#C8A977`), logotipo dorado transparente oficial, pantalla de arranque (`SplashForm`), iconografía vectorial Lucide 24×24 en todos los botones, grillas con doble buffer y árbol jerárquico de 10 niveles con carga diferida.
  - `Sispro.Tests`: Suite automatizada xUnit (Unit, Integration, Functional, UI STA, Regression y Stress).

### Agregado
- **Migración completa de datos históricos** desde `OT_PROV.mdb` a `data/sispro.db`: 1.514 órdenes de trabajo válidas, 1.726 ítems de detalle, 73 proveedores, 7 solicitantes, 4 niveles, 2 usuarios y 272 nodos del árbol de activos (`PRAGMA integrity_check = ok`, 0 violaciones FK).
- **Panel de Control (Dashboard)** con indicadores en vivo (OTs totales, pendientes de VB Jefatura, proveedores activos, facturas/guías) y acceso rápido a las últimas OTs registradas.
- **Módulo Mantenedores (M3)** completo: CRUD de Proveedores (con datos de contacto y observaciones), CRUD de Solicitantes y administración completa del Árbol de Activos de 10 niveles.
- **Flujo completo de Guías de Despacho y Facturas (M2)**: asociación validada por proveedor, prevención de ítems duplicados, cálculo automático de IVA 19%, búsqueda avanzada, eliminación con reversa transaccional y exportación Excel.
- **Flujo completo de Visto Bueno (VBS / VBJ)** con registro auditable de usuario y fecha por aprobación.
- **Impresión y Vista Previa nativa** para Órdenes de Trabajo (con logotipo Cambiaso y selección de firmas digitales `JR` / `MS`) y Listado de Usuarios.
- **Seguridad reforzada**: hash `PBKDF2-HMAC-SHA256` (100.000 iteraciones + salt aleatorio) con actualización transparente desde contraseñas VB6 heredadas, bloqueo temporal ante fuerza bruta (5 intentos), protección del último administrador y bitácora de auditoría (`AuditLog`).
- **Configuración y Respaldo en caliente** (`SettingsDialog`) para cambiar base de datos, datos de empresa y generar respaldos consistentes de SQLite.
- **Instalador profesional Inno Setup 6** (`SISPRO_Setup_v2.0.0_win-x64.exe`) autocontenido (no requiere instalar .NET ni drivers Access), con preservación de datos en actualizaciones y desinstalación limpia.

### Corregido (Defectos críticos detectados en VB6)
- **[Seguridad]** Eliminadas credenciales hardcodeadas en `index.frm` y datos personales de prueba en `form_usuario.frm`.
- **[Seguridad]** Eliminada inyección SQL en todas las consultas y reemplazada por parámetros SQLite.
- **[Seguridad / RBAC]** Corregida inversión de permisos `VBSUP` / `VBJEF` en `Utilitarios.bas` (líneas 263-264) y corrimiento de columnas `tab_0_VBJ` / `tab_0_VBS` / `tab_0_1` al crear usuarios en `Transacciones.bas`.
- **[Funcional]** Corregida comparación de fechas por texto (`dd-mm-yyyy`) e inversión `MM/dd` en consultas Access (`TAB_0.bas`), usando fechas ISO `yyyy-MM-dd` y comparación cronológica real.
- **[Funcional]** Recuperada visibilidad de OT histórica `2514` (sin solicitante asignado) mediante `LEFT JOIN Solicitantes`.
- **[Funcional]** Corregido bucle roto de exportación a Excel (`exp_excel.bas` líneas 110-122) y barra de progreso.
- **[Funcional]** Implementadas todas las acciones antes vacías o rotas: Modificar OT, Eliminar OT, Imprimir OT, Localizar/Guardar Facturas, Buscar Facturas, Modificar/Eliminar Usuarios y Mantenedor de Proveedores.
- **[UI/UX]** Corregidas cabeceras erróneas en grilla de usuarios (`TAB_US_0.bas`), desbordamientos de índice al limpiar grillas (`TAB_2.bas`), botones superpuestos (`CommandButton2` sobre `cmd_guardar`) y errores ortográficos (`IINGRESO`, `Envíar`, `vualva`, `Solictante`).

### Eliminado
- Eliminados archivos obsoletos, binarios ActiveX (`TABCTL32.OCX`, `Proveedores.exe`), formularios huérfanos sin uso (`Form1.frm`, `frm_op.frm`, `frm_impresion.frm`, `form_genra_ot.frm`, `sel_imp.frm`, `Module1.bas`), archivos de log antiguos (`.log`) y dependencias COM de Microsoft Excel / Access Jet 4.0.

## [1.0.0] — 2011-11-03
- Versión original en Visual Basic 6 (`Proveedores.exe`) con base de datos Microsoft Access (`OT_PROV.mdb`) y árbol externo (`BD MANTENCION.mdb`).
