using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;
using Sispro.Core.Diagnostics;
using Sispro.Core.Dtos;

namespace Sispro.UI.Theme;

/// <summary>
/// Manejador centralizado de errores para la capa WinForms:
/// registra el evento completo en <see cref="AppLogger"/> sin exponer secretos ni stack traces
/// y muestra mensajes claros y accionables al usuario final.
/// </summary>
public static class AppErrorHandler
{
    public static void Handle(IWin32Window? owner, string module, string userAction, Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);

        if (IsBusinessOrValidationException(ex))
        {
            AppLogger.Warn(module, $"{userAction}: {ex.Message}", ex);
            CambiasoTheme.ShowWarning(owner, ex.Message);
            return;
        }

        AppLogger.Error(module, $"{userAction} falló con excepción técnica.", ex);
        CambiasoTheme.ShowError(owner, BuildFriendlyTechnicalMessage(userAction, ex));
    }

    public static void HandleSilent(string module, string operation, Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        AppLogger.Error(module, $"{operation}: fallo controlado.", ex);
    }

    public static void HandleCritical(Exception ex, string context)
    {
        AppLogger.Critical("Sistema", $"{context}: error no controlado.", ex);
        string logHint = string.IsNullOrWhiteSpace(AppLogger.CurrentLogFilePath)
            ? string.Empty
            : $"\n\nRevise el registro diagnóstico en:\n{AppLogger.CurrentLogFilePath}";
        CambiasoTheme.ShowError(
            null,
            $"Se produjo un problema técnico inesperado al {context.ToLowerInvariant()}.\n" +
            $"Por seguridad, la operación fue detenida sin comprometer sus datos.{logHint}");
    }

    public static bool TryCopyToClipboard(IWin32Window? owner, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (ExternalException ex)
        {
            AppLogger.Warn("Portapapeles", "El portapapeles de Windows está ocupado al copiar texto.", ex);
            CambiasoTheme.ShowWarning(owner, "No se pudo copiar al portapapeles porque otra aplicación lo está utilizando. Intente nuevamente.");
            return false;
        }
        catch (Exception ex)
        {
            AppLogger.Error("Portapapeles", "Error al copiar texto al portapapeles.", ex);
            CambiasoTheme.ShowWarning(owner, "No fue posible acceder al portapapeles en este momento.");
            return false;
        }
    }

    public static string BuildFriendlyTechnicalMessage(string userAction, Exception ex)
    {
        string baseMsg = ex switch
        {
            UnauthorizedAccessException => $"No posee permisos suficientes del sistema operativo para completar: {userAction}. Verifique acceso a la carpeta seleccionada.",
            IOException => $"No se pudo leer o escribir el archivo al {userAction.ToLowerInvariant()}. Verifique que el archivo no esté abierto en Excel, Word u otro programa y que la ruta sea accesible.",
            SqliteException sqlEx when sqlEx.SqliteErrorCode is 5 or 6 => $"La base de datos está temporalmente ocupada por otra operación al {userAction.ToLowerInvariant()}. Espere unos segundos e intente nuevamente.",
            SqliteException => $"Se produjo un inconveniente de acceso a la base de datos al {userAction.ToLowerInvariant()}. Verifique que el archivo SQLite sea accesible y tenga espacio disponible.",
            TimeoutException => $"La operación excedió el tiempo de espera permitido al {userAction.ToLowerInvariant()}. Intente nuevamente.",
            _ => $"No se pudo completar '{userAction}' debido a un inconveniente técnico controlado."
        };

        string? logPath = AppLogger.CurrentLogFilePath;
        return string.IsNullOrWhiteSpace(logPath)
            ? baseMsg
            : $"{baseMsg}\n\nDetalle registrado en log:\n{logPath}";
    }

    private static bool IsBusinessOrValidationException(Exception ex) =>
        ex is ArgumentException or InvalidOperationException or ConcurrencyConflictException or FileNotFoundException ||
        (ex is UnauthorizedAccessException && ex.Source?.StartsWith("Sispro.", StringComparison.OrdinalIgnoreCase) == true);
}
