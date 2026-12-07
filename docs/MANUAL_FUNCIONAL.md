# Manual Funcional de Usuario — SISPRO v4.7.0

## 1. Modos de Ejecución y Acceso al Sistema

- **Edición Instalada (ruta predeterminada `C:\temp\`):** Ejecute **SISPRO** desde el Menú Inicio o acceso directo. Los datos se alojan por defecto en `%LOCALAPPDATA%\Cambiaso\SISPRO\sispro.db` (modificable en Configuración).
- **Edición Portable (`portable.mode`):** Descomprima el ZIP oficial y ejecute `SISPRO.exe`. Todos los datos (`Data\sispro.db`), configuración (`Data\settings.json`), logs (`Logs\`) y temporales (`Temp\`) se guardan dentro de la carpeta portable sin requerir instalación ni permisos de administrador.
- **Inicio de Sesión:**
  1. Ingrese su **Usuario (Alias)** y **Contraseña** (`PBKDF2-HMAC-SHA256`).
  2. Si la cuenta requiere cambio obligatorio en el primer ingreso (`debe_cambiar_clave = 1`), se abrirá automáticamente la ventana de cambio de contraseña.
  3. Tras **5 intentos fallidos consecutivos**, el sistema aplica un bloqueo temporal de 30 segundos.
  4. El botón **Config.** antes de ingresar permite consultar los parámetros activos; cambios administrativos de BD o respaldo requieren perfil **Administrador** autenticado (salvo modo de recuperación cuando el archivo `.db` no existe).

---

## 2. Panel de Control y Analítica (`Inicio / Analítica`)

- **Banner Hero Principal**: acceso directo al botón dorado **Nueva OT Externa**, **Buscar OTs** y **Actualizar Panel**.
- **KPIs Interactivos (5 tarjetas clicables)**: **OTs Externas**, **Proveedores**, **Activos Reales**, **OTs Año 2026** y **Solicitantes / Firmas**.
- **Gráficas vectoriales en vivo**: Evolución Anual de OTs, Distribución por Planta y Top 6 Proveedores con formato numérico chileno (`es-CL`).
- **Tabla reciente**: muestra **Valor Neto** y **Firmas**; doble clic edita la orden y **clic derecho → Visualizar OT (Vista Previa)** o **Cambiar estado** actúa al instante según permisos RBAC.

---

## 3. Módulo Trabajos Externos — Órdenes de Trabajo (`M1`)

### 3.1 Ingreso / Edición de OT
1. Presione **Siguiente N°** o ingrese un correlativo manual.
2. Seleccione tipo (**Externa** o **Interna**), **Fecha**, **Proveedor**, **Solicitado por**, **Estado** (`Abierta`, `En Curso`, `Modificada`, `Terminada`, `Cerrada`, `Anulada`) y el nodo destino en el **Árbol de Activos (10 niveles)**.
3. Agregue uno o más ítems (Cantidad y Descripción), complete opcionalmente **Observación**, **Valor Neto ($)** y marque o desmarque **Mostrar valor neto en OT externa**.
4. En **Firmas al Pie**, marque las casillas deseadas (**Jefatura**, **Técnico**, **Supervisor**) y seleccione los firmantes.
5. Presione **Guardar OT**, **Guardar y Exportar** o **Vista Previa** directa desde la ficha. Al presionar **Limpiar**, el catálogo restaura automáticamente proveedores, solicitantes o firmantes históricos temporales.

### 3.2 Búsqueda de OT, Selección Dinámica de Columnas y Exportación Multiformato
- Filtre por período, rango de fechas, proveedor, solicitante, estado, palabra clave/N° OT o rama del árbol.
- Marque o desmarque directamente las casillas sobre los **encabezados de columna** (o desde el botón rápido **`Campos (N/10)`**) para seleccionar exactamente qué campos incluir al exportar (`N° OT`, `Fecha`, `Proveedor`, `Solicitante`, `Cant.`, `Detalle`, `Obs.`, `Valor Neto`, `Estado`, `Firmas`, más los opcionales `Tipo OT` y `Ruta de Activo`), sin interferir con el ordenamiento por título.
- Seleccione una o múltiples OTs mediante las casillas de la izquierda y exporte mediante **Exportar seleccionadas** o **Exportar Lista** en **Excel (`.xlsx`)**, **PDF (`.pdf`)**, **Word (`.docx`)** o **CSV (`.csv`)** con ajuste completo multilínea de textos.
- Con **clic derecho** sobre filas seleccionadas puede cambiar estado (individual o masivo), abrir Vista Previa, editar o eliminar.

---

## 4. Módulo Mantenedores (`M2`), Configuración e Importación `.mdb`

Los mantenedores centralizan **Proveedores**, **Solicitantes**, **Firmas**, **Árbol de Activos**, **Editor de Árbol** (Administrador), **Configuración** (Administrador) y **Mi Clave** (todos los usuarios; admite guardar presionando `Enter`).

### 4.1 Importar y Actualizar desde Microsoft Access (`.mdb`) (Exclusivo Administrador)
Accesible desde **Mantenedores → Proveedores → `Importar MDB`** o **Configuración → `Importar MDB`**:
1. Seleccione un archivo `.mdb` / `.accdb` y presione **Analizar MDB** para inspeccionar KPIs y diferencias sin modificar la base.
2. Elija actualización incremental, **Reescribir todo desde cero** o **Limpiar `sispro.db`** (conservando Usuarios, Perfiles, Grupos, Activos, Configuración y Auditoría), manteniendo activado el respaldo automático previo en caliente.

---

## 5. Editor de Árbol de Activos, Usuarios, Auditoría y Soporte Diagnóstico

- **Editor de Árbol de Activos (Administrador):** gestión jerárquica de hasta **10 niveles**, prevención de ciclos, desactivación en cascada, **Normalizar Niveles** y **Exportar Rama** en los 4 formatos.
- **Usuarios, Perfiles y Grupos (Administrador):** CRUD completo de usuarios, integración directa de `Solicitante OT` + Firma Digital (`PNG`/`JPG`/`PDF`), gestión Drag & Drop de grupos, acciones masivas seguras y perfiles personalizados (`ID >= 5`).
- **Auditoría, Logs y Acerca de:** consulta filtrable por texto, rango de fechas y módulo; registro automático en `Logs\sispro_YYYY-MM-DD.log` (visible desde **Configuración** y **Acerca de**, junto con el modo de ejecución y ruta activa de BD).
