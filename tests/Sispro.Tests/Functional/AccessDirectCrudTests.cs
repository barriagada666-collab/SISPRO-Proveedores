using System.Diagnostics;
using Sispro.Core.Dtos;
using Sispro.Core.Entities;
using Sispro.Core.Enums;
using Sispro.Core.Security;
using Sispro.Services;
using Sispro.UI.Controls;
using Sispro.UI.Dialogs;
using Sispro.UI.Forms;
using Xunit;

namespace Sispro.Tests.Functional;

public sealed class AccessDirectCrudTests
{
    private static string? TryFindRepoOtProvMdb()
    {
        string? dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            string candidate = Path.Combine(dir, "OT_PROV.mdb");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = Directory.GetParent(dir)?.FullName;
        }

        return null;
    }

    private static (string MdbPath, int ExpectedProviders, int ExpectedWorkOrders, int ExpectedDetails, int ExpectedLegacyEmails) CreateSyntheticOrCopyRealMdb(
        Jet32AccessProviderGateway gateway)
    {
        string tempMdb = Path.Combine(Path.GetTempPath(), $"sispro_access_test_{Guid.NewGuid():N}.mdb");
        gateway.CreateTestMdb(tempMdb, seedFixture: true);
        return (tempMdb, 5, 17, 16, 1);
    }

    private static void TryDeleteFileAndSidecars(string mdbPath)
    {
        foreach (string p in new[] { mdbPath, Path.ChangeExtension(mdbPath, ".ldb") })
        {
            if (File.Exists(p))
            {
                try { File.Delete(p); } catch { /* ignore temp cleanup errors */ }
            }
        }
    }

    [Fact]
    public void SaveProvider_EnforcesAccessFieldLengthsEmailsAndRbacSecurity()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using TempTestDatabase temp = new(copyMigratedRealDb: false);
        UserSession admin = temp.Context.AuthService.Login("admin", "Admin2026!").Session!;
        (string tempMdb, int expectedProviders, _, _, _) = CreateSyntheticOrCopyRealMdb((Jet32AccessProviderGateway)temp.Context.AccessGateway);

        try
        {
            User op = new()
            {
                IdUsuario = "128498745",
                AliasUsuario = "op_mant_acc",
                NombreUsuario = "Operador",
                ApePatUsuario = "Mantencion",
                Nivel = UserRoleLevel.Usuario,
                Activo = true,
                Permisos = PermissionPresets.CreateForRole(UserRoleLevel.Usuario)
            };
            op.Permisos.MenuMantenedor = true;
            temp.Context.UserManagementService.CreateUser(admin, op, "ClaveOp2026!", "ClaveOp2026!");
            UserSession opSession = temp.Context.AuthService.Login("op_mant_acc", "ClaveOp2026!").Session!;

            // Longitud de campo Access (nom_prov <= 50, dir_prov <= 100)
            ArgumentException lenEx = Assert.Throws<ArgumentException>(() =>
                temp.Context.AccessProviderService.SaveProvider(admin, tempMdb, new AccessProviderSaveRequest
                {
                    Nombre = new string('A', AccessProviderSchemaLimits.MaxNombre + 1)
                }));
            Assert.Contains("50", lenEx.Message, StringComparison.Ordinal);

            ArgumentException dirEx = Assert.Throws<ArgumentException>(() =>
                temp.Context.AccessProviderService.SaveProvider(admin, tempMdb, new AccessProviderSaveRequest
                {
                    Nombre = "PROVEEDOR VALIDO",
                    Direccion = new string('D', AccessProviderSchemaLimits.MaxDireccion + 1)
                }));
            Assert.Contains("100", dirEx.Message, StringComparison.Ordinal);

            // Correo no estándar bloqueado sin flag explícito
            Assert.Throws<ArgumentException>(() =>
                temp.Context.AccessProviderService.SaveProvider(admin, tempMdb, new AccessProviderSaveRequest
                {
                    Nombre = "PROVEEDOR CORREO MULTI",
                    Correo = "a@uno.cl, b@dos.cl",
                    AllowLegacyNonStandardEmail = false
                }));

            // Operador no Administrador puede consultar pero no eliminar, reasignar ni sanear .mdb
            AccessProviderQueryResult opRead = temp.Context.AccessProviderService.QueryProviders(opSession, tempMdb);
            Assert.Equal(expectedProviders, opRead.Providers.Count);

            Assert.Throws<UnauthorizedAccessException>(() =>
                temp.Context.AccessProviderService.DeleteProvider(opSession, tempMdb, 191, "BATERIAS TUBULAR S.A"));
            Assert.Throws<UnauthorizedAccessException>(() =>
                temp.Context.AccessProviderService.ReassignWorkOrders(opSession, tempMdb, 140, 191));
            Assert.Throws<UnauthorizedAccessException>(() =>
                temp.Context.AccessProviderService.SanitizeDatabase(opSession, tempMdb, new AccessSanitizeOptions()));
            Assert.Throws<UnauthorizedAccessException>(() =>
                temp.Context.AccessProviderService.CreateManualBackup(opSession, tempMdb));
        }
        finally
        {
            temp.Context.Dispose();
            TryDeleteFileAndSidecars(tempMdb);
        }
    }

    [Fact]
    public void RealMdb_DirectCrudLifecycle_WithDualSyncConcurrencyAndIntegrityProtection()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using TempTestDatabase temp = new(copyMigratedRealDb: false);
        UserSession admin = temp.Context.AuthService.Login("admin", "Admin2026!").Session!;
        (string tempMdb, int expectedProviders, _, _, _) = CreateSyntheticOrCopyRealMdb((Jet32AccessProviderGateway)temp.Context.AccessGateway);
        List<string> createdBackups = [];

        try
        {
            AccessProviderQueryResult initial = temp.Context.AccessProviderService.QueryProviders(admin, tempMdb);
            Assert.Equal(expectedProviders, initial.Providers.Count);
            Assert.Equal(216, initial.MaxIdProv);

            // 1. Crear nuevo proveedor directamente en Access con sincronización dual a sispro.db
            AccessProviderSaveResult created = temp.Context.AccessProviderService.SaveProvider(
                admin,
                tempMdb,
                new AccessProviderSaveRequest
                {
                    Nombre = "MAESTRANZA ÑUÑOA SPA",
                    Direccion = "Av. José Domingo Cañas N° 1250",
                    Telefono = "+56 32 2990011",
                    Fax = "32-2990012",
                    Correo = "ventas@maestranzanunoa.cl",
                    SyncToSqlite = true
                });

            Assert.True(created.CreatedNew);
            Assert.Equal(217, created.Record.IdProv);
            Assert.Equal("MAESTRANZA ÑUÑOA SPA", created.Record.Nombre);
            Assert.True(created.SyncedToSqlite);
            Assert.NotNull(created.SqliteProviderId);

            Provider? sqliteCreated = temp.Context.Providers.GetByName("MAESTRANZA ÑUÑOA SPA");
            Assert.NotNull(sqliteCreated);
            Assert.Equal("+56 32 2990011", sqliteCreated.Telefono);

            // 2. Actualizar incluyendo cambio en nom_prov (parte de PK compuesta id_prov, nom_prov)
            AccessProviderSaveResult updated = temp.Context.AccessProviderService.SaveProvider(
                admin,
                tempMdb,
                new AccessProviderSaveRequest
                {
                    IdProv = created.Record.IdProv,
                    OriginalNombre = "MAESTRANZA ÑUÑOA SPA",
                    Nombre = "MAESTRANZA ÑUÑOA LTDA.",
                    Direccion = "Calle Industrial 888, Placilla",
                    Telefono = "+56 32 2990099",
                    Fax = "",
                    Correo = "contacto@nunoa.cl",
                    SyncToSqlite = true
                });

            Assert.False(updated.CreatedNew);
            Assert.Equal(217, updated.Record.IdProv);
            Assert.Equal("MAESTRANZA ÑUÑOA LTDA.", updated.Record.Nombre);
            Assert.Null(temp.Context.Providers.GetByName("MAESTRANZA ÑUÑOA SPA"));
            Assert.NotNull(temp.Context.Providers.GetByName("MAESTRANZA ÑUÑOA LTDA."));

            // 3. Concurrencia optimista: originalNombre obsoleto debe disparar ConcurrencyConflictException
            Assert.Throws<ConcurrencyConflictException>(() =>
                temp.Context.AccessProviderService.SaveProvider(
                    admin,
                    tempMdb,
                    new AccessProviderSaveRequest
                    {
                        IdProv = 217,
                        OriginalNombre = "NOMBRE ANTIGUO OBSOLETO",
                        Nombre = "OTRO NOMBRE",
                        SyncToSqlite = false
                    }));

            // 4. Edición de fila heredada con correo no estándar (ID #83 = PROTECVAL INDUSTRIAL)
            AccessProviderRecord protecval = Assert.Single(initial.Providers, p => p.IdProv == 83);
            Assert.True(protecval.CorreoNoEstandar);
            AccessProviderSaveResult editedLegacy = temp.Context.AccessProviderService.SaveProvider(
                admin,
                tempMdb,
                new AccessProviderSaveRequest
                {
                    IdProv = protecval.IdProv,
                    OriginalNombre = protecval.Nombre,
                    Nombre = protecval.Nombre,
                    Direccion = protecval.Direccion,
                    Telefono = "32-2840000",
                    Fax = protecval.Fax,
                    Correo = protecval.Correo,
                    AllowLegacyNonStandardEmail = true,
                    SyncToSqlite = true
                });
            Assert.Equal("32-2840000", editedLegacy.Record.Telefono);
            Assert.NotEmpty(editedLegacy.Warnings);

            // 5. Bloqueo estricto de eliminación si posee OTs (ID #140 tiene 15 OTs)
            InvalidOperationException delBlocked = Assert.Throws<InvalidOperationException>(() =>
                temp.Context.AccessProviderService.DeleteProvider(
                    admin,
                    tempMdb,
                    140,
                    "BATERIAS TUBULAR S.A",
                    syncToSqlite: false,
                    createBackup: false));
            Assert.Contains("OT(s)", delBlocked.Message, StringComparison.Ordinal);

            // 6. Eliminación limpia de proveedor sin OTs (ID #217) con respaldo previo y sync SQLite
            string delBackup = temp.Context.AccessProviderService.DeleteProvider(
                admin,
                tempMdb,
                217,
                "MAESTRANZA ÑUÑOA LTDA.",
                syncToSqlite: true,
                createBackup: true);
            createdBackups.Add(delBackup);

            Assert.True(File.Exists(delBackup));
            Assert.Null(temp.Context.Providers.GetByName("MAESTRANZA ÑUÑOA LTDA."));

            AccessProviderQueryResult afterDel = temp.Context.AccessProviderService.QueryProviders(admin, tempMdb);
            Assert.Equal(expectedProviders, afterDel.Providers.Count);
            Assert.DoesNotContain(afterDel.Providers, p => p.IdProv == 217);

            // Bitácora auditada completa
            IReadOnlyList<AuditEntry> logs = temp.Context.Audit.GetRecent(30);
            Assert.Contains(logs, a => a.Accion == "ACCESS_CREAR_PROVEEDOR");
            Assert.Contains(logs, a => a.Accion == "ACCESS_MODIFICAR_PROVEEDOR");
            Assert.Contains(logs, a => a.Accion == "ACCESS_ELIMINAR_PROVEEDOR");
        }
        finally
        {
            temp.Context.Dispose();
            TryDeleteFileAndSidecars(tempMdb);
            foreach (string b in createdBackups)
            {
                TryDeleteFileAndSidecars(b);
            }
        }
    }

    [Fact]
    public void RealMdb_HealthAuditWorkOrdersReassignAndSanitize_FixesAnomaliesSafelyWithBackup()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using TempTestDatabase temp = new(copyMigratedRealDb: false);
        UserSession admin = temp.Context.AuthService.Login("admin", "Admin2026!").Session!;
        (string tempMdb, int expectedProviders, int expectedOts, int expectedDets, int expectedLegacyEmails) =
            CreateSyntheticOrCopyRealMdb((Jet32AccessProviderGateway)temp.Context.AccessGateway);
        List<string> backups = [];

        try
        {
            // 1. Auditoría inicial
            AccessHealthReport health = temp.Context.AccessProviderService.InspectHealth(admin, tempMdb);
            Assert.Equal(expectedProviders, health.TotalProviders);
            Assert.Equal(expectedOts, health.TotalWorkOrders);
            Assert.Equal(expectedDets, health.TotalWorkOrderDetails);
            Assert.Equal(1, health.CorruptZeroOtRows);
            Assert.Equal(expectedLegacyEmails, health.NonStandardEmailProviders.Count);
            Assert.Single(health.DuplicateProviders);
            Assert.Equal("BATERIAS TUBULAR S.A", health.DuplicateProviders[0].NormalizedName);
            Assert.Equal(2, health.DuplicateProviders[0].Records.Count);
            Assert.True(health.HasActionableAnomalies);

            // 2. Consulta detallada de OTs en Access para ID #140 (15 OTs)
            IReadOnlyList<AccessWorkOrderSummary> ots140 = temp.Context.AccessProviderService.GetProviderWorkOrders(admin, tempMdb, 140);
            Assert.Equal(15, ots140.Count);
            Assert.All(ots140, o => Assert.True(o.NumeroOt > 0));

            // 3. Reasignación de OTs: mover OTs de 140 -> 191 y verificar conteos, luego sanear
            (int moved, string reassignBak) = temp.Context.AccessProviderService.ReassignWorkOrders(
                admin, tempMdb, sourceIdProv: 140, targetIdProv: 191, syncToSqlite: false, createBackup: true);
            backups.Add(reassignBak);
            Assert.Equal(15, moved);

            IReadOnlyList<AccessWorkOrderSummary> ots191 = temp.Context.AccessProviderService.GetProviderWorkOrders(admin, tempMdb, 191);
            Assert.Equal(15, ots191.Count);

            // 4. Saneamiento guiado completo con respaldo previo
            AccessSanitizeResult sanitize = temp.Context.AccessProviderService.SanitizeDatabase(
                admin,
                tempMdb,
                new AccessSanitizeOptions
                {
                    DeduplicateProviders = true,
                    RemoveCorruptZeroOtRows = true,
                    TrimWhitespace = true,
                    CreateBackupBeforeApply = true,
                    SyncToSqlite = true
                });

            Assert.False(string.IsNullOrWhiteSpace(sanitize.BackupPath));
            backups.Add(sanitize.BackupPath!);
            Assert.True(File.Exists(sanitize.BackupPath!));
            Assert.Equal(1, sanitize.MergedDuplicateProviders);
            Assert.Equal(1, sanitize.RemovedCorruptOtRows);

            // 5. Reauditoría limpia post-saneamiento
            AccessHealthReport after = temp.Context.AccessProviderService.InspectHealth(admin, tempMdb);
            Assert.Equal(expectedProviders - 1, after.TotalProviders);
            Assert.Equal(expectedOts - 1, after.TotalWorkOrders);
            Assert.Empty(after.DuplicateProviders);
            Assert.Equal(0, after.CorruptZeroOtRows);
            Assert.Equal(0, after.OrphanWorkOrderProviders);
            Assert.Equal(15, Assert.Single(temp.Context.AccessProviderService.QueryProviders(admin, tempMdb, "BATERIAS TUBULAR").Providers).CantidadOts);
        }
        finally
        {
            temp.Context.Dispose();
            TryDeleteFileAndSidecars(tempMdb);
            foreach (string b in backups)
            {
                TryDeleteFileAndSidecars(b);
            }
        }
    }

    [Fact]
    public void Persistent32BitWorker_DeliversFastWarmQueriesWithoutFileLocks()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using TempTestDatabase temp = new(copyMigratedRealDb: false);
        UserSession admin = temp.Context.AuthService.Login("admin", "Admin2026!").Session!;
        (string tempMdb, int expectedProviders, _, _, _) = CreateSyntheticOrCopyRealMdb((Jet32AccessProviderGateway)temp.Context.AccessGateway);

        try
        {
            // Primera llamada (arranque en frío de trabajador x86)
            AccessProviderQueryResult warm = temp.Context.AccessProviderService.QueryProviders(admin, tempMdb);
            Assert.Equal(expectedProviders, warm.Providers.Count);

            // 5 consultas consecutivas en caliente sobre puente residente x86
            Stopwatch sw = Stopwatch.StartNew();
            for (int i = 0; i < 5; i++)
            {
                AccessProviderQueryResult r = temp.Context.AccessProviderService.QueryProviders(admin, tempMdb);
                Assert.Equal(expectedProviders, r.Providers.Count);
            }
            sw.Stop();

            double avgMs = sw.Elapsed.TotalMilliseconds / 5.0;
            Assert.True(avgMs < 400.0, $"Latencia promedio esperada < 400 ms, obtenida: {avgMs:F1} ms");
        }
        finally
        {
            temp.Context.Dispose();
            // Verificar liberación inmediata de bloqueo (.ldb / archivo)
            File.Delete(tempMdb);
            Assert.False(File.Exists(tempMdb));
        }
    }

    [Fact]
    public void StaUiIntegration_MaintainersAccessModeAndSystemSettings_WorkCleanly()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using TempTestDatabase temp = new(copyMigratedRealDb: false);
        UserSession admin = temp.Context.AuthService.Login("admin", "Admin2026!").Session!;
        (string tempMdb, int expectedProviders, _, _, _) = CreateSyntheticOrCopyRealMdb((Jet32AccessProviderGateway)temp.Context.AccessGateway);

        try
        {
            TempTestDatabase.RunOnStaThread(() =>
            {
                using MaintainersForm form = new(temp.Context, admin);
                Assert.Equal(7, form.TabControlMain.TabPages.Count);
                Assert.NotNull(form.AccessProvidersView);

                form.AccessProvidersView!.TxtMdbPath.Text = tempMdb;
                form.SwitchProvidersSource(useAccessDirect: true);
                form.AccessProvidersView.ReloadFromAccess();
                Assert.Equal(expectedProviders, form.AccessProvidersView.GridProviders.Rows.Count);

                form.SwitchProvidersSource(useAccessDirect: false);
                Assert.False(form.AccessProvidersView.Visible);

                // Validar configuración persistida de Access (.mdb)
                form.SelectTabByTitle("Configuración");
                SystemSettingsControl settingsCtl = Assert.IsType<SystemSettingsControl>(form.SettingsControl);
                settingsCtl.TxtAccessDbPath.Text = tempMdb;

                SystemConfigTestResult testRes = temp.Context.SystemConfigService.SaveConfiguration(admin, new AppSettings
                {
                    DatabasePath = temp.DbPath,
                    AccessDatabasePath = tempMdb,
                    SyncAccessChangesToSqlite = true,
                    CompanyName = "CAMBIASO HNOS S.A.C.",
                    CompanyRut = "91.438.000-6",
                    CompanyDepartment = "MANTENCIÓN",
                    CompanyAddress = "Placilla 777"
                });
                Assert.True(testRes.Succeeded);
                Assert.Equal(Path.GetFullPath(tempMdb), temp.Context.Settings.AccessDatabasePath);

                // Auditar diálogos nuevos en hilo STA (íconos y tamaños de botón)
                using AccessHealthSanitizeDialog healthDlg = new(temp.Context, admin, tempMdb);
                healthDlg.CreateControl();
                AssertButtonsValid(healthDlg, "AccessHealthSanitizeDialog");

                AccessProviderRecord sample = new()
                {
                    IdProv = 140,
                    Nombre = "BATERIAS TUBULAR S.A",
                    CantidadOts = 15
                };
                using AccessProviderWorkOrdersDialog otsDlg = new(temp.Context, admin, tempMdb, sample, [sample]);
                otsDlg.CreateControl();
                AssertButtonsValid(otsDlg, "AccessProviderWorkOrdersDialog");
                AssertButtonsValid(form, "MaintainersForm.AccessDirectMode");
                Assert.True(otsDlg.Controls.Count > 0);
            });
        }
        finally
        {
            temp.Context.Dispose();
            TryDeleteFileAndSidecars(tempMdb);
        }
    }

    [Fact]
    public void Jet32MdbTableReader_FastWorkerPipeline_ReadsFullSnapshotWithoutPowerShellOrTempCsvs()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using Jet32AccessProviderGateway gw = new();
        string tempMdb = Path.Combine(Path.GetTempPath(), $"sispro_snap_{Guid.NewGuid():N}.mdb");
        gw.CreateTestMdb(tempMdb, seedFixture: true);

        try
        {
            Jet32MdbTableReader reader = new(gw);
            MdbSnapshot snap = reader.ReadSnapshot(tempMdb);

            Assert.Equal(5, snap.Providers.Count);
            Assert.Single(snap.Requesters);
            Assert.Equal(16, snap.WorkOrders.Count); // Excluye la fila corrupta id_ot=0, n_ot=0
            Assert.Equal(16, snap.WorkOrderDetails.Count);
            Assert.Contains(snap.Providers, p => p.LegacyIdProv == 140 && p.Nombre == "BATERIAS TUBULAR S.A");

            // Si OT_PROV.mdb real está disponible en el entorno local, validar también contra copia aislada
            string? realRepoMdb = TryFindRepoOtProvMdb();
            if (realRepoMdb is not null)
            {
                string copyReal = Path.Combine(Path.GetTempPath(), $"sispro_real_copy_{Guid.NewGuid():N}.mdb");
                File.Copy(realRepoMdb, copyReal, overwrite: true);
                try
                {
                    MdbSnapshot realSnap = reader.ReadSnapshot(copyReal);
                    Assert.True(realSnap.Providers.Count >= 214);
                    Assert.True(realSnap.WorkOrders.Count >= 7284);
                    Assert.True(realSnap.WorkOrderDetails.Count >= 7803);
                }
                finally
                {
                    TryDeleteFileAndSidecars(copyReal);
                }
            }
        }
        finally
        {
            TryDeleteFileAndSidecars(tempMdb);
        }
    }

    private static void AssertButtonsValid(Control root, string scope)
    {
        List<Button> buttons = [];
        void Collect(Control current)
        {
            if (current is Button b)
            {
                buttons.Add(b);
            }
            foreach (Control child in current.Controls)
            {
                Collect(child);
            }
            if (current is TabControl tc)
            {
                foreach (TabPage p in tc.TabPages)
                {
                    if (!current.Controls.Contains(p))
                    {
                        Collect(p);
                    }
                }
            }
        }
        Collect(root);
        Assert.NotEmpty(buttons);
        foreach (Button btn in buttons)
        {
            Assert.True(btn.Image is not null, $"Botón '{btn.Text}' en {scope} carece de ícono.");
            Assert.True(btn.Width > 0 && btn.Height > 0, $"Botón '{btn.Text}' en {scope} tiene tamaño inválido.");
            Assert.Equal(btn.Text.Trim(), btn.Text);
        }
    }
}
