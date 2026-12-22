# SISPRO v4.8.0 — Sistema de Gestión de Proveedores, Órdenes de Trabajo y Solicitantes

<p align="center">
  <img src="src/Sispro.UI/Assets/logo_cambiaso.png" alt="Logo de la aplicación" width="110" />
</p>

[![CI](https://img.shields.io/github/actions/workflow/status/barriagada666-collab/SISPRO-Proveedores/ci.yml?branch=main&label=CI&logo=github&style=for-the-badge&labelColor=24292f)](https://github.com/barriagada666-collab/SISPRO-Proveedores/actions/workflows/ci.yml) [![Versión](https://img.shields.io/badge/Versi%C3%B3n-v4.8.0-8b5cf6?style=for-the-badge&logoColor=white&labelColor=4c1d95)](https://github.com/barriagada666-collab/SISPRO-Proveedores/releases) [![.NET](https://img.shields.io/badge/.NET-10.0-512bd4?style=for-the-badge&logoColor=white&logo=dotnet&labelColor=2d1b69)](https://github.com/barriagada666-collab) [![WinForms](https://img.shields.io/badge/WinForms-84cc16?style=for-the-badge&labelColor=3f6212&logo=dotnet&logoColor=white)](https://github.com/barriagada666-collab) [![SQLite](https://img.shields.io/badge/SQLite-0d9488?style=for-the-badge&labelColor=115e59&logo=sqlite&logoColor=white)](https://github.com/barriagada666-collab) [![Inno Setup](https://img.shields.io/badge/Inno%20Setup-7.1.1-0891b2?style=for-the-badge&logoColor=white&labelColor=0e4f63)](https://github.com/barriagada666-collab) [![Plataformas](https://img.shields.io/badge/Plataformas-Windows%20x64%20%7C%20x86-f97316?style=for-the-badge&logoColor=white&labelColor=9a3412)](https://github.com/barriagada666-collab) [![Licencia](https://img.shields.io/badge/Licencia-MIT-ca8a04?style=for-the-badge&logoColor=white&logo=gnu&labelColor=713f12)](https://github.com/barriagada666-collab)

> **Cambiaso Hnos S.A.C. — Departamento Mantención (Placilla, Valparaíso)**  
> Aplicación de escritorio corporativa **Zero Dependencias** en **.NET 10 (`C# 14` WinForms · `net10.0-windows10.0.19041.0`)** nativa para **Windows x64 y x86** sobre **SQLite 3 (WAL)** + **CRUD Directo Microsoft Access (`.mdb` / `.accdb`)**, disponible tanto en **Instaladores Inno Setup 7 (ruta predeterminada `C:\temp\`)** como en **Ediciones Portables (`portable.mode`)**, con selección dinámica de columnas a exportar, ajuste completo de textos sin recortes (`.xlsx`, `.pdf`, `.docx`, `.csv`), 6 estados configurables de OT, bitácoras diarias redactadas y control RBAC estricto.

---

## Características Principales

- **CRUD Directo Microsoft Access (`.mdb` / `.accdb`) + Modo Dual en Proveedores (`v4.8.0`):** Alternancia instantánea en **Mantenedores → Proveedores** entre **SQLite SISPRO (`sispro.db`)** y **Access Directo (`.mdb`)** usando puente residente nativo de 32 bits (`Sispro.AccessWorker.exe`, `31.744`–`36.864` bytes, **63,0 ms** promedio en caliente vs `2.878,6 ms` legado = **45,7×**; y lectura de importación `ReadSnapshot` **7,1×** más rápida en `407,2 ms` sin PowerShell ni CSV temporales), parametrización OleDb `?`, liberación inmediata `.ldb` (`OLE DB Services=-4`), sincronización dual opcional hacia `sispro.db`, consulta/reasignación de OTs en `OT_PROV` y diálogo **Auditar / Sanear .mdb** con respaldo automático previo.
- **Panel de Control y Barra Superior Simplificada:** Barra superior derecha con **Cambiar usuario**, **Acerca de** (versión `4.8.0`, modo Instalado/Portable, ruta BD y carpeta de logs) y **Cerrar sesión**. Dashboard con 5 KPIs clicables, 3 gráficos vectoriales High-DPI (`es-CL`) y tabla de OTs recientes con clic derecho.
- **Trabajos Externos (`M1`) — Búsqueda CRUD Completa, Selección Dinámica de Columnas, Estados e Ingreso / Edición:** Barra CRUD completa (**Nuevo**, **Consultar**, **Editar**, **Eliminar**), **checkboxes vectoriales sobre encabezados de columna** + botón **`Campos (N/10)`** (incluyendo `Tipo OT` y `Ruta de Activo`), filtro por **Estado** (`Abierta`, `En Curso`, `Modificada`, `Terminada`, `Cerrada`, `Anulada`), acciones masivas por clic derecho, soporte Externa/Interna, visibilidad condicional de **Valor Neto**, fórmulas CSV seguras y exportación con ajuste completo multilínea en **Excel (`.xlsx`), PDF (`.pdf`), Word (`.docx`) y CSV (`.csv`)**.
- **Modo Portable Real + Diagnóstico (`AppRuntimePaths`, `AppLogger`, `AppErrorHandler`):** Detecta automáticamente `portable.mode` (o `--portable` / `SISPRO_PORTABLE=1`) aislando `Data\`, `Logs\` y `Temp\` dentro de la carpeta portable sin escribir en `%LOCALAPPDATA%`; bitácora diaria rotada cada 14 días con redacción automática de credenciales y tokens.
- **Mantenedores Centralizados (`M2`) e Importación `.mdb`:** 7 pestañas gobernadas por RBAC (`Proveedores`, `Solicitantes`, `Firmas`, `Árbol de Activos`, `Editor de Árbol`, `Configuración` con ruta Access `.mdb` y **Probar / Aplicar / Guardar**, y `Mi Clave`), con análisis comparativo `.mdb`, importación incremental, **Reescribir todo desde cero** y **Limpiar `sispro.db`** con respaldo en caliente previo.
- **Seguridad, Auditoría y Rendimiento SQLite:** `PBKDF2-HMAC-SHA256`, protección contra enumeración de cuentas inactivas, bloqueo pre-login en configuración sin sesión Administrador, carga batch sin consultas N+1, índices dedicados y sincronización en vivo (`SisproSyncHub` + `PRAGMA data_version`).

---

## Tecnologías y Arquitectura

| Capa | Proyecto | Tecnología | Responsabilidad |
|---|---|---|---|
| Dominio | `src/Sispro.Core` | `.NET 10` (`net10.0`) | Entidades, `AppMetadata`, `AppLogger`, DTOs (`AccessCrudDtos`), Enums, interfaces (`IAccessProviderGateway`), PBKDF2, presets RBAC y validadores. |
| Persistencia | `src/Sispro.Data` | `Microsoft.Data.Sqlite 10.0.15` + `SQLitePCLRaw.lib.e_sqlite3 2.1.14` | Esquema e índices SQLite WAL (`IX_OT_Estado_FechaDesc`, `IX_AuditLog_Modulo_FechaDesc`), `BackupTo` y 9 repositorios parametrizados con batching. |
| Negocio y Reportes | `src/Sispro.Services` | `ClosedXML 0.105.1` + `DocumentFormat.OpenXml 3.1.1` + `Windows.Data.Pdf` + `Sispro.AccessWorker.exe` (x86 `.NET Framework 4.x` del SO) | `AppRuntimePaths`, servicios RBAC transaccionales, `SystemConfigService`, `AccessProviderService`, `Jet32AccessProviderGateway`, `Jet32MdbTableReader`, `MdbImportService`, `SisproSyncHub`, exportadores `.xlsx`/`.pdf`/`.docx`/`.csv` e impresión. |
| Interfaz | `src/Sispro.UI` | WinForms `net10.0-windows10.0.19041.0` (`PerMonitorV2`, `win-x64` y `win-x86`) | Identidad Cambiaso (`#0A263C`, `#0E4163`, `#0089B6`, `#C8A977`), `AppErrorHandler`, fuentes cacheadas, 55 íconos Lucide, vistas duales SQLite/Access y diálogos seguros. |
| Pruebas | `tests/Sispro.Tests` | `xUnit` | **101 pruebas automatizadas** (Unit, Integration, Functional incl. Access Directo `.mdb`, `ReadSnapshot`, Portable/Logging/RBAC/Exportaciones, UI STA, Regression y Stress). |

---

## Descarga e Instalación (Zero Dependencias · Windows x64 y x86)

No requiere instalar .NET Runtime, Visual C++ Redistributable, Access Database Engine adicional ni Microsoft Office. Descargue la edición para su arquitectura desde [GitHub Releases](https://github.com/barriagada666-collab/SISPRO-Proveedores/releases):

| Paquete | Arquitectura | Archivo | Tamaño | SHA-256 |
|---|---|---|---:|---|
| **Instalador Inno Setup 7** (`C:\temp\`) | Windows **64 bits (`x64`)** | [`SISPRO_Setup_v4.8.0_win-x64.exe`](https://github.com/barriagada666-collab/SISPRO-Proveedores/releases/download/v4.8.0/SISPRO_Setup_v4.8.0_win-x64.exe) | `58.008.057` bytes | `5327d2f58bd61d8ef7ced9e1b4158dedbcde85cb845f45373532c3269fbb01e7` |
| **Instalador Inno Setup 7** (`C:\temp\`) | Windows **32 bits (`x86`)** | [`SISPRO_Setup_v4.8.0_win-x86.exe`](https://github.com/barriagada666-collab/SISPRO-Proveedores/releases/download/v4.8.0/SISPRO_Setup_v4.8.0_win-x86.exe) | `52.035.331` bytes | `02cb3361ea599f91316d46d8fb3ab5826f1deabea4b9d60da8aec7d6558f7335` |
| **Edición Portable (ZIP)** | Windows **64 bits (`x64`)** | [`SISPRO_Portable_v4.8.0_win-x64.zip`](https://github.com/barriagada666-collab/SISPRO-Proveedores/releases/download/v4.8.0/SISPRO_Portable_v4.8.0_win-x64.zip) | `88.570.830` bytes | `91e65f968ddfb74bf40eb25cdf893d2f7e764028e6a8a43641c850f4157c97ca` |
| **Edición Portable (ZIP)** | Windows **32 bits (`x86`)** | [`SISPRO_Portable_v4.8.0_win-x86.zip`](https://github.com/barriagada666-collab/SISPRO-Proveedores/releases/download/v4.8.0/SISPRO_Portable_v4.8.0_win-x86.zip) | `81.142.945` bytes | `55c42b6a85900697a59ab27e25422d470249ac2046da9abac4e09fc66144e7df` |
| **Checksums oficiales** | Ambas (`x64` / `x86`) | `checksums_sha256.txt` | — | Ver [docs/evidencias/v4.8.0/checksums_sha256.txt](docs/evidencias/v4.8.0/checksums_sha256.txt) y el adjunto en la Release |

- **Instaladores:** ruta predeterminada `C:\temp\` con validación automática de escritura; conservan íntegramente `Data\sispro.db` en actualizaciones y desinstalaciones.
- **Ediciones Portables:** descomprima en cualquier carpeta con permisos de escritura y ejecute `SISPRO.exe` (activado automáticamente por `portable.mode`; mantiene `Data\`, `Logs\` y `Temp\` dentro de la carpeta portable).

---

## Capturas de Pantalla

| Inicio / Splash | Panel de Control |
|---|---|
| ![Splash](docs/screenshots/00_splash.png) | ![Dashboard](docs/screenshots/02_dashboard.png) |

| Trabajos Externos (Ingreso OT) | Búsqueda y Columnas Dinámicas |
|---|---|
| ![Trabajos Externos](docs/screenshots/03_ordenes_trabajo.png) | ![Búsqueda Masiva](docs/screenshots/12_busqueda_ot_masiva.png) |

| Mantenedores (7 Pestañas) | Configuración y Modo Activo |
|---|---|
| ![Mantenedores](docs/screenshots/05_mantenedores.png) | ![Configuración](docs/screenshots/16_configuracion_sistema.png) |

| Consulta Completa de OT | Acerca de SISPRO |
|---|---|
| ![Consulta OT](docs/screenshots/18_consulta_ot.png) | ![Acerca de](docs/screenshots/17_acerca_de.png) |

| Usuarios y Grupos (RBAC) | Perfiles de Usuarios |
|---|---|
| ![Usuarios RBAC](docs/screenshots/06_usuarios_rbac.png) | ![Perfiles](docs/screenshots/14_perfiles_usuarios.png) |

| Importar Access (`.mdb`) | Auditoría por Módulo y Fechas |
|---|---|
| ![Importar Access MDB](docs/screenshots/15_importar_mdb.png) | ![Auditoría](docs/screenshots/08_auditoria_fechas.png) |

---

## Compilación y Empaquetado

```powershell
# Compilar Debug y Release en AnyCPU, x64 y x86 (0 errores, 0 advertencias)
dotnet build SISPRO.sln -c Debug --no-incremental
dotnet build SISPRO.sln -c Release --no-incremental

# Ejecutar las 101 pruebas automatizadas
dotnet test SISPRO.sln -c Release --no-build

# Publicar win-x64 y win-x86 Zero-Dep + Auditoría PE32+/PE32 + ZIPs Portables + Instaladores Inno Setup 7 + SHA-256
.\scripts\Build-Release.ps1
```

---

## Documentación, Trazabilidad y Evidencias

- [Auditoría Integral Access Directo (`.mdb`) y Benchmark `v4.8.0`](docs/AUDITORIA_ACCESS_DIRECTO_v4.8.0.md) · [Informe de Entrega `v4.8.0`](docs/INFORME_ENTREGA_v4.8.0.md) · [Checksums `v4.8.0`](docs/evidencias/v4.8.0/checksums_sha256.txt)
- [Matriz Total de Trazabilidad de Archivos (`Markdown`)](docs/MATRIZ_TRAZABILIDAD_ARCHIVOS.md) · [CSV](docs/MATRIZ_TRAZABILIDAD_ARCHIVOS.csv)
- [Mapa de Integración y Revisión](docs/MAPA_INTEGRACION_Y_REVISION.md) · [Informe Integral de Auditoría y Validación `v4.7.0`](INFORME_AUDITORIA_Y_VALIDACION_v4.7.0.md)
- [Informe de Entrega `v4.7.0`](docs/INFORME_ENTREGA_v4.7.0.md) · [`v4.6.3`](docs/INFORME_ENTREGA_v4.6.3.md) · [`v4.6.2`](docs/INFORME_ENTREGA_v4.6.2.md) · [`v4.6.1`](docs/INFORME_ENTREGA_v4.6.1.md) · [`v4.6.0`](docs/INFORME_ENTREGA_v4.6.0.md) · [`v4.5.0`](docs/INFORME_ENTREGA_v4.5.0.md) · [Base `v4.0.0`](docs/INFORME_FINAL_ENTREGA.md)
- [Historial de Cambios (`CHANGELOG.md`)](CHANGELOG.md) · [Arquitectura Técnica](docs/ARQUITECTURA_TECNICA.md) · [Manual Funcional](docs/MANUAL_FUNCIONAL.md) · [Reporte de Pruebas](docs/REPORTE_PRUEBAS.md) · [Guía de Compilación](docs/GUIA_COMPILACION.md) · [Guía de Despliegue](docs/GUIA_DESPLIEGUE.md)

---

## Créditos

Desarrollado para **Cambiaso Hnos S.A.C. — Departamento Mantención**, Placilla, Valparaíso, Chile.  
Licencia: [MIT](LICENSE).
