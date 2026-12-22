using Sispro.Core.Dtos;
using Sispro.Core.Interfaces;

namespace Sispro.Services;

/// <summary>
/// Lector de snapshots completos Microsoft Access (.mdb / .accdb) compatible con x86 y x64
/// sin dependencias de PowerShell ni escritura de archivos CSV temporales: reutiliza el puente
/// nativo persistente de 32 bits (Sispro.AccessWorker.exe) con consultas OleDb en memoria.
/// </summary>
public sealed class Jet32MdbTableReader(Jet32AccessProviderGateway? sharedGateway = null) : IMdbTableReader
{
    public MdbSnapshot ReadSnapshot(string mdbPath)
    {
        if (string.IsNullOrWhiteSpace(mdbPath))
        {
            throw new ArgumentException("Debe indicar la ruta del archivo .mdb.", nameof(mdbPath));
        }

        string fullPath = Path.GetFullPath(mdbPath.Trim());
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"No se encontró el archivo Access especificado: {fullPath}", fullPath);
        }

        string? formatError = AccessProviderService.ValidateAccessPathFormat(fullPath);
        if (formatError is not null)
        {
            throw new ArgumentException(formatError, nameof(mdbPath));
        }

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("La lectura nativa de archivos Microsoft Access (.mdb) requiere Windows.");
        }

        if (sharedGateway is not null)
        {
            return sharedGateway.ReadSnapshot(fullPath);
        }

        using Jet32AccessProviderGateway scopedGateway = new();
        return scopedGateway.ReadSnapshot(fullPath);
    }
}
