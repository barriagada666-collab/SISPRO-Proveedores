using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Sispro.Core.Diagnostics;
using Sispro.Core.Dtos;
using Sispro.Core.Interfaces;

namespace Sispro.Services;

/// <summary>
/// Puerta de enlace persistente de 32 bits hacia Microsoft Access (.mdb / .accdb).
/// Mantiene activo un subproceso nativo ligero x86 (Sispro.AccessWorker.exe) comunicado por
/// tuberías UTF-8 JSON para ejecutar consultas y CRUD parametrizado OleDb en milisegundos,
/// cerrando cada conexión inmediatamente para liberar bloqueos .ldb en redes compartidas.
/// </summary>
public sealed class Jet32AccessProviderGateway : IAccessProviderGateway
{
    private const string WorkerExeName = "Sispro.AccessWorker.exe";
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(30);

    private readonly Lock _sync = new();
    private readonly string? _explicitWorkerPath;
    private Process? _workerProcess;
    private StreamWriter? _workerInput;
    private StreamReader? _workerOutput;
    private bool _disposed;

    public Jet32AccessProviderGateway(string? explicitWorkerPath = null)
    {
        _explicitWorkerPath = explicitWorkerPath;
    }

    public AccessProviderQueryResult QueryProviders(string mdbPath, string? filter = null)
    {
        JsonObject payload = new()
        {
            ["cmd"] = "list_providers",
            ["mdbPath"] = mdbPath,
            ["filter"] = filter ?? string.Empty
        };

        using JsonDocument doc = SendCommand(payload);
        JsonElement root = doc.RootElement;

        return new AccessProviderQueryResult
        {
            MdbPath = GetString(root, "mdbPath"),
            FileSizeBytes = GetInt64(root, "fileSizeBytes"),
            OleDbProviderUsed = GetString(root, "oleDbProviderUsed"),
            QueryElapsedMs = GetInt64(root, "queryElapsedMs"),
            MaxIdProv = GetInt32(root, "maxIdProv"),
            Providers = ReadProviderList(root, "providers")
        };
    }

    public AccessHealthReport InspectHealth(string mdbPath)
    {
        JsonObject payload = new()
        {
            ["cmd"] = "inspect_health",
            ["mdbPath"] = mdbPath
        };

        using JsonDocument doc = SendCommand(payload);
        JsonElement root = doc.RootElement;

        IReadOnlyList<AccessProviderRecord> allProviders = ReadProviderList(root, "providers");
        List<AccessProviderRecord> nonStandardEmails = [.. allProviders
            .Where(static p => p.CorreoNoEstandar)
            .OrderBy(static p => p.Nombre, StringComparer.OrdinalIgnoreCase)];

        List<AccessDuplicateGroup> dupGroups = [];
        if (root.TryGetProperty("duplicateProviders", out JsonElement dupArr) && dupArr.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in dupArr.EnumerateArray())
            {
                string normName = GetString(item, "normalizedName");
                IReadOnlyList<AccessProviderRecord> recs = ReadProviderList(item, "records");
                dupGroups.Add(new AccessDuplicateGroup(normName, recs));
            }
        }

        int corruptZero = GetInt32(root, "corruptZeroOtRows");
        int orphanOts = GetInt32(root, "orphanWorkOrderProviders");
        int dupNumeroOt = GetInt32(root, "duplicateNumeroOtGroups");
        int withoutOts = GetInt32(root, "providersWithoutWorkOrdersCount");

        List<string> warnings = [];
        if (dupGroups.Count > 0)
        {
            warnings.Add($"Se detectaron {dupGroups.Count} nombre(s) de proveedor duplicado(s) en tabla Proveedores.");
        }

        if (corruptZero > 0)
        {
            warnings.Add($"Existe(n) {corruptZero} fila(s) corrupta(s) en OT_PROV con id_ot=0, id_prov=0 y n_ot=0.");
        }

        if (orphanOts > 0)
        {
            warnings.Add($"Hay {orphanOts} orden(es) de trabajo en OT_PROV sin proveedor válido en Proveedores.");
        }

        if (nonStandardEmails.Count > 0)
        {
            warnings.Add($"Hay {nonStandardEmails.Count} proveedor(es) con correo heredado no estándar (múltiples direcciones, notas o web).");
        }

        if (dupNumeroOt > 0)
        {
            warnings.Add($"Se observaron {dupNumeroOt} folio(s) n_ot repetidos en histórico OT_PROV.");
        }

        return new AccessHealthReport
        {
            MdbPath = GetString(root, "mdbPath"),
            FileSizeBytes = GetInt64(root, "fileSizeBytes"),
            OleDbProviderUsed = GetString(root, "oleDbProviderUsed"),
            QueryElapsedMs = GetInt64(root, "queryElapsedMs"),
            TotalProviders = GetInt32(root, "totalProviders"),
            UniqueProviderIds = GetInt32(root, "uniqueProviderIds"),
            MaxIdProv = GetInt32(root, "maxIdProv"),
            NextSuggestedIdProv = GetInt32(root, "nextSuggestedIdProv"),
            TotalWorkOrders = GetInt32(root, "totalWorkOrders"),
            TotalWorkOrderDetails = GetInt32(root, "totalWorkOrderDetails"),
            TotalRequesters = GetInt32(root, "totalRequesters"),
            DuplicateProviders = dupGroups,
            NonStandardEmailProviders = nonStandardEmails,
            CorruptZeroOtRows = corruptZero,
            OrphanWorkOrderProviders = orphanOts,
            DuplicateNumeroOtGroups = dupNumeroOt,
            ProvidersWithoutWorkOrdersCount = withoutOts,
            Warnings = warnings
        };
    }

    public IReadOnlyList<AccessWorkOrderSummary> GetProviderWorkOrders(string mdbPath, int idProv, int maxRows = 250)
    {
        JsonObject payload = new()
        {
            ["cmd"] = "get_provider_ots",
            ["mdbPath"] = mdbPath,
            ["idProv"] = idProv,
            ["maxRows"] = maxRows
        };

        using JsonDocument doc = SendCommand(payload);
        JsonElement root = doc.RootElement;
        List<AccessWorkOrderSummary> list = [];

        if (root.TryGetProperty("workOrders", out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement el in arr.EnumerateArray())
            {
                string dateText = GetString(el, "fecha");
                DateTime? parsedDate = DateTime.TryParseExact(
                    dateText,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime dt)
                    ? dt
                    : null;

                list.Add(new AccessWorkOrderSummary
                {
                    IdOt = GetInt32(el, "idOt"),
                    NumeroOt = GetInt32(el, "numeroOt"),
                    Fecha = parsedDate,
                    Solicitante = GetString(el, "solicitante"),
                    CantidadItems = GetInt32(el, "cantidadItems"),
                    Detalle = GetString(el, "detalle"),
                    GuiaDespacho = GetInt32(el, "guiaDespacho"),
                    ActivoFlag = GetBool(el, "activoFlag")
                });
            }
        }

        return list;
    }

    public AccessProviderRecord CreateProvider(string mdbPath, AccessProviderSaveRequest request)
    {
        JsonObject payload = new()
        {
            ["cmd"] = "create_provider",
            ["mdbPath"] = mdbPath,
            ["nombre"] = request.Nombre,
            ["direccion"] = request.Direccion,
            ["telefono"] = request.Telefono,
            ["fax"] = request.Fax,
            ["correo"] = request.Correo
        };

        using JsonDocument doc = SendCommand(payload);
        return ReadProviderElement(doc.RootElement.GetProperty("provider"));
    }

    public AccessProviderRecord UpdateProvider(string mdbPath, AccessProviderSaveRequest request)
    {
        JsonObject payload = new()
        {
            ["cmd"] = "update_provider",
            ["mdbPath"] = mdbPath,
            ["idProv"] = request.IdProv,
            ["originalNombre"] = request.OriginalNombre,
            ["nombre"] = request.Nombre,
            ["direccion"] = request.Direccion,
            ["telefono"] = request.Telefono,
            ["fax"] = request.Fax,
            ["correo"] = request.Correo
        };

        using JsonDocument doc = SendCommand(payload);
        return ReadProviderElement(doc.RootElement.GetProperty("provider"));
    }

    public void DeleteProvider(string mdbPath, int idProv, string originalNombre)
    {
        JsonObject payload = new()
        {
            ["cmd"] = "delete_provider",
            ["mdbPath"] = mdbPath,
            ["idProv"] = idProv,
            ["originalNombre"] = originalNombre
        };

        using JsonDocument _ = SendCommand(payload);
    }

    public int ReassignWorkOrders(string mdbPath, int sourceIdProv, int targetIdProv)
    {
        JsonObject payload = new()
        {
            ["cmd"] = "reassign_work_orders",
            ["mdbPath"] = mdbPath,
            ["sourceIdProv"] = sourceIdProv,
            ["targetIdProv"] = targetIdProv
        };

        using JsonDocument doc = SendCommand(payload);
        return GetInt32(doc.RootElement, "reassignedCount");
    }

    public AccessSanitizeResult SanitizeDatabase(string mdbPath, AccessSanitizeOptions options)
    {
        JsonObject payload = new()
        {
            ["cmd"] = "sanitize",
            ["mdbPath"] = mdbPath,
            ["deduplicateProviders"] = options.DeduplicateProviders,
            ["removeCorruptZeroOtRows"] = options.RemoveCorruptZeroOtRows,
            ["trimWhitespace"] = options.TrimWhitespace
        };

        using JsonDocument doc = SendCommand(payload);
        JsonElement root = doc.RootElement;
        List<string> actions = [];
        if (root.TryGetProperty("actions", out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in arr.EnumerateArray())
            {
                string? val = item.GetString();
                if (!string.IsNullOrWhiteSpace(val))
                {
                    actions.Add(val);
                }
            }
        }

        return new AccessSanitizeResult
        {
            MdbPath = mdbPath,
            MergedDuplicateProviders = GetInt32(root, "mergedDuplicateProviders"),
            ReassignedWorkOrders = GetInt32(root, "reassignedWorkOrders"),
            RemovedCorruptOtRows = GetInt32(root, "removedCorruptOtRows"),
            TrimmedProviderRows = GetInt32(root, "trimmedProviderRows"),
            Actions = actions
        };
    }

    public MdbSnapshot ReadSnapshot(string mdbPath)
    {
        JsonObject payload = new()
        {
            ["cmd"] = "read_snapshot",
            ["mdbPath"] = mdbPath
        };

        using JsonDocument doc = SendCommand(payload);
        JsonElement root = doc.RootElement;

        List<MdbProviderRow> providers = [];
        if (root.TryGetProperty("providers", out JsonElement provArr) && provArr.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement el in provArr.EnumerateArray())
            {
                providers.Add(new MdbProviderRow
                {
                    LegacyIdProv = GetInt32(el, "legacyIdProv"),
                    Nombre = GetString(el, "nombre"),
                    Direccion = GetString(el, "direccion"),
                    Telefono = GetString(el, "telefono"),
                    Fax = GetString(el, "fax"),
                    Correo = GetString(el, "correo")
                });
            }
        }

        List<MdbRequesterRow> requesters = [];
        if (root.TryGetProperty("requesters", out JsonElement reqArr) && reqArr.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement el in reqArr.EnumerateArray())
            {
                requesters.Add(new MdbRequesterRow
                {
                    LegacyIdSol = GetInt32(el, "legacyIdSol"),
                    Alias = GetString(el, "alias"),
                    Nombre = GetString(el, "nombre"),
                    ApellidoPaterno = GetString(el, "apellidoPaterno"),
                    ApellidoMaterno = GetString(el, "apellidoMaterno"),
                    Telefono = GetString(el, "telefono"),
                    Correo = GetString(el, "correo")
                });
            }
        }

        List<MdbWorkOrderRow> workOrders = [];
        if (root.TryGetProperty("workOrders", out JsonElement otArr) && otArr.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement el in otArr.EnumerateArray())
            {
                string dateText = GetString(el, "fechaOt");
                DateTime parsedDate = DateTime.TryParseExact(
                    dateText,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime dt)
                    ? dt
                    : DateTime.Today;

                int? legacySol = el.TryGetProperty("legacyIdSol", out JsonElement solEl) &&
                                 solEl.ValueKind == JsonValueKind.Number &&
                                 solEl.TryGetInt32(out int solVal) &&
                                 solVal > 0
                    ? solVal
                    : null;

                workOrders.Add(new MdbWorkOrderRow
                {
                    LegacyIdOt = GetInt32(el, "legacyIdOt"),
                    NumeroOt = GetInt32(el, "numeroOt"),
                    LegacyIdProv = GetInt32(el, "legacyIdProv"),
                    LegacyIdSol = legacySol,
                    FechaOt = parsedDate,
                    ActivoFlag = GetBool(el, "activoFlag"),
                    GuiaDespacho = GetInt32(el, "guiaDespacho"),
                    IdN1 = GetInt32(el, "idN1"),
                    IdN2 = GetInt32(el, "idN2"),
                    IdN3 = GetInt32(el, "idN3"),
                    IdN4 = GetInt32(el, "idN4"),
                    IdN5 = GetInt32(el, "idN5"),
                    IdN6 = GetInt32(el, "idN6"),
                    IdN7 = GetInt32(el, "idN7"),
                    IdN8 = GetInt32(el, "idN8"),
                    IdN9 = GetInt32(el, "idN9"),
                    IdN10 = GetInt32(el, "idN10"),
                    IdNivel = Math.Max(1, GetInt32(el, "idNivel"))
                });
            }
        }

        List<MdbWorkOrderDetailRow> details = [];
        if (root.TryGetProperty("workOrderDetails", out JsonElement detArr) && detArr.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement el in detArr.EnumerateArray())
            {
                details.Add(new MdbWorkOrderDetailRow
                {
                    LegacyIdDet = GetInt32(el, "legacyIdDet"),
                    LegacyIdOt = GetInt32(el, "legacyIdOt"),
                    Cantidad = GetDecimal(el, "cantidad"),
                    Detalle = GetString(el, "detalle"),
                    EstadoDet = GetBool(el, "estadoDet")
                });
            }
        }

        return new MdbSnapshot
        {
            MdbPath = GetString(root, "mdbPath"),
            FileSizeBytes = GetInt64(root, "fileSizeBytes"),
            Providers = providers,
            Requesters = requesters,
            WorkOrders = workOrders,
            WorkOrderDetails = details
        };
    }

    internal void CreateTestMdb(string mdbPath, bool seedFixture = true)
    {
        JsonObject payload = new()
        {
            ["cmd"] = "create_test_mdb",
            ["mdbPath"] = mdbPath,
            ["seedFixture"] = seedFixture
        };

        using JsonDocument _ = SendCommand(payload);
    }

    private JsonDocument SendCommand(JsonObject payload)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("La lectura/escritura directa en archivos Access (.mdb) mediante Jet/ACE OLEDB requiere Windows.");
        }

        string requestLine = payload.ToJsonString();

        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            EnsureWorkerRunning();

            try
            {
                return ExchangeLine(requestLine);
            }
            catch (IOException)
            {
                // Si el proceso trabajador cerró inesperadamente su pipe, reiniciar una sola vez
                TerminateWorker();
                EnsureWorkerRunning();
                return ExchangeLine(requestLine);
            }
        }
    }

    private JsonDocument ExchangeLine(string requestLine)
    {
        if (_workerInput is null || _workerOutput is null || _workerProcess is null || _workerProcess.HasExited)
        {
            throw new IOException("El puente Access de 32 bits no está disponible.");
        }

        _workerInput.WriteLine(requestLine);
        _workerInput.Flush();

        Task<string?> readTask = _workerOutput.ReadLineAsync();
        if (!readTask.Wait(CommandTimeout))
        {
            TerminateWorker();
            throw new TimeoutException(
                $"Tiempo de espera agotado ({CommandTimeout.TotalSeconds:N0}s) al operar el archivo Access (.mdb). Verifique conectividad de red o bloqueos exclusivos.");
        }

        string? responseLine = readTask.GetAwaiter().GetResult();
        if (string.IsNullOrWhiteSpace(responseLine))
        {
            TerminateWorker();
            throw new IOException("El trabajador Access x86 cerró la respuesta sin datos.");
        }

        JsonDocument doc = JsonDocument.Parse(responseLine);
        JsonElement root = doc.RootElement;
        if (!GetBool(root, "ok"))
        {
            string kind = GetString(root, "errorKind");
            string err = GetString(root, "error");
            doc.Dispose();
            throw CreateTypedException(kind, err);
        }

        return doc;
    }

    private static Exception CreateTypedException(string kind, string message)
    {
        string safeMessage = string.IsNullOrWhiteSpace(message)
            ? "Error desconocido al procesar la base Access (.mdb)."
            : message;

        return kind switch
        {
            "Concurrency" => new ConcurrencyConflictException(safeMessage),
            "Argument" => new ArgumentException(safeMessage),
            "FileNotFound" => new FileNotFoundException(safeMessage),
            _ => new InvalidOperationException(safeMessage)
        };
    }

    private void EnsureWorkerRunning()
    {
        if (_workerProcess is { HasExited: false } && _workerInput is not null && _workerOutput is not null)
        {
            return;
        }

        TerminateWorker();
        string workerPath = ResolveWorkerPath();

        ProcessStartInfo psi = new()
        {
            FileName = workerPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Encoding.UTF8,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        Process proc = Process.Start(psi)
            ?? throw new InvalidOperationException($"No se pudo iniciar el trabajador Access x86 '{workerPath}'.");

        _workerProcess = proc;
        _workerInput = proc.StandardInput;
        _workerOutput = proc.StandardOutput;
        AppLogger.Info("AccessDirecto", $"Puente x86 iniciado (PID {proc.Id}): {workerPath}");
    }

    private string ResolveWorkerPath()
    {
        if (!string.IsNullOrWhiteSpace(_explicitWorkerPath) && File.Exists(_explicitWorkerPath))
        {
            return _explicitWorkerPath;
        }

        string assemblyDir = Path.GetDirectoryName(typeof(Jet32AccessProviderGateway).Assembly.Location) ?? AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, WorkerExeName),
            Path.Combine(assemblyDir, WorkerExeName)
        ];

        foreach (string candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException(
            $"No se encontró el ejecutable puente Access de 32 bits '{WorkerExeName}'. Recompile o reinstale la aplicación.");
    }

    private void TerminateWorker()
    {
        try
        {
            if (_workerInput is not null && _workerProcess is { HasExited: false })
            {
                try
                {
                    _workerInput.WriteLine("""{"cmd":"exit"}""");
                    _workerInput.Flush();
                    _workerProcess.WaitForExit(350);
                }
                catch
                {
                    // Terminar de forma forzada abajo si falló el cierre limpio
                }
            }

            if (_workerProcess is { HasExited: false })
            {
                _workerProcess.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Evitar propagar excepciones en Dispose / recuperación de trabajador
        }
        finally
        {
            _workerInput?.Dispose();
            _workerOutput?.Dispose();
            _workerProcess?.Dispose();
            _workerInput = null;
            _workerOutput = null;
            _workerProcess = null;
        }
    }

    private static List<AccessProviderRecord> ReadProviderList(JsonElement parent, string propertyName)
    {
        List<AccessProviderRecord> list = [];
        if (parent.TryGetProperty(propertyName, out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in arr.EnumerateArray())
            {
                list.Add(ReadProviderElement(item));
            }
        }

        return list;
    }

    private static AccessProviderRecord ReadProviderElement(JsonElement el) => new()
    {
        IdProv = GetInt32(el, "idProv"),
        Nombre = GetString(el, "nombre"),
        Direccion = GetString(el, "direccion"),
        Telefono = GetString(el, "telefono"),
        Fax = GetString(el, "fax"),
        Correo = GetString(el, "correo"),
        CantidadOts = GetInt32(el, "cantidadOts"),
        NombreDuplicado = GetBool(el, "nombreDuplicado")
    };

    private static string GetString(JsonElement el, string name) =>
        el.TryGetProperty(name, out JsonElement prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString() ?? string.Empty
            : string.Empty;

    private static int GetInt32(JsonElement el, string name) =>
        el.TryGetProperty(name, out JsonElement prop) && prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out int v)
            ? v
            : 0;

    private static long GetInt64(JsonElement el, string name) =>
        el.TryGetProperty(name, out JsonElement prop) && prop.ValueKind == JsonValueKind.Number && prop.TryGetInt64(out long v)
            ? v
            : 0;

    private static bool GetBool(JsonElement el, string name) =>
        el.TryGetProperty(name, out JsonElement prop) && prop.ValueKind == JsonValueKind.True;

    private static decimal GetDecimal(JsonElement el, string name) =>
        el.TryGetProperty(name, out JsonElement prop) && prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out decimal v)
            ? v
            : 0m;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            TerminateWorker();
        }
    }
}
