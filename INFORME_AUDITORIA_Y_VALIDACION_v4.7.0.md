# Informe Integral de Auditoría y Validación — SISPRO v4.7.0

**Fecha:** 03-12-2026  
**Rama de trabajo:** `chore/audit-v4.7.0` → `main` (tag `v4.7.0`)  
**Versión validada:** `4.7.0` (`AssemblyVersion` / `FileVersion`: `4.7.0.0`, `.NET 10 WinForms win-x64`)  
**Política de calidad:** `TreatWarningsAsErrors=true`, `WarningLevel=9999`, `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild=true`, `Nullable=enable`, **0 supresiones (`NoWarn` / `#pragma warning disable` / `SuppressMessage`)**.

---

## 1. Dictamen Ejecutivo

```text
ERRORES DE COMPILACIÓN (Debug / Release) = 0
ADVERTENCIAS DEL COMPILADOR Y ANALIZADORES = 0
SUPRESIONES DE ADVERTENCIAS                = 0
VULNERABILIDADES NUGET                     = 0
PRUEBAS AUTOMATIZADAS XUNIT                = 95 / 95 APROBADAS (0 FALLIDAS, 0 OMITIDAS)
DEPENDENCIAS NATIVAS EXTERNAS (PE IMPORT)  = 0 (100% WINDOWS OS DLLs / API SETS)
AISLAMIENTO MODO PORTABLE (%LOCALAPPDATA%) = 0 ARCHIVOS ESCRITOS FUERA DE CARPETA
```

**Dictamen:** **APROBADO PARA PRODUCCIÓN (`v4.7.0`)**.

---

## 2. Alcance de la Auditoría Ejecutada

1. **Trazabilidad Completa de Archivos (`docs/MATRIZ_TRAZABILIDAD_ARCHIVOS.md` / `.csv`)**:
   - Revisión e inventario individual de los archivos activos en el repositorio, documentando propósito, dependencias entrantes, salientes, símbolos expuestos y estado final.
   - Eliminación limpia (`git rm`) de 2 recursos gráficos huérfanos (`src/Sispro.UI/Assets/logo_cambiaso_badge.png` y `src/Sispro.UI/Assets/sispro_mark.svg`) y código muerto (`PagedResult<T>`, `LegacyAccessTreePath`, `DrawInfoCard`, `AppIcon.Invoice`, `AppIcon.HardHat`, `_exportProgress`).
2. **Diagnóstico Estructurado y Modo Portable Real**:
   - Creación de `AppLogger` (logs diarios en `Logs\sispro_YYYY-MM-DD.log`, rotación 14 días, redacción automática de credenciales y tokens), `AppRuntimePaths` (detección por `portable.mode`, `--portable` o `SISPRO_PORTABLE=1`) y `AppErrorHandler` conectado en formularios, diálogos y eventos globales de aplicación.
3. **Endurecimiento RBAC y Correcciones de Lógica**:
   - Eliminación de enumeración de cuentas inactivas en `AuthService.Login`, validación de usuario activo en `ChangeOwnPassword`, bloqueo pre-login en `SettingsDialog`, preservación de `Activo` y firma en `MaintainerService` para no administradores, reversión temporal de BD contra snapshot original en `SystemConfigService`, y acceso a Dashboard gobernado por `WorkOrderService.Search`.
4. **Base de Datos SQLite y Scripts**:
   - Eliminación de consultas N+1 en `WorkOrderRepository.GetByIds` mediante lotes por bloques de 400 IDs, preservación del contrato exacto de filas de detalle en `Search` (`7.803` registros sobre `7.284` OTs en `data/sispro.db`), nuevos índices `IX_OT_Estado_FechaDesc` y `IX_AuditLog_Modulo_FechaDesc`, comparaciones indexadas `COLLATE NOCASE`, y migración de cadenas de conexión hacia `SqliteConnectionStringBuilder` / `OleDbConnectionStringBuilder`.
5. **Unificación de Exportadores Multiformato e Interfaz WinForms**:
   - Prevención de suma monetaria duplicada en listados de búsqueda multi-ítem (`SumInFooter: !isSearchList`), títulos dinámicos `Interna` / `Externa` en PDF/Word/Excel/Impresión, neutralización de inyección de fórmulas en CSV (`NeutralizeCsvFormula`), `<w:tblGrid>` completo en DOCX, escalado de montos altos y cabecera binaria PDF estándar, cálculo de saltos multilínea `CountWrappedLines` en Excel y pulido UI/UX en controles y diálogos.
6. **Empaquetado Zero Dependencias (`Setup` + `Portable`)**:
   - Actualización de `installer/Setup_SISPRO.iss` con Inno Setup `7.1.1` (ruta predeterminada `C:\temp\` y verificación previa de creación/escritura en `[Code]`), generación de edición Portable `SISPRO_Portable_v4.7.0_win-x64.zip` y verificación automatizada de tabla de importaciones PE.

---

## 3. Evidencias de Verificación y QA en Entorno Aislado

### 3.1 Compilación, Análisis Estático, Pruebas y Vulnerabilidades
- `dotnet build SISPRO.sln -c Debug --no-incremental` → **0 advertencias, 0 errores**.
- `dotnet build SISPRO.sln -c Release --no-incremental` → **0 advertencias, 0 errores**.
- `dotnet test SISPRO.sln -c Release --no-build` → **95 / 95 aprobadas** (incluyendo 9 casos nuevos sobre aislamiento portable, redacción/logs, anti-enumeración RBAC, reversión multi-BD, carga por lotes `GetByIds`, exportaciones internas/seguras y `SettingsDialog` sin sesión).
- `dotnet list SISPRO.sln package --vulnerable --include-transitive` → **0 paquetes vulnerables** en los 5 proyectos.

### 3.2 QA de Instalador Inno Setup 7 (`C:\temp\SISPRO_QA_v470`)
- Instalación silenciosa `/VERYSILENT`: **`ExitCode = 0`**, presentes `SISPRO.exe` + `Data\sispro.db`, ausentes `portable.mode`, `*.pdb` y `*.xml`.
- Reinstalación / actualización encima: `Data\sispro.db` preservada bit a bit (`SHA-256: f4123e08623eb1dda8daae53073c26d764a525c577b5774a74268c4d47809654`).
- Desinstalación silenciosa `unins000.exe`: ejecutables removidos y base histórica `Data\sispro.db` intacta.

### 3.3 QA de Edición Portable sin Dependencias (`SISPRO_Portable_v4.7.0_win-x64.zip`)
- Ejecución con `DOTNET_ROOT=""`, `PATH` restringido al sistema operativo Windows y `%LOCALAPPDATA%` apuntando a carpeta trampa limpia.
- Arranque exitoso de `SISPRO.exe`, registro automático en `Logs\sispro_YYYY-MM-DD.log` indicando modo **`Portable (autocontenido en carpeta local)`** y **0 carpetas/archivos creados dentro del `%LOCALAPPDATA%` trampa**.

---

## 4. Artefactos Generados y Checksums

| Artefacto | Tamaño (bytes) | SHA-256 |
|---|---:|---|
| `SISPRO_Setup_v4.7.0_win-x64.exe` | `57.989.626` | `3efc2287d9b9c6c2a10c3aaf7993967e7f687cdd65e88f940a9f88a38e630404` |
| `SISPRO_Portable_v4.7.0_win-x64.zip` | `88.473.771` | `4ea916ed28eda3efa2004a298b7f25f181e502455f4eaecaa5f6eeb0ef05c18d` |

Checksums consolidados guardados en [docs/evidencias/v4.7.0/checksums_sha256.txt](docs/evidencias/v4.7.0/checksums_sha256.txt).
