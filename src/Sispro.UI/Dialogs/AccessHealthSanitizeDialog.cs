using System.Drawing;
using System.Text;
using Sispro.Core.Dtos;
using Sispro.Services;
using Sispro.UI.Theme;

namespace Sispro.UI.Dialogs;

/// <summary>
/// Diálogo de auditoría de integridad y saneamiento guiado para Microsoft Access (.mdb / .accdb)
/// con respaldo automático previo obligatorio antes de modificar registros.
/// </summary>
public sealed class AccessHealthSanitizeDialog : Form
{
    private readonly SisproApplicationContext _ctx;
    private readonly UserSession _session;
    private readonly string _mdbPath;
    private readonly bool _isAdmin;
    private readonly ToolTip _toolTip = new();

    private readonly Label _lblSummaryBanner;
    private readonly Label _kpiProviders;
    private readonly Label _kpiWorkOrders;
    private readonly Label _kpiDuplicates;
    private readonly Label _kpiCorrupt;
    private readonly Label _kpiLegacyMails;
    private readonly TextBox _txtDetails;

    private readonly CheckBox _chkDeduplicate;
    private readonly CheckBox _chkRemoveCorruptZero;
    private readonly CheckBox _chkTrimWhitespace;
    private readonly CheckBox _chkBackupFirst;
    private readonly CheckBox _chkSyncSqlite;
    private readonly Button _btnSanitize;
    private readonly Button _btnRefresh;

    private AccessHealthReport? _report;

    public bool ChangesApplied { get; private set; }

    public AccessHealthSanitizeDialog(SisproApplicationContext ctx, UserSession session, string mdbPath)
    {
        _ctx = ctx;
        _session = session;
        _mdbPath = mdbPath;
        _isAdmin = ctx.AccessProviderService.IsAdministrator(session);

        Text = "Auditoría de Integridad y Saneamiento Access (.mdb) — SISPRO";
        Icon = IconCatalog.GetAppIcon();
        Size = new Size(920, 640);
        MinimumSize = new Size(760, 520);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = CambiasoTheme.Surface;
        Font = CambiasoTheme.BodyFont;

        Panel header = new()
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = CambiasoTheme.PrimaryDark,
            Padding = new Padding(16, 8, 16, 8)
        };
        header.Controls.Add(new Label
        {
            Text = "Auditoría Integral y Saneamiento Guiado de Base Microsoft Access (.mdb)",
            Font = CambiasoTheme.SectionFont,
            ForeColor = Color.White,
            Dock = DockStyle.Top,
            Height = 24
        });
        header.Controls.Add(new Label
        {
            Text = mdbPath,
            Font = CambiasoTheme.SmallFont,
            ForeColor = Color.FromArgb(203, 213, 225),
            Dock = DockStyle.Fill,
            AutoEllipsis = true
        });

        _lblSummaryBanner = new Label
        {
            Dock = DockStyle.Top,
            Height = 34,
            BackColor = CambiasoTheme.SubtleFill,
            ForeColor = CambiasoTheme.PrimaryDark,
            Font = CambiasoTheme.LabelFont,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(14, 0, 14, 0),
            Text = "Analizando esquema, claves primarias y relaciones..."
        };

        TableLayoutPanel kpiStrip = new()
        {
            Dock = DockStyle.Top,
            Height = 76,
            ColumnCount = 5,
            RowCount = 1,
            Padding = new Padding(10, 6, 10, 4)
        };
        for (int i = 0; i < 5; i++)
        {
            kpiStrip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        }

        kpiStrip.Controls.Add(BuildKpi("PROVEEDORES", CambiasoTheme.Primary, out _kpiProviders), 0, 0);
        kpiStrip.Controls.Add(BuildKpi("OTs / DETALLES", CambiasoTheme.Accent, out _kpiWorkOrders), 1, 0);
        kpiStrip.Controls.Add(BuildKpi("DUPLICADOS", Color.FromArgb(180, 83, 9), out _kpiDuplicates), 2, 0);
        kpiStrip.Controls.Add(BuildKpi("OT CORRUPTAS id=0", CambiasoTheme.Danger, out _kpiCorrupt), 3, 0);
        kpiStrip.Controls.Add(BuildKpi("CORREOS NO ESTÁNDAR", Color.FromArgb(146, 64, 14), out _kpiLegacyMails), 4, 0);

        GroupBox grpOptions = CambiasoTheme.CreateGroupBox("Opciones de Saneamiento Seguro (solo Administrador)");
        grpOptions.Dock = DockStyle.Top;
        grpOptions.Height = 136;
        grpOptions.Padding = new Padding(12, 16, 12, 8);

        FlowLayoutPanel optFlow = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false
        };
        _chkDeduplicate = new CheckBox
        {
            Text = "Fusionar nombres duplicados en Proveedores (conserva ID con OTs / menor ID, reasigna OTs y elimina duplicado)",
            Checked = true,
            AutoSize = true,
            Enabled = _isAdmin
        };
        _chkRemoveCorruptZero = new CheckBox
        {
            Text = "Eliminar filas corruptas de OT_PROV con id_ot = 0, id_prov = 0 y n_ot = 0",
            Checked = true,
            AutoSize = true,
            Enabled = _isAdmin
        };
        _chkTrimWhitespace = new CheckBox
        {
            Text = "Normalizar espacios sobrantes al inicio y final en campos de texto de Proveedores",
            Checked = true,
            AutoSize = true,
            Enabled = _isAdmin
        };
        _chkBackupFirst = new CheckBox
        {
            Text = "Crear respaldo automático previo (.mdb.bak) antes de ejecutar cambios (recomendado)",
            Checked = true,
            AutoSize = true,
            Enabled = _isAdmin
        };
        _chkSyncSqlite = new CheckBox
        {
            Text = "Sincronizar cambios resultantes hacia sispro.db",
            Checked = ctx.Settings.SyncAccessChangesToSqlite,
            AutoSize = true,
            Enabled = _isAdmin
        };
        optFlow.Controls.AddRange([_chkDeduplicate, _chkRemoveCorruptZero, _chkTrimWhitespace, _chkBackupFirst, _chkSyncSqlite]);
        grpOptions.Controls.Add(optFlow);

        GroupBox grpDiag = CambiasoTheme.CreateGroupBox("Diagnóstico Detallado de Esquema e Integridad");
        grpDiag.Dock = DockStyle.Fill;
        grpDiag.Padding = new Padding(10);
        _txtDetails = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = CambiasoTheme.CardBackground,
            Font = CambiasoTheme.SmallFont
        };
        grpDiag.Controls.Add(_txtDetails);

        Panel footer = new()
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            BackColor = CambiasoTheme.CardBackground,
            Padding = new Padding(14, 10, 14, 10)
        };

        FlowLayoutPanel btnBar = new()
        {
            Dock = DockStyle.Right,
            Width = 490,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };

        Button btnClose = CambiasoTheme.CreateButton("Cerrar", AppIcon.Cancel, ButtonTone.Secondary, _toolTip, "Cerrar auditoría", width: 108, height: 34);
        btnClose.Click += (_, _) => Close();

        _btnSanitize = CambiasoTheme.CreateButton("Ejecutar Saneamiento", AppIcon.Wrench, ButtonTone.Primary, _toolTip, "Aplicar correcciones seleccionadas sobre el archivo Access previo respaldo", width: 190, height: 34);
        _btnSanitize.Enabled = false;
        _btnSanitize.Click += (_, _) => RunSanitize();

        _btnRefresh = CambiasoTheme.CreateButton("Reanalizar", AppIcon.Refresh, ButtonTone.Accent, _toolTip, "Volver a inspeccionar la base de datos Access", width: 132, height: 34);
        _btnRefresh.Click += (_, _) => LoadHealth();

        btnBar.Controls.Add(btnClose);
        btnBar.Controls.Add(_btnSanitize);
        btnBar.Controls.Add(_btnRefresh);
        footer.Controls.Add(btnBar);

        Controls.Add(grpDiag);
        Controls.Add(grpOptions);
        Controls.Add(kpiStrip);
        Controls.Add(_lblSummaryBanner);
        Controls.Add(footer);
        Controls.Add(header);

        CancelButton = btnClose;
        LoadHealth();
    }

    private static Panel BuildKpi(string title, Color accent, out Label valueLbl)
    {
        Panel card = new()
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(4),
            Padding = new Padding(8, 5, 8, 5),
            BackColor = CambiasoTheme.CardBackground,
            BorderStyle = BorderStyle.FixedSingle
        };
        card.Controls.Add(new Label
        {
            Text = title,
            Font = CambiasoTheme.KpiTitleFont,
            ForeColor = CambiasoTheme.TextMuted,
            Dock = DockStyle.Top,
            Height = 16
        });
        valueLbl = new Label
        {
            Text = "-",
            Font = CambiasoTheme.KpiCompactValueFont,
            ForeColor = accent,
            Dock = DockStyle.Fill
        };
        card.Controls.Add(valueLbl);
        return card;
    }

    private void LoadHealth()
    {
        try
        {
            _report = _ctx.AccessProviderService.InspectHealth(_session, _mdbPath);
            _kpiProviders.Text = $"{_report.TotalProviders:N0}";
            _kpiWorkOrders.Text = $"{_report.TotalWorkOrders:N0}";
            _kpiDuplicates.Text = $"{_report.DuplicateProviders.Count:N0}";
            _kpiCorrupt.Text = $"{_report.CorruptZeroOtRows:N0}";
            _kpiLegacyMails.Text = $"{_report.NonStandardEmailProviders.Count:N0}";

            _lblSummaryBanner.Text =
                $"Controlador: {_report.OleDbProviderUsed} · Tiempo: {_report.QueryElapsedMs} ms · " +
                $"IDs Proveedores: máx #{_report.MaxIdProv} (próximo #{_report.NextSuggestedIdProv}) · " +
                $"Sin OTs: {_report.ProvidersWithoutWorkOrdersCount:N0}";

            _btnSanitize.Enabled = _isAdmin && _report.HasActionableAnomalies;

            StringBuilder sb = new();
            sb.AppendLine($"RESUMEN DE AUDITORÍA ACCESS ({DateTime.Now:dd-MM-yyyy HH:mm:ss})");
            sb.AppendLine($"Archivo: {_report.MdbPath} ({_report.FileSizeBytes / 1024.0:N0} KB)");
            sb.AppendLine($"Tablas auditadas: Proveedores ({_report.TotalProviders:N0}), OT_PROV ({_report.TotalWorkOrders:N0}), Detalle_ot ({_report.TotalWorkOrderDetails:N0}), Solicitante ({_report.TotalRequesters:N0})");
            sb.AppendLine($"Restricciones Access Proveedores: nom_prov ({AccessProviderSchemaLimits.MaxNombre}), dir_prov ({AccessProviderSchemaLimits.MaxDireccion}), fono/fax/mail ({AccessProviderSchemaLimits.MaxCorreo})");
            sb.AppendLine();

            if (_report.DuplicateProviders.Count > 0)
            {
                sb.AppendLine($"[!] PROVEEDORES DUPLICADOS POR NOMBRE ({_report.DuplicateProviders.Count}):");
                foreach (AccessDuplicateGroup grp in _report.DuplicateProviders)
                {
                    sb.AppendLine($"  • {grp.NormalizedName}:");
                    foreach (AccessProviderRecord rec in grp.Records)
                    {
                        sb.AppendLine($"      - ID #{rec.IdProv} · {rec.CantidadOts} OTs · Tel: '{rec.Telefono}' · Correo: '{rec.Correo}'");
                    }
                }
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine("[OK] Sin nombres de proveedor duplicados.");
            }

            if (_report.CorruptZeroOtRows > 0)
            {
                sb.AppendLine($"[!] FILAS CORRUPTAS EN OT_PROV: {_report.CorruptZeroOtRows} registro(s) con id_ot = 0, id_prov = 0 y n_ot = 0.");
            }
            else
            {
                sb.AppendLine("[OK] Sin filas corruptas (id_ot = 0, id_prov = 0, n_ot = 0).");
            }

            if (_report.OrphanWorkOrderProviders > 0)
            {
                sb.AppendLine($"[!] OTs HUÉRFANAS: {_report.OrphanWorkOrderProviders} OT(s) con id_prov inexistente en Proveedores.");
            }
            else
            {
                sb.AppendLine("[OK] Sin OTs huérfanas con id_prov > 0.");
            }

            if (_report.DuplicateNumeroOtGroups > 0)
            {
                sb.AppendLine($"[i] FOLIOS REPETIDOS HISTÓRICOS EN OT_PROV: {_report.DuplicateNumeroOtGroups} n_ot distintos aparecen en más de una fila histórica (solo informativo).");
            }

            if (_report.NonStandardEmailProviders.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine($"[i] CORREOS HEREDADOS NO ESTÁNDAR EN mail_prov ({_report.NonStandardEmailProviders.Count}):");
                foreach (AccessProviderRecord p in _report.NonStandardEmailProviders)
                {
                    sb.AppendLine($"  • ID #{p.IdProv} | {p.Nombre} -> '{p.Correo}'");
                }
            }

            _txtDetails.Text = sb.ToString();
        }
        catch (Exception ex)
        {
            AppErrorHandler.Handle(this, "Access Directo (.mdb)", "Auditar base Access", ex);
        }
    }

    private void RunSanitize()
    {
        if (_report is null)
        {
            return;
        }

        if (!_chkDeduplicate.Checked && !_chkRemoveCorruptZero.Checked && !_chkTrimWhitespace.Checked)
        {
            CambiasoTheme.ShowWarning(this, "Seleccione al menos una acción de saneamiento para ejecutar.");
            return;
        }

        string confirmMsg =
            $"Se aplicará saneamiento directo sobre la base Access:\n{_mdbPath}\n\n" +
            $"• Fusionar duplicados: {(_chkDeduplicate.Checked ? "Sí" : "No")} ({_report.DuplicateProviders.Count} grupo(s))\n" +
            $"• Limpiar OTs corruptas id=0: {(_chkRemoveCorruptZero.Checked ? "Sí" : "No")} ({_report.CorruptZeroOtRows} fila(s))\n" +
            $"• Normalizar espacios en blanco: {(_chkTrimWhitespace.Checked ? "Sí" : "No")}\n" +
            $"• Respaldo automático previo: {(_chkBackupFirst.Checked ? "Sí" : "No")}\n" +
            $"• Sincronizar a sispro.db: {(_chkSyncSqlite.Checked ? "Sí" : "No")}\n\n" +
            "¿Confirma ejecutar el saneamiento?";

        if (!CambiasoTheme.Confirm(this, confirmMsg, "Confirmar Saneamiento Access (.mdb)"))
        {
            return;
        }

        try
        {
            AccessSanitizeResult result = _ctx.AccessProviderService.SanitizeDatabase(_session, _mdbPath, new AccessSanitizeOptions
            {
                DeduplicateProviders = _chkDeduplicate.Checked,
                RemoveCorruptZeroOtRows = _chkRemoveCorruptZero.Checked,
                TrimWhitespace = _chkTrimWhitespace.Checked,
                CreateBackupBeforeApply = _chkBackupFirst.Checked,
                SyncToSqlite = _chkSyncSqlite.Checked
            });

            if (result.TotalChanges > 0)
            {
                ChangesApplied = true;
            }

            string msg = "Saneamiento finalizado:\n\n" + result.BuildSummaryText();
            if (!string.IsNullOrWhiteSpace(result.BackupPath))
            {
                msg += $"\n\nRespaldo previo guardado en:\n{result.BackupPath}";
            }

            CambiasoTheme.ShowInfo(this, msg);
            LoadHealth();
        }
        catch (Exception ex)
        {
            AppErrorHandler.Handle(this, "Access Directo (.mdb)", "Sanear archivo Access", ex);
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
