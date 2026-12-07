using System.Drawing;
using System.Drawing.Imaging;
using Microsoft.Data.Sqlite;
using Sispro.Core.Diagnostics;
using Sispro.Core.Dtos;
using Sispro.Core.Entities;
using Sispro.Core.Enums;
using Sispro.Core.Security;
using Sispro.Services;
using Xunit;

namespace Sispro.Tests.Functional;

[Collection("RuntimeState")]
public sealed class PortableAndDiagnosticsTests
{
    [Fact]
    public void AppLogger_SanitizeAndRedact_RemovesCredentialsHashesAndTokens()
    {
        string raw = "Error auth pass=MiClaveSecreta! PBKDF2$120000$abcd$efgh LEGACY_VB6$1234ABCD token_id: ghp_AbCdEf1234567890 Authorization=Bearer eyJhbGciOiJIUzI1NiJ9.payload usuario=operador";
        string clean = AppLogger.SanitizeAndRedact(raw);

        Assert.DoesNotContain("MiClaveSecreta", clean);
        Assert.DoesNotContain("120000$abcd$efgh", clean);
        Assert.DoesNotContain("1234ABCD", clean);
        Assert.DoesNotContain("ghp_AbCdEf1234567890", clean);
        Assert.DoesNotContain("eyJhbGciOiJIUzI1NiJ9", clean);
        Assert.Contains("PBKDF2$<REDACTED>", clean);
        Assert.Contains("LEGACY_VB6$<REDACTED>", clean);
        Assert.Contains("ghp_<REDACTED>", clean);
        Assert.Contains("Bearer <REDACTED>", clean);
        Assert.Contains("usuario=operador", clean);
    }

    [Fact]
    public void AppLogger_Write_CreatesStructuredDailyLogFileWithRedaction()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"sispro_logtest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        try
        {
            AppLogger.Configure(tempRoot);
            AppLogger.Info("UnitTest", "Inicio de prueba ghp_SecretToken123456");
            AppLogger.Warn("UnitTest", "Advertencia controlada", new InvalidOperationException("Detalle secreto password=SuperClave99"));

            try
            {
                throw new IOException("Falla simulada de disco");
            }
            catch (IOException ex)
            {
                AppLogger.Error("UnitTest", "Error capturado", ex);
            }

            string? logPath = AppLogger.CurrentLogFilePath;
            Assert.NotNull(logPath);
            Assert.True(File.Exists(logPath));
            Assert.StartsWith(Path.GetFullPath(tempRoot), logPath, StringComparison.OrdinalIgnoreCase);

            string content = File.ReadAllText(logPath);
            Assert.Contains("[INFO] [UnitTest]", content);
            Assert.Contains("[WARN] [UnitTest]", content);
            Assert.Contains("[ERROR] [UnitTest]", content);
            Assert.Contains("ghp_<REDACTED>", content);
            Assert.Contains("password=<REDACTED>", content);
            Assert.DoesNotContain("ghp_SecretToken123456", content);
            Assert.DoesNotContain("SuperClave99", content);
            Assert.Contains("Falla simulada de disco", content);
        }
        finally
        {
            AppRuntimePaths.ResetForTesting();
            try { Directory.Delete(tempRoot, recursive: true); } catch { /* ignore cleanup races */ }
        }
    }

    [Fact]
    public void AppRuntimePaths_PortableMode_IsolatesDataSettingsLogsAndTempWithinFolder()
    {
        string tempPortableDir = Path.Combine(Path.GetTempPath(), $"sispro_portable_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempPortableDir);

        try
        {
            File.WriteAllText(Path.Combine(tempPortableDir, AppRuntimePaths.PortableMarkerFileName), "portable=1");

            bool isPortable = AppRuntimePaths.Initialize(baseDirectoryOverride: tempPortableDir);
            Assert.True(isPortable);
            Assert.True(AppRuntimePaths.IsPortable);
            Assert.Contains("Portable", AppRuntimePaths.ExecutionModeLabel, StringComparison.OrdinalIgnoreCase);

            string fullBase = Path.GetFullPath(tempPortableDir);
            Assert.StartsWith(fullBase, AppRuntimePaths.DataDirectory, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith(fullBase, AppRuntimePaths.SettingsFilePath, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith(fullBase, AppRuntimePaths.DefaultDatabasePath, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith(fullBase, AppRuntimePaths.LogsDirectory, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith(fullBase, AppRuntimePaths.TempDirectory, StringComparison.OrdinalIgnoreCase);

            string installedAppDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Cambiaso",
                "SISPRO");
            Assert.DoesNotContain(installedAppDataDir, AppRuntimePaths.DataDirectory, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(installedAppDataDir, AppRuntimePaths.LogsDirectory, StringComparison.OrdinalIgnoreCase);

            string customDbPath = Path.Combine(AppRuntimePaths.DataDirectory, "custom_portable.db");
            Directory.CreateDirectory(AppRuntimePaths.DataDirectory);
            File.WriteAllBytes(customDbPath, []);
            AppSettings saved = new()
            {
                DatabasePath = customDbPath,
                CompanyName = "EMPRESA PORTABLE QA"
            };
            AppSettingsStore.Save(saved);

            Assert.True(File.Exists(AppRuntimePaths.SettingsFilePath));
            AppSettings loaded = AppSettingsStore.Load();
            Assert.Equal("EMPRESA PORTABLE QA", loaded.CompanyName);
            Assert.Equal(saved.DatabasePath, loaded.DatabasePath);
        }
        finally
        {
            AppRuntimePaths.ResetForTesting();
            try { Directory.Delete(tempPortableDir, recursive: true); } catch { /* ignore cleanup races */ }
        }
    }

    [Fact]
    public void AuthService_HidesInactiveStatusOnWrongPasswordAndBlocksInactivePasswordChange()
    {
        using TempTestDatabase temp = new();
        UserSession admin = temp.Context.AuthService.Login("admin", "Admin2026!").Session!;

        _ = temp.Context.UserManagementService.CreateUser(admin, new User
        {
            IdUsuario = "160000007",
            AliasUsuario = "inactivo_qa",
            NombreUsuario = "Carlos",
            ApePatUsuario = "Méndez",
            ApeMatUsuario = "Soto",
            MailUsuario = "cmendez@cambiaso.cl",
            Nivel = UserRoleLevel.Usuario,
            Permisos = PermissionPresets.CreateForRole(UserRoleLevel.Usuario),
            Activo = false
        }, "ClaveQa2026!", "ClaveQa2026!");
        User created = temp.Context.Users.GetById("160000007")!;

        AuthResult wrongPassResult = temp.Context.AuthService.Login("inactivo_qa", "WrongPassword1!");
        Assert.False(wrongPassResult.Success);
        Assert.Equal("Usuario o contraseña incorrectos.", wrongPassResult.Message);

        AuthResult rightPassInactiveResult = temp.Context.AuthService.Login("inactivo_qa", "ClaveQa2026!");
        Assert.False(rightPassInactiveResult.Success);
        Assert.Contains("inactiva", rightPassInactiveResult.Message, StringComparison.OrdinalIgnoreCase);

        UserSession inactiveSession = new() { Usuario = created };
        Assert.Throws<UnauthorizedAccessException>(() =>
            temp.Context.AuthService.ChangeOwnPassword(inactiveSession, "ClaveQa2026!", "NuevaQa2026!", "NuevaQa2026!"));
    }

    [Fact]
    public void MaintainerService_NonAdminCannotDeactivateOrAlterSignaturesViaSave()
    {
        using TempTestDatabase temp = new();
        UserSession admin = temp.Context.AuthService.Login("admin", "Admin2026!").Session!;

        byte[] originalSignature;
        using (Bitmap bmp = new(16, 16))
        using (MemoryStream ms = new())
        {
            bmp.Save(ms, ImageFormat.Png);
            originalSignature = ms.ToArray();
        }

        int provId = temp.Context.MaintainerService.SaveProvider(admin, new Provider
        {
            Nombre = "PROVEEDOR PROTEGIDO SPA",
            Direccion = "Av. Libertad 100",
            Correo = "contacto@protegido.cl",
            Activo = true
        });

        int reqId = temp.Context.MaintainerService.SaveRequester(admin, new Requester
        {
            Alias = "FIRMA.SEG",
            Nombre = "Mario",
            ApellidoPaterno = "Rojas",
            ApellidoMaterno = "Vega",
            Telefono = "+56 32 2223344",
            Correo = "mrojas@cambiaso.cl",
            FirmaNombre = "firma_original.png",
            FirmaTipo = ".png",
            FirmaBytes = originalSignature,
            Activo = true
        });

        UserPermissions maintainerPerms = PermissionPresets.CreateForRole(UserRoleLevel.Usuario);
        maintainerPerms.MenuMantenedor = true;
        _ = temp.Context.UserManagementService.CreateUser(admin, new User
        {
            IdUsuario = "170000005",
            AliasUsuario = "mantenedor_qa",
            NombreUsuario = "Luis",
            ApePatUsuario = "Pardo",
            ApeMatUsuario = "Vera",
            MailUsuario = "lpardo@cambiaso.cl",
            Nivel = UserRoleLevel.Usuario,
            Permisos = maintainerPerms,
            Activo = true
        }, "Maint2026!", "Maint2026!");
        User operatorUser = temp.Context.Users.GetById("170000005")!;
        UserSession operatorSession = new() { Usuario = operatorUser };

        temp.Context.MaintainerService.SaveProvider(operatorSession, new Provider
        {
            IdProv = provId,
            Nombre = "PROVEEDOR PROTEGIDO SPA EDIT",
            Direccion = "Av. Libertad 200",
            Correo = "contacto@protegido.cl",
            Activo = false // Intento de desactivación por usuario no admin debe ignorarse
        });

        temp.Context.MaintainerService.SaveRequester(operatorSession, new Requester
        {
            IdSol = reqId,
            Alias = "FIRMA.SEG",
            Nombre = "Mario",
            ApellidoPaterno = "Rojas",
            ApellidoMaterno = "Vega",
            Telefono = "+56 32 2229999",
            Correo = "mrojas@cambiaso.cl",
            FirmaBytes = null,
            Activo = false // Intento de desactivación o borrado accidental de firma debe preservar estado y firma originales
        });

        Provider updatedProv = Assert.Single(temp.Context.MaintainerService.GetProviders(includeInactive: true), p => p.IdProv == provId);
        Assert.Equal("PROVEEDOR PROTEGIDO SPA EDIT", updatedProv.Nombre);
        Assert.True(updatedProv.Activo);

        Requester updatedReq = Assert.Single(temp.Context.MaintainerService.GetRequesters(includeInactive: true), r => r.IdSol == reqId);
        Assert.Equal("+56 32 2229999", updatedReq.Telefono);
        Assert.True(updatedReq.Activo);
        Assert.Equal("firma_original.png", updatedReq.FirmaNombre);
        Assert.Equal(originalSignature, updatedReq.FirmaBytes);
    }

    [Fact]
    public void SystemConfigService_RevertTemporaryConfiguration_SucceedsAfterSwitchingToSeparateDatabase()
    {
        using TempTestDatabase temp = new();
        UserSession admin = temp.Context.AuthService.Login("admin", "Admin2026!").Session!;
        string secondDbPath = Path.Combine(Path.GetTempPath(), $"sispro_temp_switch_{Guid.NewGuid():N}.db");

        try
        {
            AppSettings tempSettings = new()
            {
                DatabasePath = secondDbPath,
                CompanyName = "BASE TEMPORAL QA",
                CompanyRut = temp.Context.Settings.CompanyRut,
                CompanyDepartment = temp.Context.Settings.CompanyDepartment,
                CompanyAddress = temp.Context.Settings.CompanyAddress,
                CompanyCity = temp.Context.Settings.CompanyCity
            };

            SystemConfigTestResult applyRes = temp.Context.SystemConfigService.ApplyTemporaryConfiguration(admin, tempSettings);
            Assert.True(applyRes.Succeeded);
            Assert.True(temp.Context.SystemConfigService.HasTemporaryChanges);
            Assert.Equal(Path.GetFullPath(secondDbPath), Path.GetFullPath(temp.Context.Settings.DatabasePath));

            // La base temporal nueva no tiene al administrador original; revertir debe validar contra el snapshot original.
            temp.Context.SystemConfigService.RevertTemporaryConfiguration(admin);
            Assert.False(temp.Context.SystemConfigService.HasTemporaryChanges);
            Assert.Equal(Path.GetFullPath(temp.DbPath), Path.GetFullPath(temp.Context.Settings.DatabasePath));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (string suffix in new[] { string.Empty, "-wal", "-shm" })
            {
                string candidate = secondDbPath + suffix;
                if (File.Exists(candidate))
                {
                    try { File.Delete(candidate); } catch { /* ignore cleanup races */ }
                }
            }
        }
    }

    [Fact]
    public void WorkOrderRepository_GetByIds_LoadsChunkedDetailsAndApprovalsInOrder()
    {
        using TempTestDatabase temp = new();
        UserSession admin = temp.Context.AuthService.Login("admin", "Admin2026!").Session!;

        int provId = temp.Context.MaintainerService.SaveProvider(admin, new Provider { Nombre = "PROVEEDOR BATCH QA" });
        int solId = temp.Context.MaintainerService.SaveRequester(admin, new Requester { Alias = "SOL.BATCH", Nombre = "Ana", ApellidoPaterno = "Lagos" });
        AssetNode root = temp.Context.AssetTree.GetById(1)!;
        IReadOnlyList<AssetNode> children = temp.Context.MaintainerService.GetAssetChildren(root.IdActivo, includeInactive: false);
        int n2 = children.Count > 0 ? children[0].IdActivo : temp.Context.AssetTreeService.AddChild(admin, root.IdActivo, "PLANTA BATCH QA", AssetNodeTypes.Planta);

        List<int> createdIds = [];
        for (int i = 0; i < 6; i++)
        {
            int idOt = temp.Context.WorkOrderService.Create(admin, new WorkOrder
            {
                NumeroOt = 91000 + i,
                IdProv = provId,
                IdSol = solId,
                FechaOt = new DateTime(2026, 12, 1).AddDays(i),
                ValorNeto = 10000m * (i + 1),
                IdNivel = 2,
                IdN1 = root.IdActivo,
                IdN2 = n2,
                Detalles =
                [
                    new WorkOrderDetail { Cantidad = 1 + i, Descripcion = $"Detalle A-{i}" },
                    new WorkOrderDetail { Cantidad = 2 + i, Descripcion = $"Detalle B-{i}" }
                ]
            });
            temp.Context.WorkOrders.SetApproval(idOt, admin.Usuario.IdUsuario, ApprovalType.Jefatura, true);
            createdIds.Add(idOt);
        }

        IReadOnlyList<WorkOrder> batch = temp.Context.WorkOrders.GetByIds(createdIds);
        Assert.Equal(6, batch.Count);
        foreach (WorkOrder wo in batch)
        {
            Assert.Equal(2, wo.Detalles.Count);
            Assert.Single(wo.VistosBuenos);
        }
    }
}
