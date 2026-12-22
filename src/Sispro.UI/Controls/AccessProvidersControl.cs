using System.ComponentModel;
using System.Drawing;
using Sispro.Core.Dtos;
using Sispro.Core.Validation;
using Sispro.Services;
using Sispro.UI.Dialogs;
using Sispro.UI.Theme;

namespace Sispro.UI.Controls;

/// <summary>
/// Panel de CRUD directo en vivo sobre la tabla Proveedores de Microsoft Access (.mdb / .accdb),
/// utilizando el puente persistente de 32 bits (Sispro.AccessWorker.exe) con validación de límites exactos,
/// protección referencial contra OT_PROV, auditoría, respaldo previo y sincronización dual opcional con sispro.db.
/// </summary>
public sealed class AccessProvidersControl : UserControl
{
    private readonly SisproApplicationContext _ctx;
    private readonly UserSession _session;
    private readonly bool _isAdmin;
    private readonly ToolTip _toolTip = new();

    private readonly TextBox _txtMdbPath;
    private readonly Label _lblConnStatus;
    private readonly Label _lblCountSummary;
    private readonly CheckBox _chkSyncSqlite;
    private readonly CheckBox _chkOnlyAnomalies;
    private readonly TextBox _txtSearch;

    private readonly Label _lblSelectedId;
    private readonly Label _lblLegacyMailWarning;
    private readonly TextBox _txtNombre;
    private readonly TextBox _txtDireccion;
    private readonly TextBox _txtTelefono;
    private readonly TextBox _txtFax;
    private readonly TextBox _txtCorreo;
    private readonly CheckBox _chkAllowLegacyEmail;

    private readonly Button _btnBrowseMdb;
    private readonly Button _btnConnect;
    private readonly Button _btnSave;
    private readonly Button _btnNew;
    private readonly Button _btnInspectOts;
    private readonly Button _btnDelete;
    private readonly Button _btnAuditSanitize;
    private readonly Button _btnBackupMdb;
    private readonly Button _btnExport;

    private readonly DataGridView _grid;
    private List<AccessProviderRecord> _allRecords = [];
    private List<AccessProviderRecord> _filteredRecords = [];
    private int _selectedIdProv;
    private string _selectedOriginalNombre = string.Empty;

    public event EventHandler? AccessCatalogChanged;

    internal Button BtnBrowseMdb => _btnBrowseMdb;
    internal Button BtnConnect => _btnConnect;
    internal Button BtnSave => _btnSave;
    internal Button BtnNew => _btnNew;
    internal Button BtnInspectOts => _btnInspectOts;
    internal Button BtnDelete => _btnDelete;
    internal Button BtnAuditSanitize => _btnAuditSanitize;
    internal Button BtnBackupMdb => _btnBackupMdb;
    internal Button BtnExport => _btnExport;
    internal TextBox TxtMdbPath => _txtMdbPath;
    internal DataGridView GridProviders => _grid;

    public AccessProvidersControl(SisproApplicationContext ctx, UserSession session)
    {
        _ctx = ctx;
        _session = session;
        _isAdmin = ctx.AccessProviderService.IsAdministrator(session);

        CambiasoTheme.EnableDoubleBuffering(this);
        BackColor = CambiasoTheme.Surface;
        Font = CambiasoTheme.BodyFont;
        Dock = DockStyle.Fill;

        TableLayoutPanel root = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 166));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // 1. Barra de conexión .mdb y sincronización dual
        Panel connPanel = new()
        {
            Dock = DockStyle.Fill,
            BackColor = CambiasoTheme.CardBackground,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(8, 6, 8, 6),
            Margin = new Padding(0, 0, 0, 6)
        };

        FlowLayoutPanel connFlow = new()
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            AutoSize = false
        };

        Label lblMdb = CambiasoTheme.CreateFieldLabel("Base Access (.mdb):");
        lblMdb.Margin = new Padding(0, 6, 6, 0);

        string resolvedDefault = AccessProviderService.ResolveDefaultAccessDatabasePath(ctx.Settings.AccessDatabasePath);
        _txtMdbPath = new TextBox
        {
            Name = "txtAccessMdbPath",
            Width = 370,
            Text = resolvedDefault,
            ReadOnly = !_isAdmin,
            PlaceholderText = @"Ej. D:\archivos qlabel\Proveedores\OT_PROV.mdb o \\fileserverp\...\OT_PROV.mdb",
            Margin = new Padding(0, 2, 6, 0)
        };

        _btnBrowseMdb = CambiasoTheme.CreateButton("Examinar...", AppIcon.Search, ButtonTone.Secondary, _toolTip, "Seleccionar archivo Microsoft Access (.mdb / .accdb)", width: 112, height: 28);
        _btnBrowseMdb.Enabled = _isAdmin;
        _btnBrowseMdb.Click += (_, _) => BrowseMdb();

        _btnConnect = CambiasoTheme.CreateButton("Conectar / Recargar", AppIcon.Refresh, ButtonTone.Accent, _toolTip, "Conectar al archivo Access configurado y recargar proveedores en vivo", width: 164, height: 28);
        _btnConnect.Click += (_, _) => ConnectAndLoad(saveConfigIfAdmin: true);

        _chkSyncSqlite = new CheckBox
        {
            Name = "chkAccessSyncSqlite",
            Text = "Sincronizar con sispro.db",
            Checked = ctx.Settings.SyncAccessChangesToSqlite,
            AutoSize = true,
            Font = CambiasoTheme.LabelFont,
            Margin = new Padding(8, 5, 10, 0),
            Enabled = _isAdmin
        };

        _lblConnStatus = new Label
        {
            AutoSize = true,
            Font = CambiasoTheme.SmallFont,
            ForeColor = CambiasoTheme.TextMuted,
            Margin = new Padding(4, 6, 0, 0),
            Text = "Presione 'Conectar / Recargar' para cargar proveedores directamente desde Access."
        };

        connFlow.Controls.AddRange([lblMdb, _txtMdbPath, _btnBrowseMdb, _btnConnect, _chkSyncSqlite, _lblConnStatus]);
        connPanel.Controls.Add(connFlow);

        // 2. Ficha directa de proveedor Access (longitudes reales Access 50/100/50/50/50)
        GroupBox grpForm = CambiasoTheme.CreateGroupBox("Ficha Directa Access (Tabla Proveedores — Longitudes Máx: 50 / 100 / 50 / 50 / 50)");
        grpForm.Dock = DockStyle.Fill;

        FlowLayoutPanel formRows = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(4, 2, 4, 2)
        };

        _lblSelectedId = new Label
        {
            Text = "Nuevo (auto MAX+1)",
            AutoSize = true,
            Font = CambiasoTheme.LabelFont,
            ForeColor = CambiasoTheme.Primary,
            BackColor = CambiasoTheme.SubtleFill,
            Padding = new Padding(8, 4, 8, 4),
            Margin = new Padding(0, 2, 8, 0)
        };

        _txtNombre = new TextBox { Name = "txtAccessProvNombre", Width = 280, MaxLength = AccessProviderSchemaLimits.MaxNombre, PlaceholderText = "Obligatorio (máx. 50 caracteres)" };
        _txtDireccion = new TextBox { Name = "txtAccessProvDireccion", Width = 370, MaxLength = AccessProviderSchemaLimits.MaxDireccion, PlaceholderText = "Dirección (máx. 100 caracteres)" };
        _txtTelefono = new TextBox { Name = "txtAccessProvTelefono", Width = 175, MaxLength = AccessProviderSchemaLimits.MaxTelefono, PlaceholderText = "Teléfono (máx. 50)" };
        _txtFax = new TextBox { Name = "txtAccessProvFax", Width = 165, MaxLength = AccessProviderSchemaLimits.MaxFax, PlaceholderText = "Fax (máx. 50)" };
        _txtCorreo = new TextBox { Name = "txtAccessProvCorreo", Width = 290, MaxLength = AccessProviderSchemaLimits.MaxCorreo, PlaceholderText = "correo@empresa.cl (máx. 50)" };
        _txtCorreo.TextChanged += (_, _) => UpdateLegacyEmailBanner();

        _chkAllowLegacyEmail = new CheckBox
        {
            Name = "chkAccessAllowLegacyEmail",
            Text = "Permitir correo no estándar heredado (varios correos, texto o web en mail_prov)",
            Checked = false,
            AutoSize = true,
            Font = CambiasoTheme.SmallFont,
            ForeColor = CambiasoTheme.TextPrimary,
            Margin = new Padding(4, 4, 10, 0)
        };

        _lblLegacyMailWarning = new Label
        {
            AutoSize = true,
            Visible = false,
            Font = CambiasoTheme.SmallFont,
            ForeColor = Color.FromArgb(146, 64, 14),
            BackColor = Color.FromArgb(254, 243, 199),
            Padding = new Padding(6, 3, 6, 3),
            Margin = new Padding(4, 2, 0, 0),
            Text = "Valor heredado no estándar detectado en mail_prov."
        };

        FlowLayoutPanel r1 = new() { AutoSize = true, WrapContents = false };
        r1.Controls.AddRange([Wrap("ID Access:", _lblSelectedId), Wrap("Nombre (50):", _txtNombre), Wrap("Dirección (100):", _txtDireccion)]);

        FlowLayoutPanel r2 = new() { AutoSize = true, WrapContents = false };
        r2.Controls.AddRange([Wrap("Teléfono (50):", _txtTelefono), Wrap("Fax (50):", _txtFax), Wrap("Correo (50):", _txtCorreo)]);

        FlowLayoutPanel r3 = new() { AutoSize = true, WrapContents = false };
        r3.Controls.AddRange([_chkAllowLegacyEmail, _lblLegacyMailWarning]);

        formRows.Controls.AddRange([r1, r2, r3]);
        grpForm.Controls.Add(formRows);

        // 3. Barra CRUD Access Directo
        FlowLayoutPanel actionBar = new()
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(0, 4, 0, 2)
        };

        _btnSave = CambiasoTheme.CreateButton("Guardar en Access", AppIcon.Save, ButtonTone.Primary, _toolTip, "Crear o actualizar este proveedor directamente en el archivo Access (.mdb)", width: 156, height: 30);
        _btnSave.Click += (_, _) => SaveCurrentProvider();

        _btnNew = CambiasoTheme.CreateButton("Nuevo / Limpiar", AppIcon.Eraser, ButtonTone.Secondary, _toolTip, "Limpiar ficha para registrar un nuevo proveedor en Access", width: 142, height: 30);
        _btnNew.Click += (_, _) => ClearForm();

        _btnInspectOts = CambiasoTheme.CreateButton("Ver OTs / Reasignar", AppIcon.WorkOrder, ButtonTone.Accent, _toolTip, "Consultar las OTs en OT_PROV del proveedor seleccionado y reasignarlas en Access", width: 174, height: 30);
        _btnInspectOts.Click += (_, _) => OpenSelectedWorkOrders();

        _btnDelete = CambiasoTheme.CreateButton("Eliminar en Access", AppIcon.Delete, ButtonTone.Danger, _toolTip, "Eliminar proveedor en Access verificando primero que tenga 0 OTs (solo Administrador)", width: 162, height: 30);
        _btnDelete.Enabled = false;
        _btnDelete.Click += (_, _) => DeleteSelectedProvider();

        _btnAuditSanitize = CambiasoTheme.CreateButton("Auditar / Sanear .mdb", AppIcon.Shield, ButtonTone.Secondary, _toolTip, "Inspeccionar duplicados, correos heredados y filas corruptas id=0 con saneamiento respaldado", width: 178, height: 30);
        _btnAuditSanitize.Click += (_, _) => OpenAuditSanitize();

        _btnBackupMdb = CambiasoTheme.CreateButton("Respaldar .mdb", AppIcon.Backup, ButtonTone.Secondary, _toolTip, "Crear copia de seguridad completa del archivo Access (.mdb) (solo Administrador)", width: 138, height: 30);
        _btnBackupMdb.Enabled = _isAdmin;
        _btnBackupMdb.Click += (_, _) => BackupMdb();

        _btnExport = CambiasoTheme.CreateButton("Exportar", AppIcon.Download, ButtonTone.Accent, _toolTip, "Exportar catálogo directo Access a Excel, PDF, Word o CSV", width: 112, height: 30);
        _btnExport.Click += (_, _) => ExportCatalog();

        actionBar.Controls.AddRange([_btnSave, _btnNew, _btnInspectOts, _btnDelete, _btnAuditSanitize, _btnBackupMdb, _btnExport]);

        // 4. Barra de búsqueda y filtro rápido
        FlowLayoutPanel filterBar = new()
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            Padding = new Padding(0, 2, 0, 2)
        };
        _txtSearch = new TextBox
        {
            Name = "txtAccessProvSearch",
            Width = 300,
            PlaceholderText = "Filtrar por ID, proveedor, dirección, teléfono o correo..."
        };
        _txtSearch.TextChanged += (_, _) => ApplyFilterAndBind();

        _chkOnlyAnomalies = new CheckBox
        {
            Text = "Solo con observaciones (duplicado / correo no estándar)",
            AutoSize = true,
            Font = CambiasoTheme.SmallFont,
            Margin = new Padding(12, 6, 12, 0)
        };
        _chkOnlyAnomalies.CheckedChanged += (_, _) => ApplyFilterAndBind();

        _lblCountSummary = new Label
        {
            AutoSize = true,
            Font = CambiasoTheme.LabelFont,
            ForeColor = CambiasoTheme.PrimaryDark,
            Margin = new Padding(4, 6, 0, 0),
            Text = "0 proveedores"
        };

        filterBar.Controls.AddRange([Wrap("Buscar:", _txtSearch), _chkOnlyAnomalies, _lblCountSummary]);

        // 5. Grilla directa Access
        GroupBox grpGrid = CambiasoTheme.CreateGroupBox("Catálogo Directo Access (.mdb) — Clic en fila para editar o clic derecho para acciones");
        grpGrid.Dock = DockStyle.Fill;

        _grid = new DataGridView
        {
            Name = "gridAccessProviders",
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AutoGenerateColumns = false
        };
        CambiasoTheme.StyleGrid(_grid);
        CambiasoTheme.EnableDoubleBuffering(_grid);
        ConfigureGridColumns();
        _grid.CellClick += (_, _) => BindSelectedFromGrid();
        _grid.SelectionChanged += (_, _) => UpdateActionStates();
        _grid.CellFormatting += Grid_CellFormatting;

        ContextMenuHelper.AttachToGrid(_grid, idx =>
        {
            if (idx < 0 || idx >= _grid.Rows.Count || _grid.Rows[idx].DataBoundItem is not AccessGridRow row)
            {
                return [];
            }

            AccessProviderRecord rec = row.Source;
            return
            [
                ContextMenuHelper.Item("Editar proveedor en Access", AppIcon.Edit, CambiasoTheme.Primary, () => { SelectRow(rec); _txtNombre.Focus(); }),
                ContextMenuHelper.Item($"Consultar OTs / Reasignar ({rec.CantidadOts})…", AppIcon.Search, CambiasoTheme.Accent, () => OpenWorkOrdersFor(rec)),
                ContextMenuHelper.Separator(),
                ContextMenuHelper.Item("Eliminar en Access…", AppIcon.Delete, CambiasoTheme.Danger, () => DeleteProviderRecord(rec), enabled: _isAdmin),
                ContextMenuHelper.Item("Nuevo proveedor Access", AppIcon.Add, CambiasoTheme.Accent, () => { ClearForm(); _txtNombre.Focus(); })
            ];
        });

        grpGrid.Controls.Add(_grid);

        root.Controls.Add(connPanel, 0, 0);
        root.Controls.Add(grpForm, 0, 1);
        root.Controls.Add(actionBar, 0, 2);
        root.Controls.Add(filterBar, 0, 3);
        root.Controls.Add(grpGrid, 0, 4);
        Controls.Add(root);

        UpdateActionStates();
    }

    public void EnsureInitialLoad()
    {
        if (_allRecords.Count > 0)
        {
            return;
        }

        string mdb = _txtMdbPath.Text.Trim();
        if (!string.IsNullOrWhiteSpace(mdb) && File.Exists(mdb))
        {
            ReloadFromAccess();
        }
    }

    public void ReloadFromAccess()
    {
        string mdb = _txtMdbPath.Text.Trim();
        if (string.IsNullOrWhiteSpace(mdb))
        {
            CambiasoTheme.ShowWarning(this, "Indique o seleccione la ruta de un archivo Microsoft Access (.mdb).");
            return;
        }

        try
        {
            AccessProviderQueryResult res = _ctx.AccessProviderService.QueryProviders(_session, mdb);
            _allRecords = [.. res.Providers];
            int noOtCount = _allRecords.Count(static p => p.CantidadOts == 0);
            _lblConnStatus.ForeColor = Color.FromArgb(21, 128, 61);
            _lblConnStatus.Text = $"Conectado ({res.OleDbProviderUsed} · {res.QueryElapsedMs} ms · Máx ID #{res.MaxIdProv} · {noOtCount} sin OTs)";
            ApplyFilterAndBind();
        }
        catch (Exception ex)
        {
            _lblConnStatus.ForeColor = CambiasoTheme.Danger;
            _lblConnStatus.Text = "Error de conexión Access (.mdb)";
            AppErrorHandler.Handle(this, "Access Directo (.mdb)", "Cargar proveedores desde Access", ex);
        }
    }

    private void ConnectAndLoad(bool saveConfigIfAdmin)
    {
        string mdb = _txtMdbPath.Text.Trim();
        ReloadFromAccess();
        if (saveConfigIfAdmin && _isAdmin && !string.IsNullOrWhiteSpace(mdb) && File.Exists(mdb))
        {
            try
            {
                _ctx.SaveAccessDatabaseSettings(mdb, _chkSyncSqlite.Checked, _session.Usuario.AliasUsuario);
            }
            catch (Exception ex)
            {
                AppErrorHandler.Handle(this, "Access Directo (.mdb)", "Guardar ruta Access activa", ex);
            }
        }
    }

    private void BrowseMdb()
    {
        using OpenFileDialog dlg = new()
        {
            Title = "Seleccionar Base de Datos Microsoft Access (.mdb / .accdb)",
            Filter = "Base de datos Access (*.mdb;*.accdb)|*.mdb;*.accdb|Todos los archivos (*.*)|*.*",
            CheckFileExists = true,
            FileName = File.Exists(_txtMdbPath.Text.Trim()) ? _txtMdbPath.Text.Trim() : string.Empty
        };

        if (dlg.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        _txtMdbPath.Text = dlg.FileName;
        ConnectAndLoad(saveConfigIfAdmin: true);
    }

    private void SaveCurrentProvider()
    {
        string mdb = _txtMdbPath.Text.Trim();
        if (string.IsNullOrWhiteSpace(mdb))
        {
            CambiasoTheme.ShowWarning(this, "Debe indicar un archivo Access (.mdb) válido antes de guardar.");
            return;
        }

        try
        {
            AccessProviderSaveResult res = _ctx.AccessProviderService.SaveProvider(
                _session,
                mdb,
                new AccessProviderSaveRequest
                {
                    IdProv = _selectedIdProv,
                    OriginalNombre = _selectedOriginalNombre,
                    Nombre = _txtNombre.Text,
                    Direccion = _txtDireccion.Text,
                    Telefono = _txtTelefono.Text,
                    Fax = _txtFax.Text,
                    Correo = _txtCorreo.Text,
                    AllowLegacyNonStandardEmail = _chkAllowLegacyEmail.Checked,
                    SyncToSqlite = _chkSyncSqlite.Checked
                });

            string syncMsg = res.SyncedToSqlite
                ? $"\nSincronizado también con sispro.db (ID SQLite #{res.SqliteProviderId})."
                : string.Empty;

            CambiasoTheme.ShowInfo(
                this,
                $"Proveedor '{res.Record.Nombre}' {(res.CreatedNew ? "creado" : "actualizado")} directamente en Access (ID #{res.Record.IdProv}).{syncMsg}");

            ReloadFromAccess();
            SelectProviderByIdAndName(res.Record.IdProv, res.Record.Nombre);
            AccessCatalogChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            AppErrorHandler.Handle(this, "Access Directo (.mdb)", "Guardar proveedor en Access", ex);
        }
    }

    private void DeleteSelectedProvider()
    {
        if (GetCurrentRowRecord() is not AccessProviderRecord rec)
        {
            CambiasoTheme.ShowWarning(this, "Seleccione un proveedor de la grilla Access para eliminar.");
            return;
        }

        DeleteProviderRecord(rec);
    }

    private void DeleteProviderRecord(AccessProviderRecord rec)
    {
        if (rec.CantidadOts > 0)
        {
            if (CambiasoTheme.Confirm(
                this,
                $"El proveedor '{rec.Nombre}' (ID #{rec.IdProv}) posee {rec.CantidadOts:N0} orden(es) de trabajo asociadas en Access (OT_PROV) y no puede eliminarse directamente.\n\n¿Desea abrir la consulta para reasignar sus OTs ahora?",
                "Proveedor con OTs Asociadas en Access"))
            {
                OpenWorkOrdersFor(rec);
            }
            return;
        }

        if (!CambiasoTheme.Confirm(
            this,
            $"¿Confirma eliminar definitivamente de Access (.mdb) el proveedor:\n\nID #{rec.IdProv} — {rec.Nombre}?\n\nSe creará un respaldo automático previo (.mdb) en la carpeta de respaldos.",
            "Confirmar Eliminación en Access (.mdb)"))
        {
            return;
        }

        try
        {
            string backup = _ctx.AccessProviderService.DeleteProvider(
                _session,
                _txtMdbPath.Text.Trim(),
                rec.IdProv,
                rec.Nombre,
                syncToSqlite: _chkSyncSqlite.Checked,
                createBackup: true);

            CambiasoTheme.ShowInfo(
                this,
                $"Proveedor '{rec.Nombre}' (ID #{rec.IdProv}) eliminado correctamente en Access.\n\nRespaldo previo:\n{backup}");
            ClearForm();
            ReloadFromAccess();
            AccessCatalogChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            AppErrorHandler.Handle(this, "Access Directo (.mdb)", "Eliminar proveedor en Access", ex);
        }
    }

    private void OpenSelectedWorkOrders()
    {
        if (GetCurrentRowRecord() is not AccessProviderRecord rec)
        {
            CambiasoTheme.ShowWarning(this, "Seleccione un proveedor en la grilla Access para consultar sus OTs.");
            return;
        }

        OpenWorkOrdersFor(rec);
    }

    private void OpenWorkOrdersFor(AccessProviderRecord rec)
    {
        using AccessProviderWorkOrdersDialog dlg = new(_ctx, _session, _txtMdbPath.Text.Trim(), rec, _allRecords);
        dlg.ShowDialog(FindForm());
        if (dlg.ChangesApplied)
        {
            ReloadFromAccess();
            AccessCatalogChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OpenAuditSanitize()
    {
        string mdb = _txtMdbPath.Text.Trim();
        if (string.IsNullOrWhiteSpace(mdb))
        {
            CambiasoTheme.ShowWarning(this, "Seleccione primero un archivo Access (.mdb) válido.");
            return;
        }

        using AccessHealthSanitizeDialog dlg = new(_ctx, _session, mdb);
        dlg.ShowDialog(FindForm());
        if (dlg.ChangesApplied)
        {
            ReloadFromAccess();
            ClearForm();
            AccessCatalogChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void BackupMdb()
    {
        string mdb = _txtMdbPath.Text.Trim();
        if (string.IsNullOrWhiteSpace(mdb) || !File.Exists(mdb))
        {
            CambiasoTheme.ShowWarning(this, "Seleccione primero un archivo Access (.mdb) existente para respaldar.");
            return;
        }

        using SaveFileDialog dlg = new()
        {
            Title = "Guardar respaldo de base de datos Access (.mdb)",
            Filter = "Base de datos Access (*.mdb;*.accdb)|*.mdb;*.accdb",
            FileName = $"{Path.GetFileNameWithoutExtension(mdb)}_respaldo_{DateTime.Now:yyyyMMdd_HHmm}{Path.GetExtension(mdb)}"
        };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            string dest = _ctx.AccessProviderService.CreateManualBackup(_session, mdb, dlg.FileName);
            CambiasoTheme.ShowInfo(this, $"Respaldo Access creado correctamente en:\n{dest}");
        }
        catch (Exception ex)
        {
            AppErrorHandler.Handle(this, "Access Directo (.mdb)", "Respaldar archivo Access", ex);
        }
    }

    private void ExportCatalog()
    {
        if (_filteredRecords.Count == 0)
        {
            CambiasoTheme.ShowWarning(this, "No hay proveedores cargados en la vista Access para exportar.");
            return;
        }

        ExportUiHelper.ShowReportExportMenu(
            _btnExport,
            this,
            _ctx.DocumentExportService,
            "Access_Proveedores",
            () => DocumentExportService.BuildAccessProvidersReport(
                _filteredRecords,
                $"Archivo: {Path.GetFileName(_txtMdbPath.Text.Trim())} | Filtrados: {_filteredRecords.Count:N0} de {_allRecords.Count:N0}"));
    }

    private void ApplyFilterAndBind()
    {
        string q = _txtSearch.Text.Trim();
        bool onlyAnomalies = _chkOnlyAnomalies.Checked;

        IEnumerable<AccessProviderRecord> query = _allRecords;
        if (onlyAnomalies)
        {
            query = query.Where(static p => p.NombreDuplicado || p.CorreoNoEstandar);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            query = query.Where(p =>
                p.IdProv.ToString().Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Nombre.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Direccion.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Telefono.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Fax.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Correo.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        _filteredRecords = [.. query];
        _grid.DataSource = new BindingList<AccessGridRow>([.. _filteredRecords.Select(static p => new AccessGridRow(p))]);
        _lblCountSummary.Text = _filteredRecords.Count == _allRecords.Count
            ? $"{_allRecords.Count:N0} proveedores en Access"
            : $"Mostrando {_filteredRecords.Count:N0} de {_allRecords.Count:N0} proveedores";
        UpdateActionStates();
    }

    private void BindSelectedFromGrid()
    {
        if (GetCurrentRowRecord() is not AccessProviderRecord rec)
        {
            return;
        }

        SelectRow(rec);
    }

    private void SelectRow(AccessProviderRecord rec)
    {
        _selectedIdProv = rec.IdProv;
        _selectedOriginalNombre = rec.Nombre;
        _lblSelectedId.Text = $"ID #{rec.IdProv} ({rec.CantidadOts} OTs)";
        _txtNombre.Text = rec.Nombre;
        _txtDireccion.Text = rec.Direccion;
        _txtTelefono.Text = rec.Telefono;
        _txtFax.Text = rec.Fax;
        _txtCorreo.Text = rec.Correo;
        _chkAllowLegacyEmail.Checked = rec.CorreoNoEstandar;
        UpdateLegacyEmailBanner();
        UpdateActionStates();
    }

    private void SelectProviderByIdAndName(int idProv, string nombre)
    {
        for (int i = 0; i < _grid.Rows.Count; i++)
        {
            if (_grid.Rows[i].DataBoundItem is AccessGridRow row &&
                row.Source.IdProv == idProv &&
                string.Equals(row.Source.Nombre, nombre, StringComparison.OrdinalIgnoreCase))
            {
                _grid.ClearSelection();
                _grid.Rows[i].Selected = true;
                _grid.FirstDisplayedScrollingRowIndex = Math.Max(0, i - 2);
                SelectRow(row.Source);
                return;
            }
        }
    }

    public void ClearForm()
    {
        _selectedIdProv = 0;
        _selectedOriginalNombre = string.Empty;
        _lblSelectedId.Text = "Nuevo (auto MAX+1)";
        _txtNombre.Clear();
        _txtDireccion.Clear();
        _txtTelefono.Clear();
        _txtFax.Clear();
        _txtCorreo.Clear();
        _chkAllowLegacyEmail.Checked = false;
        UpdateLegacyEmailBanner();
        UpdateActionStates();
    }

    private AccessProviderRecord? GetCurrentRowRecord() =>
        _grid.CurrentRow?.DataBoundItem is AccessGridRow row ? row.Source : null;

    private void UpdateLegacyEmailBanner()
    {
        string raw = _txtCorreo.Text.Trim();
        bool invalid = !string.IsNullOrWhiteSpace(raw) && !DomainValidator.IsValidEmailOrEmpty(raw);
        _lblLegacyMailWarning.Visible = invalid;
    }

    private void UpdateActionStates()
    {
        bool hasRow = GetCurrentRowRecord() is not null;
        _btnInspectOts.Enabled = hasRow;
        _btnDelete.Enabled = _isAdmin && hasRow;
        _btnExport.Enabled = _filteredRecords.Count > 0;
    }

    private void ConfigureGridColumns()
    {
        _grid.Columns.Clear();
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessGridRow.IdProv), HeaderText = "ID", Width = 62 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessGridRow.Nombre), HeaderText = "Proveedor (nom_prov)", Width = 225 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessGridRow.Direccion), HeaderText = "Dirección", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 170 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessGridRow.Telefono), HeaderText = "Teléfono", Width = 115 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessGridRow.Fax), HeaderText = "Fax", Width = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessGridRow.Correo), HeaderText = "Correo (mail_prov)", Width = 195 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessGridRow.CantidadOts), HeaderText = "OTs", Width = 58 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessGridRow.Observacion), HeaderText = "Estado", Width = 135 });
    }

    private void Grid_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count || e.CellStyle is null)
        {
            return;
        }

        if (_grid.Rows[e.RowIndex].DataBoundItem is not AccessGridRow row)
        {
            return;
        }

        if (row.Source.NombreDuplicado)
        {
            e.CellStyle.BackColor = Color.FromArgb(254, 242, 242);
            e.CellStyle.ForeColor = CambiasoTheme.Danger;
        }
        else if (row.Source.CorreoNoEstandar)
        {
            e.CellStyle.BackColor = Color.FromArgb(255, 251, 235);
            e.CellStyle.ForeColor = Color.FromArgb(146, 64, 14);
        }
    }

    private static FlowLayoutPanel Wrap(string label, Control ctl)
    {
        FlowLayoutPanel p = new() { AutoSize = true, Margin = new Padding(4, 2, 10, 2), WrapContents = false };
        Label lbl = CambiasoTheme.CreateFieldLabel(label);
        lbl.Margin = new Padding(0, 5, 6, 0);
        p.Controls.Add(lbl);
        p.Controls.Add(ctl);
        return p;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _toolTip.Dispose();
        }

        base.Dispose(disposing);
    }

    private sealed class AccessGridRow(AccessProviderRecord source)
    {
        [Browsable(false)]
        public AccessProviderRecord Source { get; } = source;
        public int IdProv => Source.IdProv;
        public string Nombre => Source.Nombre;
        public string Direccion => Source.Direccion;
        public string Telefono => Source.Telefono;
        public string Fax => Source.Fax;
        public string Correo => Source.Correo;
        public int CantidadOts => Source.CantidadOts;
        public string Observacion =>
            Source.NombreDuplicado && Source.CorreoNoEstandar ? "Duplicado + Correo" :
            Source.NombreDuplicado ? "Nombre duplicado" :
            Source.CorreoNoEstandar ? "Correo no estándar" :
            "OK";
    }
}
