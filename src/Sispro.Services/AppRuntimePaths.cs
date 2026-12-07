using Sispro.Core.Diagnostics;

namespace Sispro.Services;

/// <summary>
/// Resuelve de forma centralizada las rutas activas de ejecución (datos, configuración, logs y temporales),
/// soportando tanto la instalación tradicional (%LocalAppData%) como el Modo Portable Zero Dependencias
/// (detección automática por archivo marcador 'portable.mode', argumento '--portable' o SISPRO_PORTABLE=1).
/// </summary>
public static class AppRuntimePaths
{
    public const string PortableMarkerFileName = "portable.mode";
    public const string PortableEnvVar = "SISPRO_PORTABLE";

    private static readonly Lock SyncLock = new();
    private static bool _initialized;
    private static string _baseDirectory = AppContext.BaseDirectory;
    private static bool _isPortable;

    public static bool IsPortable
    {
        get
        {
            EnsureInitialized();
            lock (SyncLock)
            {
                return _isPortable;
            }
        }
    }

    public static string BaseDirectory
    {
        get
        {
            EnsureInitialized();
            lock (SyncLock)
            {
                return _baseDirectory;
            }
        }
    }

    public static string ExecutionModeLabel =>
        IsPortable ? "Portable (autocontenido en carpeta local)" : "Instalado (autocontenido)";

    public static string DataDirectory
    {
        get
        {
            EnsureInitialized();
            lock (SyncLock)
            {
                return _isPortable
                    ? Path.Combine(_baseDirectory, "Data")
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cambiaso", "SISPRO");
            }
        }
    }

    public static string SettingsFilePath => Path.Combine(DataDirectory, "settings.json");

    public static string DefaultDatabasePath => Path.Combine(DataDirectory, "sispro.db");

    public static string LogsDirectory
    {
        get
        {
            EnsureInitialized();
            lock (SyncLock)
            {
                return _isPortable
                    ? Path.Combine(_baseDirectory, "Logs")
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cambiaso", "SISPRO", "Logs");
            }
        }
    }

    public static string TempDirectory
    {
        get
        {
            EnsureInitialized();
            lock (SyncLock)
            {
                return _isPortable
                    ? Path.Combine(_baseDirectory, "Temp")
                    : Path.GetTempPath();
            }
        }
    }

    public static bool Initialize(string[]? args = null, string? baseDirectoryOverride = null)
    {
        string resolvedBase = string.IsNullOrWhiteSpace(baseDirectoryOverride)
            ? AppContext.BaseDirectory
            : Path.GetFullPath(baseDirectoryOverride.Trim());

        bool portableByArg = args?.Any(static a => string.Equals(a, "--portable", StringComparison.OrdinalIgnoreCase)) == true;
        bool portableByEnv = string.Equals(Environment.GetEnvironmentVariable(PortableEnvVar)?.Trim(), "1", StringComparison.Ordinal) ||
                             string.Equals(Environment.GetEnvironmentVariable(PortableEnvVar)?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
        bool portableByMarker = File.Exists(Path.Combine(resolvedBase, PortableMarkerFileName));

        bool isPortable = portableByArg || portableByEnv || portableByMarker;

        lock (SyncLock)
        {
            _baseDirectory = resolvedBase;
            _isPortable = isPortable;
            _initialized = true;
        }

        AppLogger.Configure(LogsDirectory);
        return isPortable;
    }

    internal static void ResetForTesting()
    {
        lock (SyncLock)
        {
            _baseDirectory = AppContext.BaseDirectory;
            _isPortable = false;
            _initialized = false;
        }
    }

    private static void EnsureInitialized()
    {
        lock (SyncLock)
        {
            if (_initialized)
            {
                return;
            }
        }

        Initialize();
    }
}
