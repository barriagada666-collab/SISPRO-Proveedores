# Guía de Despliegue, Edición Portable, Actualización y Respaldo — SISPRO v4.7.0

## 1. Requisitos del Equipo de Producción

- **Sistema Operativo**: Windows 10 (19041 / 2004+) o Windows 11 de 64 bits (`x64`).
- **Memoria RAM**: mínimo 2 GB (recomendado 4 GB).
- **Espacio en disco**: 250 MB libres para aplicación + espacio para respaldos de base de datos.
- **Dependencias externas**: **Ninguna (Zero Dependencias)**. Ambos paquetes incluyen el runtime `.NET 10`, motor nativo SQLite `e_sqlite3`, OpenXML, generación PDF vectorial y librerías WinForms autocontenidas sin requerir .NET Desktop Runtime, VC++ Redistributable ni Microsoft Office.

---

## 2. Opciones de Distribución e Integridad (`SHA-256`)

Verifique ambos artefactos contra `checksums_sha256.txt`:

| Artefacto | Uso Recomendado | Tamaño | SHA-256 |
|---|---|---:|---|
| `SISPRO_Setup_v4.7.0_win-x64.exe` | Instalación corporativa estándar (`C:\temp\`) | `57.989.626` bytes | `3efc2287d9b9c6c2a10c3aaf7993967e7f687cdd65e88f940a9f88a38e630404` |
| `SISPRO_Portable_v4.7.0_win-x64.zip` | Ejecución portátil autocontenida sin instalador | `88.473.771` bytes | `4ea916ed28eda3efa2004a298b7f25f181e502455f4eaecaa5f6eeb0ef05c18d` |

```powershell
Get-FileHash SISPRO_Setup_v4.7.0_win-x64.exe -Algorithm SHA256
Get-FileHash SISPRO_Portable_v4.7.0_win-x64.zip -Algorithm SHA256
```

---

## 3. Instalación con Asistente (Inno Setup `7.1.1`)

### Instalación Interactiva
1. Ejecute `SISPRO_Setup_v4.7.0_win-x64.exe`.
2. **Ruta predeterminada:** `C:\temp\` (modificable durante el asistente; valida automáticamente creación y permisos de escritura antes de instalar).
3. El instalador excluye `portable.mode` y conserva su base de datos `Data\sispro.db` en futuras actualizaciones.

### Instalación Desatendida (Despliegue Masivo)
```powershell
.\SISPRO_Setup_v4.7.0_win-x64.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /DIR="C:\temp"
```

---

## 4. Despliegue en Modo Portable Zero Dependencias (ZIP)

1. Descomprima `SISPRO_Portable_v4.7.0_win-x64.zip` en una carpeta con permisos de escritura (ejemplo `C:\temp\SISPRO_Portable\` o unidad USB).
2. Verifique la presencia del archivo marcador `portable.mode` junto a `SISPRO.exe` (revise también `LEEME.txt`).
3. Ejecute `SISPRO.exe`:
   - Base de datos: `.\Data\sispro.db`
   - Configuración local: `.\Data\settings.json`
   - Logs diarios (retención 14 días): `.\Logs\sispro_YYYY-MM-DD.log`
   - Temporales de sesión: `.\Temp\`
   - **Garantía de aislamiento:** no escribe en `%LOCALAPPDATA%\Cambiaso\SISPRO` ni requiere permisos administrativos.

---

## 5. Ubicación de Datos, Red Compartida e Importación `.mdb`

- En **Modo Instalado**: `%LOCALAPPDATA%\Cambiaso\SISPRO\sispro.db`, `settings.json`, `Logs\` y respaldos `backups\sispro_pre_mdb_*.db`.
- Para operar con una base SQLite compartida en red local: abra como Administrador **Mantenedores → Configuración → Examinar → Probar / Aplicar / Guardar**.
- Para actualizar desde Access (`.mdb`): como Administrador, abra **Mantenedores → Proveedores → `Importar MDB`** (o **Configuración → `Importar MDB`**) → **Analizar MDB** → **Actualizar BD desde MDB**.

---

## 6. Actualización y Desinstalación Segura

1. Cierre todas las instancias de `SISPRO.exe`.
2. Ejecute `SISPRO_Setup_v4.7.0_win-x64.exe` sobre la carpeta existente: el instalador actualiza los binarios y **preserva intacta `Data\sispro.db`** (`Flags: onlyifdoesntexist uninsneveruninstall`).
3. Para desinstalar desde línea de comandos:
   ```powershell
   & "<RutaInstalacion>\unins000.exe" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
   ```
   Tanto `Data\sispro.db` como `%LOCALAPPDATA%\Cambiaso\SISPRO\sispro.db` permanecen resguardadas.
