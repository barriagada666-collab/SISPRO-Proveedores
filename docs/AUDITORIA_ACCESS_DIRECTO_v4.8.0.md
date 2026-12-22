# Auditoría Integral Access (`.mdb`), Arquitectura Dual y Optimización — SISPRO v4.8.0

**Fecha:** 22-12-2026  
**Rama:** `feat/access-providers-crud` (base estable `main@1d6a32e` — `v4.7.0`)  
**Alcance:** Diagnóstico completo de arquitectura OLEDB x64/x86, esquema y datos de `OT_PROV.mdb`, reparación/integración CRUD directo para Proveedores, saneamiento guiado con respaldo automático previo y optimización de puente de datos.

---

## 1. Hallazgos Técnicos de Auditoría (Solo Lectura sobre Producción)

### 1.1 Entorno OLEDB / ODBC del Sistema (`win-x64` vs `SysWOW64`)
- **`win-x64` (64 bits):** No posee ningún controlador OLEDB para archivos `.mdb`/`.accdb` (solo `SQLOLEDB`, `MSDataShape`, `ADsDSOObject`, `Windows Search Data Source`, `MSDASQL`).
- **`SysWOW64` (32 bits):** Dispone de `Microsoft.Jet.OLEDB.4.0`, `Microsoft.ACE.OLEDB.12.0`, `Microsoft.ACE.OLEDB.16.0` y controladores ODBC x86 para Access.
- **Implicación arquitectónica:** Dado que SISPRO distribuye binarios autocontenidos `win-x64`, todo acceso OLEDB debe ejecutarse mediante un subproceso puente nativo de 32 bits.

### 1.2 Origen del Fallo en Código Legado VB6 (`C:\Temp\Proveedores`)
- El proyecto legado apunta vía `dbacceso.ini` a `\\fileserverp\COMUNES\PLANTA PE\MANTENCION\BD\Proveedores\OT_PROV.mdb`.
- En `C:\Temp\Proveedores\frm_prov.frm`, los procedimientos históricos de carga/formato de grilla y guardado (`cargar_grilla`, `formateo_grilla`, eventos CRUD) quedaron comentados en el código fuente, dejando únicamente `Form_Load()` vacío.

### 1.3 Esquema Real y Reglas de Integridad en `OT_PROV.mdb`
| Tabla | Registros | Columnas Clave / Restricciones Reales | Riesgo Detectado |
|---|---:|---|---|
| `Proveedores` | `214` | `id_prov` (`Int32`, **NO AutoIncrement**, rango `1..216`, huecos `28, 49`); PK compuesta `(id_prov, nom_prov)`; `nom_prov` (`50`), `dir_prov` (`100`), `fono_prov` (`50`), `fax_prov` (`50`), `mail_prov` (`50`). | Varios registros ya tocan `50/50` caracteres; `id_prov` requiere cálculo atómico `MAX+1`. |
| `OT_PROV` | `7.285` | FK declaradas en esquema con `UPD=NO ACTION, DEL=NO ACTION` sin bloqueo efectivo al eliminar proveedor en Jet directo. | Jet permite borrar `Proveedores` con OTs y huérfanos silenciosos si no lo impide la app. |
| `Detalle_ot` | `7.803` | `Id_Det`, `id_ot`, `cantidad_det`, `detalle_ot`, `Estado_det`. | `0` huérfanos respecto a `OT_PROV`. |
| `Solicitante` | `9` | `id_sol`, `alias`, `nombre_sol`, `ape_pat_sol`, `ape_mat_sol`, `fono_sol`, `mail_sol`. | Compatible con consulta `Ver OTs`. |

### 1.4 Anomalías Reales Detectadas en Datos de `OT_PROV.mdb`
1. **Proveedor duplicado por nombre:** `BATERIAS TUBULAR S.A` aparece con `id_prov = 140` (`15` OTs) e `id_prov = 191` (`0` OTs).
2. **Fila corrupta en `OT_PROV`:** `1` registro con `id_ot = 0`, `id_prov = 0` y `n_ot = 0`.
3. **Correos heredados no estándar:** `19` registros en `Proveedores.mail_prov` contienen múltiples correos separados por coma, anotaciones de contacto o URLs (p. ej. `id_prov = 32, 82, 83, 93, 175`). Si se validaran estrictamente al guardar teléfono/dirección, bloquearían la edición.
4. **Folios `n_ot` históricos repetidos:** `30` valores de `n_ot` aparecen en más de una fila histórica (únicamente informativo en auditoría).
5. **Restricción crítica protegida:** `OT_PROV.mdb` original en disco no fue alterado automáticamente durante la auditoría; se dejó en manos del usuario mediante respaldo previo y el diálogo **Auditar / Sanear .mdb**.

---

## 2. Solución Implementada y Optimización (`v4.8.0`)

### 2.1 Puente Residente x86 Zero-Dependencias (`Sispro.AccessWorker.exe`)
- Compilado directamente en MSBuild contra `.NET Framework v4.0.30319` integrado en Windows 10/11 (`/platform:x86`, tamaño final **`31.744` bytes**) mediante `RoslynCodeTaskFactory` sin invocar `cmd.exe`.
- Comunicación persistente vía `stdin`/`stdout` UTF-8 JSON con consultas `OleDbCommand` parametrizadas posicionalmente (`?`) y `OLE DB Services=-4` + reintentos ante bloqueo transitorio `.ldb`, liberando archivos y bloqueos de red al término de cada operación.

### 2.2 Benchmark Empírico Medido sobre `OT_PROV.mdb` (`214` Proveedores / `7.285` OTs)
| Mecanismo | Operación | Latencia Medida | Mejora |
|---|---|---:|---:|
| Puente legado `Jet32MdbTableReader` (PowerShell + 4 CSV en disco) | Lectura snapshot completo | `2.878,6 ms` | Línea base (`1×`) |
| Nuevo `Jet32AccessProviderGateway` (primer arranque en frío x86) | Consulta `Proveedores` + `GROUP BY OT_PROV` | `477,0 ms` | **`6,0×`** más rápido |
| Nuevo `Jet32AccessProviderGateway` (promedio 5 llamadas en caliente) | Consulta `Proveedores` + `GROUP BY OT_PROV` | **`63,0 ms`** (`61,1..64,8 ms`) | **`45,7×`** más rápido |
| Nuevo `Jet32MdbTableReader.ReadSnapshot` (tubería JSON en memoria) | Lectura snapshot completo 4 tablas (`15.310` filas, sin CSV ni PowerShell) | **`407,2 ms`** caliente (`999,5 ms` frío) | **`7,1×`** más rápido |

### 2.3 Integración Dual UI + Seguridad + Saneamiento
- **`Mantenedores → Proveedores`:** Selector instantáneo entre **SQLite SISPRO (`sispro.db`)** y **Access Directo (`.mdb`)** manteniendo las 7 pestañas corporativas intactas.
- **Protección de integridad:** Verificación previa de `MAX(nom_prov)=50`, `dir_prov=100`, `fono/fax/mail=50`, conflictos de concurrencia (`ConcurrencyConflictException` sobre `(id_prov, nom_prov)`), prohibición de eliminar proveedores con OTs activas en `OT_PROV`, respaldo automático previo `.mdb` en eliminación/reasignación/saneamiento y sincronización dual opcional con `sispro.db`.
- **RBAC:** Lectura/edición autorizada por `MenuMantenedor` o `Administrador`; eliminar, reasignar OTs, respaldar `.mdb`, cambiar ruta global y sanear anomalías requieren perfil `Administrador`.

---

## 3. Procedimiento de Respaldo y Recuperación
1. Respaldo de línea base creado antes de la intervención en carpeta de artefactos (`OT_PROV.mdb.bak` SHA-256 `8748F95712DD2DAA5E3ECA51A4146F6956FF4F39DCAFD593A37750D0C607A379`, `sispro.db.bak` SHA-256 `F4123E08623EB1DDA8DAAE53073C26D764A525C577B5774A74268C4D47809654`).
2. Cada eliminación, reasignación de OTs o saneamiento genera automáticamente una copia fechada en `backups\access\` (dentro de `LocalAppData\Cambiaso\SISPRO` o `Data\` en edición portable).
3. La rama estable anterior (`main`, tag `v4.7.0`) permanece intacta en Git y GitHub Releases.
