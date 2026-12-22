# Informe de Entrega — SISPRO v4.8.0 (.NET 10 · x64 y x86 Zero Dependencias)

**Fecha:** 22-12-2026  
**Organización:** Cambiaso Hnos S.A.C. — Departamento Mantención (Placilla, Valparaíso)  
**Plataforma:** `.NET 10` (`C# 14` WinForms `net10.0-windows10.0.19041.0`) · SQLite 3 (WAL) · Microsoft Access OLEDB (puente nativo x86 `Sispro.AccessWorker.exe`) · Inno Setup `7.1.1`

---

## Novedades Principales en v4.8.0

### 1. CRUD Directo en Microsoft Access (`.mdb` / `.accdb`) para Proveedores y Modo Dual
- **Puente Residente x86 Zero Dependencias (`SisproAccessWorker.exe`, `31.744`–`36.864` bytes):**
  - Compilado directamente en `/platform:x86` sobre `.NET Framework v4.0.30319` integrado en Windows 10/11 (1 solo import del SO `mscoree.dll`, sin instalaciones ni runtimes externos).
  - Comunicado vía tuberías UTF-8 JSON con parámetros posicionales `OleDbParameter` (`?`), soporte `Microsoft.Jet.OLEDB.4.0` + `ACE.OLEDB.12.0`/`16.0`, reintentos automáticos ante bloqueos `.ldb` y `OLE DB Services=-4` para liberación inmediata de archivos en red/UNC.
- **Modo Dual Integrado (`Mantenedores → Proveedores`):**
  - Selector instantáneo **SQLite SISPRO (`sispro.db`) ↔ Access Directo (`.mdb`)** manteniendo intactas las 7 pestañas del mantenedor.
  - Validación exacta de longitudes Access (`nom_prov` `50`, `dir_prov` `100`, `fono_prov` `50`, `fax_prov` `50`, `mail_prov` `50`), asignación atómica `MAX(id_prov) + 1`, detección de concurrencia por clave primaria compuesta `(id_prov, nom_prov)`, tolerancia controlada de correos heredados no estándar y bloqueo estricto de eliminación cuando existen OTs en `OT_PROV`.
  - Sincronización dual opcional hacia `sispro.db` con propagación en vivo (`SisproSyncHub`) y persistencia de `AccessDatabasePath` + `SyncAccessChangesToSqlite` en `ConfiguracionSistema` y `settings.json`.
- **Auditoría, OTs Directas y Saneamiento Guiado (`AccessHealthSanitizeDialog`, `AccessProviderWorkOrdersDialog`):**
  - Consulta directa y reasignación de OTs históricas en `OT_PROV`, `Solicitante` y `Detalle_ot` con respaldo automático previo `.mdb`.
  - Auditoría de esquema e integridad con saneamiento guiado (fusión de duplicados como `BATERIAS TUBULAR S.A` `id=140`/`191`, limpieza de filas corruptas `id_ot=0` y normalización de espacios) siempre precedido por respaldo `.mdb.bak`.

### 2. Optimización Medida de Rendimiento (Zero PowerShell / Zero CSV Temporales)
- **CRUD y consulta viva `Proveedores` (`214` registros + `GROUP BY OT_PROV` sobre `7.285` OTs):** reducida de **`2.878,6 ms`** (PowerShell CSV legado) a `477,0 ms` en frío (**`6,0×`**) y **`63,0 ms`** promedio en caliente (**`45,7×`** más rápido).
- **Lectura completa de importación (`Jet32MdbTableReader.ReadSnapshot`, 4 tablas / `15.310` registros):** migrada desde PowerShell + 4 CSV en disco hacia tubería JSON en memoria sobre `Sispro.AccessWorker.exe`, reduciendo la lectura de **`2.878,6 ms`** a **`407,2 ms`** en caliente (**`7,1×`** más rápido y sin archivos temporales en `%TEMP%`).

### 3. Distribuciones Nativas Autocontenidas x64 y x86 Zero Dependencias
- Generación unificada de paquetes autocontenidos `ReadyToRun=true` para **Windows 64 bits (`win-x64`)** y **Windows 32 bits (`win-x86`)**:
  - Instaladores Inno Setup `7.1.1` con compresión `lzma2/ultra64`, ruta predeterminada `C:\temp\` verificada con prueba real de escritura y preservación de `Data\sispro.db` en actualizaciones/desinstalaciones.
  - Ediciones Portables ZIP con marcador `portable.mode` y aislamiento estricto de `Data\`, `Logs\` y `Temp\`.
- Auditoría PE32+ (`x64`) y PE32 (`x86`) aprobada sobre todos los binarios nativos (`SISPRO.exe`, `e_sqlite3.dll`, `coreclr.dll`, `hostfxr.dll`, `hostpolicy.dll` y `Sispro.AccessWorker.exe`).

---

## Verificación de Calidad

- **Compilación `Debug` y `Release` (`Any CPU`, `x64`, `x86`)**: **`0` errores, `0` advertencias** (`TreatWarningsAsErrors=true`, `WarningLevel=9999`, `AnalysisLevel=latest-recommended`, `0` supresiones).
- **Seguridad NuGet**: `0` paquetes vulnerables en los 5 proyectos.
- **Suite Automatizada (`Release`)**: **`101 / 101` pruebas `xUnit` aprobadas** (`0` fallidas, `0` omitidas), incluyendo pruebas reales de integración `.mdb`, concurrencia, saneamiento, `ReadSnapshot` sin PowerShell e interfaz STA.
- **Validación Limpia de Distribuciones (`win-x64` y `win-x86`)**: instaladores silenciosos (`ExitCode=0`), pruebas Jet 4.0 con `DOTNET_ROOT=""`, desinstalación limpia preservando `Data\sispro.db` y paquetes portables verificados.
- **Checksums `SHA-256` oficiales publicados en GitHub Release `v4.8.0`**:
  - `SISPRO_Setup_v4.8.0_win-x64.exe` (`58.008.057` bytes): `5327d2f58bd61d8ef7ced9e1b4158dedbcde85cb845f45373532c3269fbb01e7`
  - `SISPRO_Setup_v4.8.0_win-x86.exe` (`52.035.331` bytes): `02cb3361ea599f91316d46d8fb3ab5826f1deabea4b9d60da8aec7d6558f7335`
  - `SISPRO_Portable_v4.8.0_win-x64.zip` (`88.570.830` bytes): `91e65f968ddfb74bf40eb25cdf893d2f7e764028e6a8a43641c850f4157c97ca`
  - `SISPRO_Portable_v4.8.0_win-x86.zip` (`81.142.945` bytes): `55c42b6a85900697a59ab27e25422d470249ac2046da9abac4e09fc66144e7df`
