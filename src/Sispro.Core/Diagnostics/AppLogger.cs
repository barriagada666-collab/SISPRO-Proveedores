using System.Globalization;
using System.Text.RegularExpressions;

namespace Sispro.Core.Diagnostics;

public enum AppLogLevel
{
    Info = 0,
    Warn = 1,
    Error = 2,
    Critical = 3
}

/// <summary>
/// Registrador diagnóstico centralizado y seguro para SISPRO.
/// Escribe archivos diarios estructurados en el directorio configurado (portable o local),
/// redacta credenciales/tokens y aplica rotación automática de logs antiguos.
/// </summary>
public static partial class AppLogger
{
    private static readonly Lock SyncLock = new();
    private static string _logsDirectory = string.Empty;
    private static bool _prunedToday;
    private static DateTime _lastPruneDate = DateTime.MinValue;

    public static string LogsDirectory
    {
        get
        {
            lock (SyncLock)
            {
                return _logsDirectory;
            }
        }
    }

    public static string? CurrentLogFilePath
    {
        get
        {
            lock (SyncLock)
            {
                if (string.IsNullOrWhiteSpace(_logsDirectory))
                {
                    return null;
                }

                return BuildDailyLogPath(_logsDirectory, DateTime.Today);
            }
        }
    }

    public static void Configure(string logsDirectory)
    {
        if (string.IsNullOrWhiteSpace(logsDirectory))
        {
            return;
        }

        string fullDir = Path.GetFullPath(logsDirectory.Trim());
        lock (SyncLock)
        {
            _logsDirectory = fullDir;
            _prunedToday = false;
            try
            {
                Directory.CreateDirectory(fullDir);
            }
            catch
            {
                // Ignorar error de inicialización de carpeta para no interrumpir el arranque; se reintenta al escribir
            }
        }
    }

    public static void Info(string module, string message) =>
        Write(AppLogLevel.Info, module, message, exception: null);

    public static void Warn(string module, string message, Exception? exception = null) =>
        Write(AppLogLevel.Warn, module, message, exception);

    public static void Error(string module, string message, Exception? exception = null) =>
        Write(AppLogLevel.Error, module, message, exception);

    public static void Critical(string module, string message, Exception? exception = null) =>
        Write(AppLogLevel.Critical, module, message, exception);

    public static void Write(AppLogLevel level, string module, string message, Exception? exception = null)
    {
        string targetDir;
        lock (SyncLock)
        {
            if (string.IsNullOrWhiteSpace(_logsDirectory))
            {
                return;
            }

            targetDir = _logsDirectory;
        }

        DateTime now = DateTime.Now;
        string levelTag = level switch
        {
            AppLogLevel.Info => "INFO",
            AppLogLevel.Warn => "WARN",
            AppLogLevel.Error => "ERROR",
            AppLogLevel.Critical => "CRITICAL",
            _ => "INFO"
        };

        string safeModule = string.IsNullOrWhiteSpace(module) ? "General" : SanitizeAndRedact(module).Replace('|', '/');
        string safeMessage = SanitizeAndRedact(message).Replace("\r\n", " | ").Replace('\n', ' ').Replace('\r', ' ');
        string line = $"{now:yyyy-MM-dd HH:mm:ss.fff} [{levelTag}] [{safeModule}] {safeMessage}";

        if (exception is not null)
        {
            string exSummary = SanitizeAndRedact($"{exception.GetType().Name}: {exception.Message}")
                .Replace("\r\n", " | ")
                .Replace('\n', ' ')
                .Replace('\r', ' ');
            line = $"{line} | {exSummary}";
            if (level >= AppLogLevel.Error && !string.IsNullOrWhiteSpace(exception.StackTrace))
            {
                string firstFrame = exception.StackTrace
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .FirstOrDefault()?.Trim() ?? string.Empty;
                if (!string.IsNullOrEmpty(firstFrame))
                {
                    line = $"{line} @ {SanitizeAndRedact(firstFrame)}";
                }
            }
        }

        lock (SyncLock)
        {
            try
            {
                Directory.CreateDirectory(targetDir);
                string filePath = BuildDailyLogPath(targetDir, now.Date);
                File.AppendAllText(filePath, line + Environment.NewLine, System.Text.Encoding.UTF8);

                if (!_prunedToday || _lastPruneDate != now.Date)
                {
                    PruneOldLogsCore(targetDir, now.Date.AddDays(-14));
                    _prunedToday = true;
                    _lastPruneDate = now.Date;
                }
            }
            catch
            {
                // El registrador diagnóstico nunca debe propagar excepciones hacia la lógica operativa ni UI
            }
        }
    }

    public static string SanitizeAndRedact(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        string clean = RedactPbkdf2().Replace(raw, "PBKDF2$<REDACTED>");
        clean = RedactLegacyVb6().Replace(clean, "LEGACY_VB6$<REDACTED>");
        clean = RedactKeyValueSecret().Replace(clean, "$1=<REDACTED>");
        clean = RedactGitHubToken().Replace(clean, "ghp_<REDACTED>");
        clean = RedactBearerToken().Replace(clean, "Bearer <REDACTED>");
        return clean;
    }

    private static string BuildDailyLogPath(string dir, DateTime date) =>
        Path.Combine(dir, $"sispro_{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.log");

    private static void PruneOldLogsCore(string dir, DateTime cutoffDate)
    {
        try
        {
            foreach (string path in Directory.EnumerateFiles(dir, "sispro_*.log", SearchOption.TopDirectoryOnly))
            {
                DateTime lastWrite = File.GetLastWriteTime(path).Date;
                if (lastWrite < cutoffDate)
                {
                    File.Delete(path);
                }
            }
        }
        catch
        {
            // Ignorar errores transitorios de retención
        }
    }

    [GeneratedRegex(@"PBKDF2\$\d+\$[^$\s]+\$[^$\s]+", RegexOptions.CultureInvariant)]
    private static partial Regex RedactPbkdf2();

    [GeneratedRegex(@"LEGACY_VB6\$[0-9A-Fa-f]+", RegexOptions.CultureInvariant)]
    private static partial Regex RedactLegacyVb6();

    [GeneratedRegex(@"(?i)\b(password|passwd|pwd|pass|clave|pass_hash|secret|token|pat)\s*[:=]\s*[^\s;,""'}\]]+", RegexOptions.CultureInvariant)]
    private static partial Regex RedactKeyValueSecret();

    [GeneratedRegex(@"ghp_[A-Za-z0-9_]{10,}", RegexOptions.CultureInvariant)]
    private static partial Regex RedactGitHubToken();

    [GeneratedRegex(@"(?i)Bearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.CultureInvariant)]
    private static partial Regex RedactBearerToken();
}
