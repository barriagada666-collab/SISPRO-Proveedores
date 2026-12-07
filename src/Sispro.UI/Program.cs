using System.Globalization;
using Sispro.Core;
using Sispro.Core.Diagnostics;
using Sispro.Core.Dtos;
using Sispro.Services;
using Sispro.UI.Forms;
using Sispro.UI.Theme;

namespace Sispro.UI;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        bool isPortable = AppRuntimePaths.Initialize(args);
        AppLogger.Info("Sistema", $"Iniciando {AppMetadata.ShortName} v{AppMetadata.Version} ({AppRuntimePaths.ExecutionModeLabel}).");

        CultureInfo clCulture = CultureInfo.GetCultureInfo("es-CL");
        CultureInfo.DefaultThreadCurrentCulture = clCulture;
        CultureInfo.DefaultThreadCurrentUICulture = clCulture;

        ApplicationConfiguration.Initialize();

        Application.ThreadException += (_, e) =>
            AppErrorHandler.HandleCritical(e.Exception, "procesar una acción en la interfaz");

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
            {
                AppErrorHandler.HandleCritical(ex, "ejecutar el proceso principal");
            }
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppLogger.Error("Tareas", "Excepción no observada en tarea en segundo plano.", e.Exception);
            e.SetObserved();
        };

        SisproApplicationContext context;
        try
        {
            context = InitializeContextWithSplash(isPortable);
        }
        catch (Exception ex)
        {
            AppErrorHandler.HandleCritical(ex, "inicializar la base de datos y los servicios del sistema");
            return;
        }

        using (context)
        {
            while (true)
            {
                using LoginForm login = new(context);
                if (login.ShowDialog() != DialogResult.OK || login.AuthenticatedSession is null)
                {
                    break;
                }

                AppLogger.Info("Seguridad", $"Sesión iniciada en UI por '{login.AuthenticatedSession.Usuario.AliasUsuario}'.");
                using MainForm main = new(context, login.AuthenticatedSession);
                Application.Run(main);

                if (!main.LogoutRequested)
                {
                    break;
                }

                context.CurrentSession = null;
            }
        }

        AppLogger.Info("Sistema", $"Cierre limpio de {AppMetadata.ShortName} v{AppMetadata.Version}.");
    }

    private static SisproApplicationContext InitializeContextWithSplash(bool isPortable)
    {
        using SplashForm splash = new();
        splash.Show();
        splash.SetProgress(25, isPortable ? "Cargando configuración portable local..." : "Cargando configuración corporativa...");
        AppSettings settings = AppSettingsStore.Load();

        splash.SetProgress(65, "Inicializando servicios y motor SQLite WAL...");
        SisproApplicationContext context = new(settings);

        splash.SetProgress(100, "Sistema listo.");
        splash.Close();
        return context;
    }
}
