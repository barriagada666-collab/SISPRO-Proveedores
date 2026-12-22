using Sispro.Core.Validation;

namespace Sispro.Core.Dtos;

public static class AccessProviderSchemaLimits
{
    public const int MaxNombre = 50;
    public const int MaxDireccion = 100;
    public const int MaxTelefono = 50;
    public const int MaxFax = 50;
    public const int MaxCorreo = 50;
}

public sealed class AccessProviderRecord
{
    public int IdProv { get; init; }
    public string Nombre { get; init; } = string.Empty;
    public string Direccion { get; init; } = string.Empty;
    public string Telefono { get; init; } = string.Empty;
    public string Fax { get; init; } = string.Empty;
    public string Correo { get; init; } = string.Empty;
    public int CantidadOts { get; init; }
    public bool NombreDuplicado { get; init; }

    public bool CorreoNoEstandar =>
        !string.IsNullOrWhiteSpace(Correo) && !DomainValidator.IsValidEmailOrEmpty(Correo);

    public override string ToString() => $"{Nombre} (ID #{IdProv})";
}

public sealed record AccessDuplicateGroup(
    string NormalizedName,
    IReadOnlyList<AccessProviderRecord> Records);

public sealed class AccessProviderQueryResult
{
    public string MdbPath { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
    public string OleDbProviderUsed { get; init; } = string.Empty;
    public long QueryElapsedMs { get; init; }
    public int MaxIdProv { get; init; }
    public IReadOnlyList<AccessProviderRecord> Providers { get; init; } = [];
}

public sealed class AccessHealthReport
{
    public string MdbPath { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
    public string OleDbProviderUsed { get; init; } = string.Empty;
    public long QueryElapsedMs { get; init; }
    public int TotalProviders { get; init; }
    public int UniqueProviderIds { get; init; }
    public int MaxIdProv { get; init; }
    public int NextSuggestedIdProv { get; init; }
    public int TotalWorkOrders { get; init; }
    public int TotalWorkOrderDetails { get; init; }
    public int TotalRequesters { get; init; }
    public IReadOnlyList<AccessDuplicateGroup> DuplicateProviders { get; init; } = [];
    public IReadOnlyList<AccessProviderRecord> NonStandardEmailProviders { get; init; } = [];
    public int CorruptZeroOtRows { get; init; }
    public int OrphanWorkOrderProviders { get; init; }
    public int DuplicateNumeroOtGroups { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = [];

    public int ProvidersWithoutWorkOrdersCount { get; init; }

    public bool HasActionableAnomalies =>
        DuplicateProviders.Count > 0 || CorruptZeroOtRows > 0 || OrphanWorkOrderProviders > 0;
}

public sealed class AccessProviderSaveRequest
{
    public int IdProv { get; set; }
    public string OriginalNombre { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
    public string Fax { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public bool AllowLegacyNonStandardEmail { get; set; }
    public bool SyncToSqlite { get; set; } = true;
    public bool CreateBackupBeforeWrite { get; set; }
}

public sealed class AccessProviderSaveResult
{
    public required AccessProviderRecord Record { get; init; }
    public bool CreatedNew { get; init; }
    public bool SyncedToSqlite { get; init; }
    public int? SqliteProviderId { get; init; }
    public string? BackupPath { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

public sealed class AccessWorkOrderSummary
{
    public int IdOt { get; init; }
    public int NumeroOt { get; init; }
    public DateTime? Fecha { get; init; }
    public string Solicitante { get; init; } = string.Empty;
    public int CantidadItems { get; init; }
    public string Detalle { get; init; } = string.Empty;
    public int GuiaDespacho { get; init; }
    public bool ActivoFlag { get; init; }
    public string EstadoDisplay => ActivoFlag ? "Terminada" : "Abierta / Pendiente";
}

public sealed class AccessSanitizeOptions
{
    public bool DeduplicateProviders { get; set; } = true;
    public bool RemoveCorruptZeroOtRows { get; set; } = true;
    public bool TrimWhitespace { get; set; } = true;
    public bool CreateBackupBeforeApply { get; set; } = true;
    public bool SyncToSqlite { get; set; } = true;
}

public sealed class AccessSanitizeResult
{
    public string MdbPath { get; init; } = string.Empty;
    public string? BackupPath { get; init; }
    public int MergedDuplicateProviders { get; init; }
    public int ReassignedWorkOrders { get; init; }
    public int RemovedCorruptOtRows { get; init; }
    public int TrimmedProviderRows { get; init; }
    public bool SyncedToSqlite { get; init; }
    public IReadOnlyList<string> Actions { get; init; } = [];

    public int TotalChanges =>
        MergedDuplicateProviders + RemovedCorruptOtRows + TrimmedProviderRows;

    public string BuildSummaryText() =>
        $"Duplicados fusionados/depurados: {MergedDuplicateProviders} (OTs reasignadas: {ReassignedWorkOrders}) | " +
        $"Filas corruptas OT id=0 eliminadas: {RemovedCorruptOtRows} | Espacios normalizados: {TrimmedProviderRows}";
}
