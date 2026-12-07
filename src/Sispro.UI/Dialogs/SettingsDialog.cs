using System.Drawing;
using Sispro.Core.Dtos;
using Sispro.Services;
using Sispro.UI.Theme;

namespace Sispro.UI.Dialogs;

public sealed class SettingsDialog : Form
{
    private readonly SisproApplicationContext _ctx;
    private readonly ToolTip _toolTip = new();
    private readonly bool _isAdmin;
    private readonly bool _recoveryBrowseAllowed;
    private readonly TextBox _txtDbPath;
    private readonly TextBox _txtCompany;
    private readonly TextBox _txtRut;
    private readonly TextBox _txtDept;
    private readonly TextBox _txtAddress;

    internal Button BtnBrowseDb { get; }
    internal Button BtnBackup { get; }
    internal Button BtnImportMdb { get; }
    internal Button BtnSave { get; }
    internal TextBox TxtCompany => _txtCompany;

    public SettingsDialog(SisproApplicationContext ctx)
    {
        _ctx = ctx;
        _isAdmin = AuthService.IsAdministrator(_ctx.CurrentSession, _ctx.Users);
        _recoveryBrowseAllowed = !_isAdmin && !File.Exists(_ctx.Settings.DatabasePath);

        Text = "Configuración del Sistema — SISPRO";
        Icon = IconCatalog.GetAppIcon();
        Size = new Size(640, 444);
        MinimumSize = new Size(600, 420);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = CambiasoTheme.Surface;
        Font = CambiasoTheme.BodyFont;

        Panel header = new() { Dock = DockStyle.Top, Height = 52, BackColor = CambiasoTheme.Primary, Padding = new Padding(16, 12, 16, 12) };
        header.Controls.Add(new Label
        {
            Text = "Configuración de Base de Datos y Empresa",
            Font = CambiasoTheme.SectionFont,
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(16, 15)
        });

        Panel body = new() { Dock = DockStyle.Fill, Padding = new Padding(18) };
        Label lblAccessNotice = new()
        {
            Dock = DockStyle.Top,
            Height = 28,
            BackColor = _isAdmin ? CambiasoTheme.SubtleFill : Color.FromArgb(254, 243, 199),
            ForeColor = _isAdmin ? CambiasoTheme.PrimaryDark : Color.FromArgb(146, 64, 14),
            Font = CambiasoTheme.SmallFont,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(8, 0, 8, 0),
            Text = _isAdmin
                ? $"Modo: {AppRuntimePaths.ExecutionModeLabel} · Sesión Administrador activa."
                : (_recoveryBrowseAllowed
                    ? "Solo recuperación de ruta BD: seleccione sispro.db existente antes de iniciar sesión."
                    : "Solo lectura: inicie sesión como Administrador para respaldar o editar la configuración.")
        };

        TableLayoutPanel grid = new()
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 5
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));

        _txtDbPath = new TextBox { Dock = DockStyle.Fill, Text = _ctx.Settings.DatabasePath, ReadOnly = true };
        BtnBrowseDb = CambiasoTheme.CreateButton("Examinar", AppIcon.Search, ButtonTone.Secondary, _toolTip, "Seleccionar archivo SQLite (.db)", width: 108, height: 28);
        BtnBrowseDb.Enabled = _isAdmin || _recoveryBrowseAllowed;
        BtnBrowseDb.Click += (_, _) => BrowseDatabase();

        _txtCompany = new TextBox { Dock = DockStyle.Fill, Text = _ctx.Settings.CompanyName, ReadOnly = !_isAdmin };
        _txtRut = new TextBox { Dock = DockStyle.Fill, Text = _ctx.Settings.CompanyRut, ReadOnly = !_isAdmin };
        _txtDept = new TextBox { Dock = DockStyle.Fill, Text = _ctx.Settings.CompanyDepartment, ReadOnly = !_isAdmin };
        _txtAddress = new TextBox { Dock = DockStyle.Fill, Text = _ctx.Settings.CompanyAddress, ReadOnly = !_isAdmin };

        AddRow(grid, 0, "Base de Datos:", _txtDbPath, BtnBrowseDb);
        AddRow(grid, 1, "Empresa:", _txtCompany, null);
        AddRow(grid, 2, "RUT Empresa:", _txtRut, null);
        AddRow(grid, 3, "Departamento:", _txtDept, null);
        AddRow(grid, 4, "Dirección Planta:", _txtAddress, null);

        BtnBackup = CambiasoTheme.CreateButton("Respaldar BD", AppIcon.Backup, ButtonTone.Accent, _toolTip, "Crear copia de seguridad consistente de sispro.db (solo Administrador)", width: 150, height: 34);
        BtnBackup.Location = new Point(18, 240);
        BtnBackup.Enabled = _isAdmin;
        BtnBackup.Click += (_, _) => BackupDatabase();

        BtnImportMdb = CambiasoTheme.CreateButton("Importar MDB", AppIcon.Upload, ButtonTone.Secondary, _toolTip, "Comparar e importar proveedores desde archivo Access (.mdb)", width: 162, height: 34);
        BtnImportMdb.Location = new Point(178, 240);
        BtnImportMdb.Enabled = _isAdmin;
        BtnImportMdb.Click += (_, _) => OpenMdbImport();

        body.Controls.Add(BtnBackup);
        body.Controls.Add(BtnImportMdb);
        body.Controls.Add(grid);
        body.Controls.Add(lblAccessNotice);

        FlowLayoutPanel footer = new()
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(12, 10, 16, 10),
            BackColor = CambiasoTheme.CardBackground
        };

        Button btnCancel = CambiasoTheme.CreateButton("Cancelar", AppIcon.Cancel, ButtonTone.Secondary, _toolTip, "Descartar cambios", width: 120);
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        BtnSave = CambiasoTheme.CreateButton("Guardar", AppIcon.Save, ButtonTone.Primary, _toolTip, "Guardar configuración", width: 128);
        BtnSave.Enabled = _isAdmin || _recoveryBrowseAllowed;
        BtnSave.Click += (_, _) => SaveSettings();

        footer.Controls.Add(btnCancel);
        footer.Controls.Add(BtnSave);
        AcceptButton = BtnSave.Enabled ? BtnSave : btnCancel;
        CancelButton = btnCancel;

        Controls.Add(body);
        Controls.Add(footer);
        Controls.Add(header);
    }

    private static void AddRow(TableLayoutPanel grid, int row, string label, Control input, Control? extra)
    {
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        Label lbl = CambiasoTheme.CreateFieldLabel(label);
        lbl.Anchor = AnchorStyles.Left;
        grid.Controls.Add(lbl, 0, row);
        grid.Controls.Add(input, 1, row);
        if (extra is not null)
        {
            grid.Controls.Add(extra, 2, row);
        }
        else
        {
            grid.SetColumnSpan(input, 2);
        }
    }

    private void BrowseDatabase()
    {
        using OpenFileDialog dlg = new()
        {
            Title = "Seleccionar Base de Datos SISPRO (SQLite)",
            Filter = "Base de datos SQLite (*.db)|*.db|Todos los archivos (*.*)|*.*",
            CheckFileExists = false,
            FileName = Path.GetFileName(_txtDbPath.Text)
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _txtDbPath.Text = dlg.FileName;
        }
    }

    private void BackupDatabase()
    {
        try
        {
            AuthService.EnsureAdministrator(_ctx.CurrentSession, _ctx.Users, _ctx.Audit, "Configuración", "Respaldar base de datos");
        }
        catch (Exception ex)
        {
            AppErrorHandler.Handle(this, "Configuración", "Respaldar base de datos", ex);
            return;
        }

        using SaveFileDialog dlg = new()
        {
            Title = "Guardar respaldo de base de datos",
            Filter = "Respaldo SQLite (*.db)|*.db",
            FileName = $"sispro_respaldo_{DateTime.Now:yyyyMMdd_HHmm}.db"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _ctx.ConnectionFactory.BackupTo(dlg.FileName);
            _ctx.Audit.Log(_ctx.CurrentSession?.Usuario.AliasUsuario ?? "SISTEMA", "Configuración", "RESPALDO_BD", $"Respaldo generado en {dlg.FileName}");
            CambiasoTheme.ShowInfo(this, $"Respaldo creado correctamente en:\n{dlg.FileName}");
        }
        catch (Exception ex)
        {
            AppErrorHandler.Handle(this, "Configuración", "Respaldar base de datos", ex);
        }
    }

    private void OpenMdbImport()
    {
        if (_ctx.CurrentSession is null || !AuthService.IsAdministrator(_ctx.CurrentSession, _ctx.Users))
        {
            CambiasoTheme.ShowWarning(this, "La importación desde bases Access (.mdb) requiere una sesión de Administrador.");
            return;
        }

        using MdbImportDialog dlg = new(_ctx, _ctx.CurrentSession);
        dlg.ShowDialog(this);
    }

    private void SaveSettings()
    {
        string newDbPath = _txtDbPath.Text.Trim();
        if (string.IsNullOrWhiteSpace(newDbPath))
        {
            CambiasoTheme.ShowWarning(this, "Debe indicar una ruta de base de datos válida.");
            return;
        }

        try
        {
            if (!_isAdmin)
            {
                if (!_recoveryBrowseAllowed)
                {
                    throw new UnauthorizedAccessException("Acceso denegado: modificar la configuración del sistema requiere una sesión de Administrador.");
                }

                if (!File.Exists(newDbPath))
                {
                    CambiasoTheme.ShowWarning(this, "En modo previo al inicio de sesión solo puede vincular un archivo sispro.db existente.");
                    return;
                }

                _ctx.ReloadDatabase(Path.GetFullPath(newDbPath));
                CambiasoTheme.ShowInfo(this, "Ruta de base de datos vinculada correctamente. Ahora puede iniciar sesión.");
                DialogResult = DialogResult.OK;
                Close();
                return;
            }

            AppSettings candidate = new()
            {
                DatabasePath = newDbPath,
                CompanyName = _txtCompany.Text.Trim(),
                CompanyRut = _txtRut.Text.Trim(),
                CompanyDepartment = _txtDept.Text.Trim(),
                CompanyAddress = _txtAddress.Text.Trim(),
                CompanyCity = _ctx.Settings.CompanyCity
            };

            SystemConfigTestResult result = _ctx.SystemConfigService.SaveConfiguration(_ctx.CurrentSession, candidate);
            if (!result.Succeeded)
            {
                CambiasoTheme.ShowWarning(this, result.Summary + "\n\n• " + string.Join("\n• ", result.Errors));
                return;
            }

            CambiasoTheme.ShowInfo(this, "Configuración guardada correctamente.");
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            AppErrorHandler.Handle(this, "Configuración", "Guardar configuración", ex);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _toolTip.Dispose();
        }

        base.Dispose(disposing);
    }
}
