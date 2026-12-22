using System.Text.Json;
using Sispro.Core.Diagnostics;
using Sispro.Core.Dtos;
using Sispro.Core.Interfaces;
using Sispro.Data.Database;
using Sispro.Data.Repositories;

namespace Sispro.Services;

public sealed class AppSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string DefaultSettingsFilePath => AppRuntimePaths.SettingsFilePath;

    public static AppSettings Load(string? settingsPath = null)
    {
        string path = settingsPath ?? DefaultSettingsFilePath;
        AppSettings settings = new();

        if (File.Exists(path))
        {
            try
            {
                string json = File.ReadAllText(path);
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded is not null)
                {
                    settings = loaded;
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("Configuración", $"No se pudo leer '{path}'; se aplicarán parámetros predeterminados.", ex);
            }
        }

        if (string.IsNullOrWhiteSpace(settings.DatabasePath) || !File.Exists(settings.DatabasePath))
        {
            settings.DatabasePath = ResolveDefaultDatabasePath();
        }

        return settings;
    }

    public static void Save(AppSettings settings, string? settingsPath = null)
    {
        string path = settingsPath ?? DefaultSettingsFilePath;
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(path, json);
    }

    public static string ResolveDefaultDatabasePath()
    {
        string baseDir = AppRuntimePaths.BaseDirectory;
        string targetDb = AppRuntimePaths.DefaultDatabasePath;
        if (AppRuntimePaths.IsPortable)
        {
            string? portableDataDir = Path.GetDirectoryName(targetDb);
            if (!string.IsNullOrEmpty(portableDataDir))
            {
                Directory.CreateDirectory(portableDataDir);
            }

            if (File.Exists(targetDb))
            {
                return targetDb;
            }

            string repoSeedPortable = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "data", "sispro.db"));
            if (File.Exists(repoSeedPortable))
            {
                File.Copy(repoSeedPortable, targetDb, overwrite: false);
            }

            return targetDb;
        }

        string[] candidates =
        [
            targetDb,
            Path.Combine(baseDir, "Data", "sispro.db"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "data", "sispro.db"))
        ];

        string userDb = candidates[0];
        if (File.Exists(userDb))
        {
            return userDb;
        }

        // Copy bundled initial database to writable LocalAppData so installed app under Program Files works without admin rights
        foreach (string seed in candidates.Skip(1))
        {
            if (File.Exists(seed))
            {
                string? userDir = Path.GetDirectoryName(userDb);
                if (!string.IsNullOrEmpty(userDir))
                {
                    Directory.CreateDirectory(userDir);
                }

                File.Copy(seed, userDb, overwrite: false);
                return userDb;
            }
        }

        return userDb;
    }
}

public sealed class SisproApplicationContext : IDisposable
{
    public AppSettings Settings { get; private set; }
    public SqliteConnectionFactory ConnectionFactory { get; private set; }
    public SisproSyncHub SyncHub { get; private set; }
    public IUserRepository Users { get; private set; }
    public IUserProfileRepository UserProfiles { get; private set; }
    public IGroupRepository Groups { get; private set; }
    public IProviderRepository Providers { get; private set; }
    public IRequesterRepository Requesters { get; private set; }
    public IAssetTreeRepository AssetTree { get; private set; }
    public IWorkOrderRepository WorkOrders { get; private set; }
    public IAuditRepository Audit { get; private set; }
    public ISystemConfigRepository SystemConfig { get; private set; }

    public AuthService AuthService { get; private set; }
    public WorkOrderService WorkOrderService { get; private set; }
    public MaintainerService MaintainerService { get; private set; }
    public AssetTreeService AssetTreeService { get; private set; }
    public UserManagementService UserManagementService { get; private set; }
    public UserProfileService UserProfileService { get; private set; }
    public GroupManagementService GroupManagementService { get; private set; }
    public ExcelExportService ExcelExportService { get; private set; }
    public PdfExportService PdfExportService { get; private set; }
    public WordExportService WordExportService { get; private set; }
    public CsvExportService CsvExportService { get; private set; }
    public DocumentExportService DocumentExportService { get; private set; }
    public PrintService PrintService { get; private set; }
    public IMdbTableReader MdbTableReader { get; private set; }
    public MdbImportService MdbImportService { get; private set; }
    public IAccessProviderGateway AccessGateway { get; private set; }
    public AccessProviderService AccessProviderService { get; private set; }
    public SystemConfigService SystemConfigService { get; private set; }

    public event EventHandler<bool>? ConfigurationChanged;

    public UserSession? CurrentSession { get; set; }

    public SisproApplicationContext(AppSettings settings, InitialAdminSeedOptions? initialAdmin = null)
    {
        Settings = settings;
        ConnectionFactory = new SqliteConnectionFactory(settings.DatabasePath);
        SchemaInitializer.EnsureInitialized(ConnectionFactory, initialAdmin);
        SyncHub = new SisproSyncHub(ConnectionFactory);

        Users = new UserRepository(ConnectionFactory);
        UserProfiles = new UserProfileRepository(ConnectionFactory);
        Groups = new GroupRepository(ConnectionFactory);
        Providers = new ProviderRepository(ConnectionFactory);
        Requesters = new RequesterRepository(ConnectionFactory);
        AssetTree = new AssetTreeRepository(ConnectionFactory);
        WorkOrders = new WorkOrderRepository(ConnectionFactory);
        Audit = new AuditRepository(ConnectionFactory);
        SystemConfig = new SystemConfigRepository(ConnectionFactory);

        SystemConfigService = new SystemConfigService(this);
        SystemConfigService.LoadFromDatabaseIntoSettings(Settings);

        AuthService = new AuthService(Users, Audit);
        WorkOrderService = new WorkOrderService(WorkOrders, Providers, Requesters, AssetTree, Audit, SyncHub, Users);
        MaintainerService = new MaintainerService(Providers, Requesters, AssetTree, Audit, SyncHub, WorkOrders, Users);
        AssetTreeService = new AssetTreeService(AssetTree, Users, Audit, SyncHub, WorkOrders, Providers);
        UserManagementService = new UserManagementService(Users, Requesters, Audit, Groups, SyncHub, UserProfiles);
        UserProfileService = new UserProfileService(UserProfiles, Users, Audit, SyncHub);
        GroupManagementService = new GroupManagementService(Groups, Users, Audit, SyncHub);
        ExcelExportService = new ExcelExportService(settings);
        PdfExportService = new PdfExportService(settings);
        WordExportService = new WordExportService(settings);
        CsvExportService = new CsvExportService();
        DocumentExportService = new DocumentExportService(ExcelExportService, PdfExportService, WordExportService, CsvExportService);
        PrintService = new PrintService(settings);
        AccessGateway = new Jet32AccessProviderGateway();
        MdbTableReader = new Jet32MdbTableReader(AccessGateway as Jet32AccessProviderGateway);
        MdbImportService = new MdbImportService(ConnectionFactory, Providers, Requesters, Audit, MdbTableReader, SyncHub, Users);
        AccessProviderService = new AccessProviderService(AccessGateway, Providers, Audit, SyncHub, Users);
    }

    public void ReloadDatabase(string newDatabasePath, bool preserveProvidedCompanySettings = false, bool suppressNotifications = false)
    {
        Settings.DatabasePath = newDatabasePath;
        AppSettingsStore.Save(Settings);

        AttachDatabaseServices(newDatabasePath);
        if (!preserveProvidedCompanySettings)
        {
            SystemConfigService.LoadFromDatabaseIntoSettings(Settings);
        }

        if (!suppressNotifications)
        {
            SyncHub.Publish(Sispro.Core.Enums.DataChangeKind.All, "RECARGAR_BASE_DATOS");
            NotifyConfigurationChanged(isTemporary: false);
        }
    }

    internal void SwitchDatabaseTemporary(string temporaryDatabasePath, AppSettings temporaryValues)
    {
        Settings.DatabasePath = temporaryDatabasePath;
        Settings.AccessDatabasePath = temporaryValues.AccessDatabasePath;
        Settings.SyncAccessChangesToSqlite = temporaryValues.SyncAccessChangesToSqlite;
        Settings.CompanyName = temporaryValues.CompanyName;
        Settings.CompanyRut = temporaryValues.CompanyRut;
        Settings.CompanyDepartment = temporaryValues.CompanyDepartment;
        Settings.CompanyAddress = temporaryValues.CompanyAddress;
        Settings.CompanyCity = temporaryValues.CompanyCity;

        AttachDatabaseServices(temporaryDatabasePath);
        SyncHub.Publish(Sispro.Core.Enums.DataChangeKind.All, "APLICAR_CONFIGURACION_TEMPORAL");
        NotifyConfigurationChanged(isTemporary: true);
    }

    public void SaveAccessDatabaseSettings(string accessMdbPath, bool syncToSqlite, string modifiedBy)
    {
        string normalized = string.IsNullOrWhiteSpace(accessMdbPath)
            ? string.Empty
            : Path.GetFullPath(accessMdbPath.Trim());
        Settings.AccessDatabasePath = normalized;
        Settings.SyncAccessChangesToSqlite = syncToSqlite;
        AppSettingsStore.Save(Settings);

        Dictionary<string, string> kv = new(StringComparer.OrdinalIgnoreCase)
        {
            [SystemConfigService.KeyAccessDatabasePath] = normalized,
            [SystemConfigService.KeySyncAccessChangesToSqlite] = syncToSqlite ? bool.TrueString : bool.FalseString
        };
        SystemConfig.SaveAll(kv, modifiedBy);
        NotifyConfigurationChanged(isTemporary: false);
    }

    internal void NotifyConfigurationChanged(bool isTemporary)
    {
        ConfigurationChanged?.Invoke(this, isTemporary);
    }

    private void AttachDatabaseServices(string databasePath)
    {
        ConnectionFactory = new SqliteConnectionFactory(databasePath);
        SchemaInitializer.EnsureInitialized(ConnectionFactory);
        SyncHub.AttachDatabase(ConnectionFactory);

        Users = new UserRepository(ConnectionFactory);
        UserProfiles = new UserProfileRepository(ConnectionFactory);
        Groups = new GroupRepository(ConnectionFactory);
        Providers = new ProviderRepository(ConnectionFactory);
        Requesters = new RequesterRepository(ConnectionFactory);
        AssetTree = new AssetTreeRepository(ConnectionFactory);
        WorkOrders = new WorkOrderRepository(ConnectionFactory);
        Audit = new AuditRepository(ConnectionFactory);
        SystemConfig = new SystemConfigRepository(ConnectionFactory);

        AuthService = new AuthService(Users, Audit);
        WorkOrderService = new WorkOrderService(WorkOrders, Providers, Requesters, AssetTree, Audit, SyncHub, Users);
        MaintainerService = new MaintainerService(Providers, Requesters, AssetTree, Audit, SyncHub, WorkOrders, Users);
        AssetTreeService = new AssetTreeService(AssetTree, Users, Audit, SyncHub, WorkOrders, Providers);
        UserManagementService = new UserManagementService(Users, Requesters, Audit, Groups, SyncHub, UserProfiles);
        UserProfileService = new UserProfileService(UserProfiles, Users, Audit, SyncHub);
        GroupManagementService = new GroupManagementService(Groups, Users, Audit, SyncHub);
        ExcelExportService = new ExcelExportService(Settings);
        PdfExportService = new PdfExportService(Settings);
        WordExportService = new WordExportService(Settings);
        CsvExportService = new CsvExportService();
        DocumentExportService = new DocumentExportService(ExcelExportService, PdfExportService, WordExportService, CsvExportService);
        PrintService = new PrintService(Settings);
        AccessGateway ??= new Jet32AccessProviderGateway();
        MdbTableReader ??= new Jet32MdbTableReader(AccessGateway as Jet32AccessProviderGateway);
        MdbImportService = new MdbImportService(ConnectionFactory, Providers, Requesters, Audit, MdbTableReader, SyncHub, Users);
        AccessProviderService = new AccessProviderService(AccessGateway, Providers, Audit, SyncHub, Users);
    }

    public void Dispose()
    {
        AccessGateway.Dispose();
        SyncHub.Dispose();
    }
}
