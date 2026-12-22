using Sispro.Core.Diagnostics;
using Sispro.Core.Dtos;
using Sispro.Core.Entities;
using Sispro.Core.Enums;
using Sispro.Core.Interfaces;
using Sispro.Core.Validation;

namespace Sispro.Services;

/// <summary>
/// Servicio empresarial de CRUD directo, auditoría de integridad y saneamiento controlado sobre
/// bases Microsoft Access (.mdb / .accdb) para el catálogo de Proveedores y sus órdenes OT_PROV,
/// con respaldo automático previo, control RBAC, bitácora auditada y sincronización dual opcional con sispro.db.
/// </summary>
public sealed class AccessProviderService(
    IAccessProviderGateway gateway,
    IProviderRepository sqliteProviders,
    IAuditRepository audit,
    SisproSyncHub? syncHub = null,
    IUserRepository? users = null)
{
    public bool IsAdministrator(UserSession? session) => AuthService.IsAdministrator(session, users);

    public static string ResolveDefaultAccessDatabasePath(string? configuredPath = null)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            string trimmed = configuredPath.Trim();
            if (File.Exists(trimmed))
            {
                return trimmed;
            }
        }

        string baseDir = AppRuntimePaths.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "OT_PROV.mdb"),
            Path.Combine(baseDir, "Data", "OT_PROV.mdb"),
            Path.Combine(AppRuntimePaths.DataDirectory, "OT_PROV.mdb"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "OT_PROV.mdb")),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "data", "legacy", "OT_PROV.mdb"))
        ];

        foreach (string c in candidates)
        {
            if (File.Exists(c))
            {
                return c;
            }
        }

        return configuredPath?.Trim() ?? string.Empty;
    }

    public static string? ValidateAccessPathFormat(string? mdbPath)
    {
        if (string.IsNullOrWhiteSpace(mdbPath))
        {
            return "Debe especificar la ruta del archivo Microsoft Access (.mdb o .accdb).";
        }

        string ext = Path.GetExtension(mdbPath.Trim());
        if (!string.Equals(ext, ".mdb", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(ext, ".accdb", StringComparison.OrdinalIgnoreCase))
        {
            return "El archivo Access debe tener extensión .mdb o .accdb.";
        }

        return null;
    }

    public AccessProviderQueryResult QueryProviders(UserSession session, string mdbPath, string? filter = null)
    {
        AuthService.EnsurePermission(session, p => p.MenuMantenedor || IsAdministrator(session), "Consultar proveedores en Access (.mdb)");
        string normalized = RequireValidExistingMdb(mdbPath);
        return gateway.QueryProviders(normalized, filter);
    }

    public AccessHealthReport InspectHealth(UserSession session, string mdbPath)
    {
        AuthService.EnsurePermission(session, p => p.MenuMantenedor || IsAdministrator(session), "Auditar integridad de base Access (.mdb)");
        string normalized = RequireValidExistingMdb(mdbPath);
        return gateway.InspectHealth(normalized);
    }

    public IReadOnlyList<AccessWorkOrderSummary> GetProviderWorkOrders(UserSession session, string mdbPath, int idProv, int maxRows = 250)
    {
        AuthService.EnsurePermission(session, p => p.MenuMantenedor || IsAdministrator(session), "Consultar OTs de proveedor en Access (.mdb)");
        if (idProv <= 0)
        {
            return [];
        }

        string normalized = RequireValidExistingMdb(mdbPath);
        return gateway.GetProviderWorkOrders(normalized, idProv, maxRows);
    }

    public AccessProviderSaveResult SaveProvider(UserSession session, string mdbPath, AccessProviderSaveRequest request)
    {
        AuthService.EnsurePermission(session, p => p.MenuMantenedor || IsAdministrator(session), "Guardar proveedor en Access (.mdb)");
        string normalizedPath = RequireValidExistingMdb(mdbPath);

        string nombre = (request.Nombre ?? string.Empty).Trim();
        string direccion = (request.Direccion ?? string.Empty).Trim();
        string telefono = (request.Telefono ?? string.Empty).Trim();
        string fax = (request.Fax ?? string.Empty).Trim();
        string correo = (request.Correo ?? string.Empty).Trim();

        ValidateFieldLength("Nombre del proveedor", nombre, AccessProviderSchemaLimits.MaxNombre, required: true);
        ValidateFieldLength("Dirección", direccion, AccessProviderSchemaLimits.MaxDireccion, required: false);
        ValidateFieldLength("Teléfono", telefono, AccessProviderSchemaLimits.MaxTelefono, required: false);
        ValidateFieldLength("Fax", fax, AccessProviderSchemaLimits.MaxFax, required: false);
        ValidateFieldLength("Correo electrónico", correo, AccessProviderSchemaLimits.MaxCorreo, required: false);

        List<string> warnings = [];
        bool nonStandardEmail = !DomainValidator.IsValidEmailOrEmpty(correo);
        if (nonStandardEmail)
        {
            if (!request.AllowLegacyNonStandardEmail)
            {
                throw new ArgumentException(
                    "El correo electrónico del proveedor no tiene un formato estándar (ejemplo@dominio.cl). " +
                    "Corríjalo o habilite 'Permitir correo no estándar' si corresponde a un valor heredado.");
            }

            warnings.Add($"Se guardó un formato de correo heredado no estándar en mail_prov ('{correo}').");
        }

        string? backupPath = null;
        if (request.CreateBackupBeforeWrite)
        {
            backupPath = CreateMdbBackupInternal(normalizedPath, request.IdProv == 0 ? "pre_create" : "pre_edit");
        }

        AccessProviderSaveRequest normalizedRequest = new()
        {
            IdProv = request.IdProv,
            OriginalNombre = request.OriginalNombre,
            Nombre = nombre,
            Direccion = direccion,
            Telefono = telefono,
            Fax = fax,
            Correo = correo,
            AllowLegacyNonStandardEmail = request.AllowLegacyNonStandardEmail,
            SyncToSqlite = request.SyncToSqlite,
            CreateBackupBeforeWrite = request.CreateBackupBeforeWrite
        };

        bool createdNew = request.IdProv <= 0;
        AccessProviderRecord saved = createdNew
            ? gateway.CreateProvider(normalizedPath, normalizedRequest)
            : gateway.UpdateProvider(normalizedPath, normalizedRequest);

        bool syncedSqlite = false;
        int? sqliteId = null;
        if (request.SyncToSqlite)
        {
            (syncedSqlite, sqliteId) = SyncProviderUpsertToSqlite(saved, request.OriginalNombre);
        }

        string auditAction = createdNew ? "ACCESS_CREAR_PROVEEDOR" : "ACCESS_MODIFICAR_PROVEEDOR";
        string syncNote = syncedSqlite ? $" · Sincronizado con sispro.db (ID SQLite #{sqliteId})" : string.Empty;
        audit.Log(
            session.Usuario.AliasUsuario,
            "Mantenedores",
            auditAction,
            $"Access '{Path.GetFileName(normalizedPath)}': Proveedor '{saved.Nombre}' (ID Access #{saved.IdProv}) {(createdNew ? "creado" : "actualizado")}.{syncNote}");

        AppLogger.Info("AccessDirecto", $"{auditAction} -> ID={saved.IdProv}, Nombre='{saved.Nombre}', MDB='{normalizedPath}'");
        if (syncedSqlite)
        {
            syncHub?.Publish(DataChangeKind.Catalogs | DataChangeKind.Audit, auditAction);
        }
        else
        {
            syncHub?.Publish(DataChangeKind.Audit, auditAction);
        }

        return new AccessProviderSaveResult
        {
            Record = saved,
            CreatedNew = createdNew,
            SyncedToSqlite = syncedSqlite,
            SqliteProviderId = sqliteId,
            BackupPath = backupPath,
            Warnings = warnings
        };
    }

    public string DeleteProvider(
        UserSession session,
        string mdbPath,
        int idProv,
        string originalNombre,
        bool syncToSqlite = true,
        bool createBackup = true)
    {
        AuthService.EnsureAdministrator(session, users, audit, "Access Directo (.mdb)", "Eliminar proveedor en Access (.mdb)");
        string normalizedPath = RequireValidExistingMdb(mdbPath);
        if (idProv <= 0)
        {
            throw new ArgumentException("Debe seleccionar un proveedor válido en Access para eliminar.");
        }

        string backupPath = createBackup
            ? CreateMdbBackupInternal(normalizedPath, $"pre_del_{idProv}")
            : string.Empty;

        gateway.DeleteProvider(normalizedPath, idProv, originalNombre);

        bool sqliteDeleted = false;
        if (syncToSqlite && !string.IsNullOrWhiteSpace(originalNombre))
        {
            Provider? sqliteMatch = sqliteProviders.GetByName(originalNombre.Trim());
            if (sqliteMatch is not null && sqliteProviders.CountWorkOrders(sqliteMatch.IdProv) == 0)
            {
                sqliteProviders.Delete(sqliteMatch.IdProv);
                sqliteDeleted = true;
            }
        }

        audit.Log(
            session.Usuario.AliasUsuario,
            "Mantenedores",
            "ACCESS_ELIMINAR_PROVEEDOR",
            $"Access '{Path.GetFileName(normalizedPath)}': Proveedor '{originalNombre.Trim()}' (ID #{idProv}) eliminado." +
            (sqliteDeleted ? " También eliminado en sispro.db." : string.Empty));

        AppLogger.Info("AccessDirecto", $"ACCESS_ELIMINAR_PROVEEDOR -> ID={idProv}, Nombre='{originalNombre}', MDB='{normalizedPath}'");
        syncHub?.Publish(sqliteDeleted ? DataChangeKind.Catalogs | DataChangeKind.Audit : DataChangeKind.Audit, "ACCESS_ELIMINAR_PROVEEDOR");
        return backupPath;
    }

    public (int ReassignedCount, string BackupPath) ReassignWorkOrders(
        UserSession session,
        string mdbPath,
        int sourceIdProv,
        int targetIdProv,
        bool syncToSqlite = true,
        bool createBackup = true)
    {
        AuthService.EnsureAdministrator(session, users, audit, "Access Directo (.mdb)", "Reasignar OTs entre proveedores en Access (.mdb)");
        string normalizedPath = RequireValidExistingMdb(mdbPath);

        string backupPath = createBackup
            ? CreateMdbBackupInternal(normalizedPath, $"pre_reasign_{sourceIdProv}_a_{targetIdProv}")
            : string.Empty;

        AccessProviderQueryResult before = gateway.QueryProviders(normalizedPath);
        AccessProviderRecord? srcRec = before.Providers.FirstOrDefault(p => p.IdProv == sourceIdProv);
        AccessProviderRecord? dstRec = before.Providers.FirstOrDefault(p => p.IdProv == targetIdProv);

        int count = gateway.ReassignWorkOrders(normalizedPath, sourceIdProv, targetIdProv);

        if (syncToSqlite && srcRec is not null && dstRec is not null)
        {
            Provider? sqliteSrc = sqliteProviders.GetByName(srcRec.Nombre);
            Provider? sqliteDst = sqliteProviders.GetByName(dstRec.Nombre);
            if (sqliteSrc is not null && sqliteDst is not null && sqliteSrc.IdProv != sqliteDst.IdProv)
            {
                sqliteProviders.ReassignWorkOrders([sqliteSrc.IdProv], sqliteDst.IdProv);
            }
        }

        audit.Log(
            session.Usuario.AliasUsuario,
            "Mantenedores",
            "ACCESS_REASIGNAR_OTS",
            $"Access '{Path.GetFileName(normalizedPath)}': {count} OT(s) reasignadas de proveedor ID #{sourceIdProv} hacia ID #{targetIdProv}.");

        AppLogger.Info("AccessDirecto", $"ACCESS_REASIGNAR_OTS -> {count} OTs de {sourceIdProv} a {targetIdProv}");
        syncHub?.Publish(DataChangeKind.WorkOrders | DataChangeKind.Catalogs | DataChangeKind.Audit, "ACCESS_REASIGNAR_OTS");
        return (count, backupPath);
    }

    public AccessSanitizeResult SanitizeDatabase(UserSession session, string mdbPath, AccessSanitizeOptions options)
    {
        AuthService.EnsureAdministrator(session, users, audit, "Access Directo (.mdb)", "Sanear anomalías en Access (.mdb)");
        string normalizedPath = RequireValidExistingMdb(mdbPath);

        AccessHealthReport healthBefore = gateway.InspectHealth(normalizedPath);
        string? backupPath = options.CreateBackupBeforeApply
            ? CreateMdbBackupInternal(normalizedPath, "pre_saneamiento")
            : null;

        AccessSanitizeResult rawResult = gateway.SanitizeDatabase(normalizedPath, options);

        bool syncedSqlite = false;
        if (options.SyncToSqlite && rawResult.TotalChanges > 0)
        {
            AccessProviderQueryResult after = gateway.QueryProviders(normalizedPath);
            foreach (AccessProviderRecord rec in after.Providers)
            {
                SyncProviderUpsertToSqlite(rec, rec.Nombre);
            }

            foreach (AccessDuplicateGroup dupGrp in healthBefore.DuplicateProviders)
            {
                Provider? suffixed = sqliteProviders.GetByName($"{dupGrp.NormalizedName} (2)");
                if (suffixed is not null && sqliteProviders.CountWorkOrders(suffixed.IdProv) == 0)
                {
                    sqliteProviders.Delete(suffixed.IdProv);
                }
            }

            syncedSqlite = true;
        }

        AccessSanitizeResult finalResult = new()
        {
            MdbPath = normalizedPath,
            BackupPath = backupPath,
            MergedDuplicateProviders = rawResult.MergedDuplicateProviders,
            ReassignedWorkOrders = rawResult.ReassignedWorkOrders,
            RemovedCorruptOtRows = rawResult.RemovedCorruptOtRows,
            TrimmedProviderRows = rawResult.TrimmedProviderRows,
            SyncedToSqlite = syncedSqlite,
            Actions = rawResult.Actions
        };

        audit.Log(
            session.Usuario.AliasUsuario,
            "Mantenedores",
            "ACCESS_SANEAR_MDB",
            $"Access '{Path.GetFileName(normalizedPath)}': {finalResult.BuildSummaryText()}");

        AppLogger.Info("AccessDirecto", $"ACCESS_SANEAR_MDB -> {finalResult.BuildSummaryText()}");
        syncHub?.Publish(
            syncedSqlite ? DataChangeKind.Catalogs | DataChangeKind.Audit : DataChangeKind.Audit,
            "ACCESS_SANEAR_MDB");

        return finalResult;
    }

    public string CreateManualBackup(UserSession session, string mdbPath, string? targetPath = null)
    {
        AuthService.EnsureAdministrator(session, users, audit, "Access Directo (.mdb)", "Respaldar archivo Access (.mdb)");
        string normalizedPath = RequireValidExistingMdb(mdbPath);
        string dest = string.IsNullOrWhiteSpace(targetPath)
            ? CreateMdbBackupInternal(normalizedPath, "manual")
            : CopyBackupToExplicitPath(normalizedPath, targetPath);

        audit.Log(
            session.Usuario.AliasUsuario,
            "Mantenedores",
            "ACCESS_RESPALDO_MDB",
            $"Respaldo de '{Path.GetFileName(normalizedPath)}' guardado en '{dest}'.");

        AppLogger.Info("AccessDirecto", $"ACCESS_RESPALDO_MDB -> '{dest}'");
        syncHub?.Publish(DataChangeKind.Audit, "ACCESS_RESPALDO_MDB");
        return dest;
    }

    private (bool Synced, int? SqliteId) SyncProviderUpsertToSqlite(AccessProviderRecord saved, string? originalNombre)
    {
        Provider? match = sqliteProviders.GetByName(saved.Nombre);
        if (match is null && !string.IsNullOrWhiteSpace(originalNombre) &&
            !string.Equals(originalNombre.Trim(), saved.Nombre, StringComparison.OrdinalIgnoreCase))
        {
            match = sqliteProviders.GetByName(originalNombre.Trim());
        }

        if (match is null)
        {
            int newId = sqliteProviders.Create(new Provider
            {
                Nombre = saved.Nombre,
                Direccion = saved.Direccion,
                Telefono = saved.Telefono,
                Fax = saved.Fax,
                Correo = saved.Correo,
                Activo = true
            });
            return (true, newId);
        }

        match.Nombre = saved.Nombre;
        match.Direccion = saved.Direccion;
        match.Telefono = saved.Telefono;
        match.Fax = saved.Fax;
        match.Correo = saved.Correo;
        sqliteProviders.Update(match);
        return (true, match.IdProv);
    }

    private static string RequireValidExistingMdb(string mdbPath)
    {
        string? formatError = ValidateAccessPathFormat(mdbPath);
        if (formatError is not null)
        {
            throw new ArgumentException(formatError);
        }

        string fullPath = Path.GetFullPath(mdbPath.Trim());
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"No se encontró la base de datos Access en '{fullPath}'.", fullPath);
        }

        return fullPath;
    }

    private static void ValidateFieldLength(string fieldLabel, string value, int maxLen, bool required)
    {
        if (required && string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"El campo '{fieldLabel}' es obligatorio.");
        }

        if (value.Length > maxLen)
        {
            throw new ArgumentException(
                $"El campo '{fieldLabel}' excede el máximo de {maxLen} caracteres permitido en Access (actual: {value.Length}).");
        }
    }

    private static string CreateMdbBackupInternal(string sourceMdbPath, string tag)
    {
        string backupDir = Path.Combine(AppRuntimePaths.DataDirectory, "backups", "access");
        Directory.CreateDirectory(backupDir);
        string ext = Path.GetExtension(sourceMdbPath);
        string name = Path.GetFileNameWithoutExtension(sourceMdbPath);
        string dest = Path.Combine(backupDir, $"{name}_{tag}_{DateTime.Now:yyyyMMdd_HHmmss_fff}{ext}");
        File.Copy(sourceMdbPath, dest, overwrite: true);
        return dest;
    }

    private static string CopyBackupToExplicitPath(string sourceMdbPath, string targetPath)
    {
        string fullDest = Path.GetFullPath(targetPath.Trim());
        string? dir = Path.GetDirectoryName(fullDest);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.Copy(sourceMdbPath, fullDest, overwrite: true);
        return fullDest;
    }
}
