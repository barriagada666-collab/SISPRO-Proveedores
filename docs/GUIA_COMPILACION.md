# Guía de Compilación, Pruebas y Empaquetado — SISPRO v4.7.0

## 1. Requisitos del Entorno de Desarrollo

- **Sistema Operativo**: Windows 10 (19041+) / Windows 11 (x64).
- **SDK**: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`10.0.100` o superior).
- **Instalador**: [Inno Setup 7](https://jrsoftware.org/isinfo.php) (`7.1.1` recomendado; retrocompatible con Inno Setup 6).
- **Lectura nativa de `.mdb` en tiempo de ejecución**: Windows PowerShell x86 (`SysWOW64`, incluido en Windows 10/11) con proveedor `Microsoft.Jet.OLEDB.4.0`.

---

## 2. Compilación (`0` errores, `0` advertencias)

`Directory.Build.props` habilita `TreatWarningsAsErrors=true`, `WarningLevel=9999`, `Nullable=enable`, `EnforceCodeStyleInBuild=true` y `AnalysisLevel=latest-recommended` sin supresiones.

```powershell
# Restaurar dependencias
dotnet restore SISPRO.sln

# Compilar Debug
dotnet build SISPRO.sln -c Debug --no-incremental

# Compilar Release
dotnet build SISPRO.sln -c Release --no-incremental

# Auditar vulnerabilidades NuGet (directas y transitivas)
dotnet list SISPRO.sln package --vulnerable --include-transitive
```

---

## 3. Suite de Pruebas Automatizadas (`95` casos `xUnit`)

```powershell
dotnet test SISPRO.sln -c Release --no-build --verbosity normal
```

Cobertura por categoría:
- **Unit (`23`)**: RUT chileno, PBKDF2 + compatibilidad VB6, jerarquía RBAC y `AssetNodeTypes`.
- **Integration (`7`)**: integridad real sobre `data/sispro.db`, migraciones idempotentes, árbol 10 niveles, respaldo en caliente, sincronización `SisproSyncHub` y concurrencia optimista.
- **Functional (`51`)**:
  - `PortableAndDiagnosticsTests` (`7`): redacción y escritura de bitácoras diarias `AppLogger`, aislamiento total `AppRuntimePaths` / `AppSettingsStore` en Modo Portable, mitigación de enumeración de cuentas inactivas, preservación de `Activo`/firma en `MaintainerService`, reversión de configuración multi-BD y carga por lotes `GetByIds`.
  - `MultiFormatExportTests` (`6`), `MdbImportTests` (`8`), `NavigationConfigNetValueAndCrudTests` (`7`), `AssetTreeAdministrationTests` (`5`), `UserManagementModuleTests` (`5`), `ProfilesSignersAndUiFeaturesTests` (`3`), `BulkOperationsAndExtendedWorkOrderTests` (`3`), `GroupsAndBatchOperationsTests` (`3`), `RequestersSignaturesAndApproversTests` (`2`), `EndToEndWorkflowTests` (`2`).
- **UI STA (`9`)**: auditoría completa de formularios, diálogos, botones, íconos, versiones dinámicas `4.7.0`, `SettingsDialog` sin autenticar (`WinFormsUiAuditTests`, `4`), ordenamiento/paginación (`GridSortingAndPaginationTests`, `3`), menús contextuales (`ContextMenuHelperTests`, `1`) y capturas (`ScreenshotCaptureTests`, `1`).
- **Regression (`3`)** y **Stress (`2`)**.

---

## 4. Publicación, Auditoría PE y Paquetes (`Setup` + `Portable`)

Restaura dependencias (`win-x64` + `ReadyToRun`), compila `Debug` y `Release`, ejecuta las `95` pruebas, publica autocontenido `win-x64` sin archivos `.pdb`/`.xml`, audita importaciones nativas PE Zero-Dependencias, genera la edición Portable ZIP, compila el instalador Inno Setup `7.1.1` (`C:\temp\`) y genera `checksums_sha256.txt`:

```powershell
.\scripts\Build-Release.ps1
```

### Artefactos generados
- `installer\Output\SISPRO_Setup_v4.7.0_win-x64.exe`
- `installer\Output\SISPRO_Portable_v4.7.0_win-x64.zip`
- `installer\Output\checksums_sha256.txt`

---

## 5. Aprovisionamiento de Administrador Inicial (Opcional)

```powershell
.\scripts\Initialize-AdminUser.ps1 -DatabasePath "data\sispro.db" -Username "barriagada"
```
