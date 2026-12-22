using System.ComponentModel;
using System.Drawing;
using Sispro.Core.Dtos;
using Sispro.Services;
using Sispro.UI.Theme;

namespace Sispro.UI.Dialogs;

/// <summary>
/// Diálogo para consultar OTs históricas de un proveedor directamente en Access (.mdb)
/// y reasignarlas de forma segura hacia otro proveedor en OT_PROV.
/// </summary>
public sealed class AccessProviderWorkOrdersDialog : Form
{
    private readonly SisproApplicationContext _ctx;
    private readonly UserSession _session;
    private readonly string _mdbPath;
    private readonly AccessProviderRecord _source;
    private readonly bool _isAdmin;
    private readonly ToolTip _toolTip = new();

    private readonly DataGridView _grid;
    private readonly Label _lblCount;
    private readonly ComboBox? _cmbTarget;
    private readonly Button? _btnReassign;
    private IReadOnlyList<AccessWorkOrderSummary> _rows = [];

    public bool ChangesApplied { get; private set; }

    public AccessProviderWorkOrdersDialog(
        SisproApplicationContext ctx,
        UserSession session,
        string mdbPath,
        AccessProviderRecord source,
        IReadOnlyList<AccessProviderRecord> allProviders)
    {
        _ctx = ctx;
        _session = session;
        _mdbPath = mdbPath;
        _source = source;
        _isAdmin = ctx.AccessProviderService.IsAdministrator(session);

        Text = $"Órdenes de Trabajo en Access (.mdb) — {source.Nombre}";
        Icon = IconCatalog.GetAppIcon();
        Size = new Size(960, 620);
        MinimumSize = new Size(780, 480);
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
            Text = $"Access ID #{source.IdProv} — {source.Nombre} ({source.CantidadOts:N0} OTs registradas)",
            Font = CambiasoTheme.SectionFont,
            ForeColor = Color.White,
            Dock = DockStyle.Top,
            Height = 24,
            AutoEllipsis = true
        });
        header.Controls.Add(new Label
        {
            Text = $"Archivo origen: {mdbPath}",
            Font = CambiasoTheme.SmallFont,
            ForeColor = Color.FromArgb(203, 213, 225),
            Dock = DockStyle.Fill,
            AutoEllipsis = true
        });

        Panel infoStrip = new()
        {
            Dock = DockStyle.Top,
            Height = 34,
            BackColor = CambiasoTheme.SubtleFill,
            Padding = new Padding(14, 6, 14, 6)
        };
        _lblCount = new Label
        {
            Dock = DockStyle.Fill,
            Font = CambiasoTheme.LabelFont,
            ForeColor = CambiasoTheme.PrimaryDark,
            TextAlign = ContentAlignment.MiddleLeft,
            Text = "Cargando órdenes de trabajo desde Access..."
        };
        infoStrip.Controls.Add(_lblCount);

        _grid = new DataGridView
        {
            Name = "gridAccessProviderOts",
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AutoGenerateColumns = false
        };
        CambiasoTheme.StyleGrid(_grid);
        CambiasoTheme.EnableDoubleBuffering(_grid);
        ConfigureColumns();

        Panel gridHost = new() { Dock = DockStyle.Fill, Padding = new Padding(12, 8, 12, 8) };
        gridHost.Controls.Add(_grid);

        Panel footer = new()
        {
            Dock = DockStyle.Bottom,
            Height = _isAdmin && source.CantidadOts > 0 ? 102 : 56,
            BackColor = CambiasoTheme.CardBackground,
            Padding = new Padding(14, 8, 14, 8)
        };

        if (_isAdmin && source.CantidadOts > 0)
        {
            Panel reassignBar = new()
            {
                Dock = DockStyle.Top,
                Height = 44,
                Padding = new Padding(0, 2, 0, 6)
            };

            FlowLayoutPanel flowReassign = new()
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                AutoSize = false
            };

            Label lblTarget = new()
            {
                Text = "Reasignar OTs hacia proveedor:",
                AutoSize = true,
                Font = CambiasoTheme.LabelFont,
                ForeColor = CambiasoTheme.PrimaryDark,
                Margin = new Padding(0, 7, 8, 0)
            };

            _cmbTarget = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 380,
                Margin = new Padding(0, 3, 10, 0)
            };
            foreach (AccessProviderRecord candidate in allProviders
                         .Where(p => p.IdProv != source.IdProv)
                         .OrderBy(p => p.Nombre, StringComparer.OrdinalIgnoreCase))
            {
                _cmbTarget.Items.Add(candidate);
            }

            if (_cmbTarget.Items.Count > 0)
            {
                _cmbTarget.SelectedIndex = 0;
            }

            _btnReassign = CambiasoTheme.CreateButton(
                "Reasignar OTs en Access",
                AppIcon.MoveRight,
                ButtonTone.Primary,
                _toolTip,
                "Mover todas las órdenes de trabajo de este proveedor hacia el proveedor destino en OT_PROV",
                width: 205,
                height: 30);
            _btnReassign.Enabled = _cmbTarget.Items.Count > 0;
            _btnReassign.Click += (_, _) => ExecuteReassign();

            flowReassign.Controls.AddRange([lblTarget, _cmbTarget, _btnReassign]);
            reassignBar.Controls.Add(flowReassign);
            footer.Controls.Add(reassignBar);
        }

        FlowLayoutPanel closePanel = new()
        {
            Dock = DockStyle.Bottom,
            Height = 38,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };

        Button btnClose = CambiasoTheme.CreateButton("Cerrar", AppIcon.Cancel, ButtonTone.Secondary, _toolTip, "Cerrar ventana", width: 112, height: 32);
        btnClose.Click += (_, _) => Close();

        Button btnExport = CambiasoTheme.CreateButton("Exportar OTs", AppIcon.Download, ButtonTone.Accent, _toolTip, "Exportar listado de OTs del proveedor", width: 142, height: 32);
        btnExport.Click += (_, _) => ExportWorkOrders(btnExport);

        closePanel.Controls.Add(btnClose);
        closePanel.Controls.Add(btnExport);
        footer.Controls.Add(closePanel);

        Controls.Add(gridHost);
        Controls.Add(infoStrip);
        Controls.Add(footer);
        Controls.Add(header);

        CancelButton = btnClose;
        LoadWorkOrders();
    }

    private void ConfigureColumns()
    {
        _grid.Columns.Clear();
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessOtGridRow.IdOt), HeaderText = "ID OT", Width = 68 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessOtGridRow.NumeroOt), HeaderText = "N° OT", Width = 84 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessOtGridRow.FechaTexto), HeaderText = "Fecha", Width = 92 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessOtGridRow.Solicitante), HeaderText = "Solicitante", Width = 180 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessOtGridRow.CantidadItems), HeaderText = "Cant.", Width = 58 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessOtGridRow.Detalle), HeaderText = "Primer Detalle", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 220 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessOtGridRow.GuiaDespacho), HeaderText = "Guía", Width = 72 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(AccessOtGridRow.Estado), HeaderText = "Estado", Width = 128 });
    }

    private void LoadWorkOrders()
    {
        try
        {
            _rows = _ctx.AccessProviderService.GetProviderWorkOrders(_session, _mdbPath, _source.IdProv, maxRows: 500);
            List<AccessOtGridRow> binding = [.. _rows.Select(static r => new AccessOtGridRow(r))];
            _grid.DataSource = new BindingList<AccessOtGridRow>(binding);
            _lblCount.Text = _rows.Count >= 500
                ? $"Mostrando las primeras 500 OTs de {_source.CantidadOts:N0} asociadas en Access (orden descendente por fecha)."
                : $"{_rows.Count:N0} orden(es) de trabajo encontrada(s) en Access para ID #{_source.IdProv}.";
        }
        catch (Exception ex)
        {
            AppErrorHandler.Handle(this, "Access Directo (.mdb)", "Consultar OTs del proveedor", ex);
        }
    }

    private void ExecuteReassign()
    {
        if (_cmbTarget?.SelectedItem is not AccessProviderRecord target)
        {
            CambiasoTheme.ShowWarning(this, "Seleccione un proveedor destino válido en Access.");
            return;
        }

        string msg =
            $"¿Confirma reasignar todas las OTs en Access (OT_PROV) desde:\n\n" +
            $"• Origen: ID #{_source.IdProv} — {_source.Nombre} ({_source.CantidadOts:N0} OTs)\n" +
            $"• Destino: ID #{target.IdProv} — {target.Nombre}\n\n" +
            "Se creará un respaldo automático de seguridad del archivo .mdb antes de modificar registros.";

        if (!CambiasoTheme.Confirm(this, msg, "Confirmar Reasignación en Access (.mdb)"))
        {
            return;
        }

        try
        {
            (int count, string backup) = _ctx.AccessProviderService.ReassignWorkOrders(
                _session,
                _mdbPath,
                _source.IdProv,
                target.IdProv,
                syncToSqlite: _ctx.Settings.SyncAccessChangesToSqlite,
                createBackup: true);

            ChangesApplied = true;
            CambiasoTheme.ShowInfo(
                this,
                $"Se reasignaron {count:N0} orden(es) de trabajo hacia '{target.Nombre}' (ID #{target.IdProv}).\n\nRespaldo previo:\n{backup}");
            LoadWorkOrders();
            if (_btnReassign is not null)
            {
                _btnReassign.Enabled = false;
            }
        }
        catch (Exception ex)
        {
            AppErrorHandler.Handle(this, "Access Directo (.mdb)", "Reasignar OTs en Access", ex);
        }
    }

    private void ExportWorkOrders(Control anchor)
    {
        TabularReportData buildReport() => new()
        {
            Title = $"ÓRDENES DE TRABAJO ACCESS — {_source.Nombre} (ID #{_source.IdProv})",
            SheetName = "OTs_Access",
            FilterSummary = $"Archivo: {Path.GetFileName(_mdbPath)} | Registros: {_rows.Count:N0}",
            Landscape = true,
            Columns =
            [
                new("ID OT", ExportColumnKind.Integer, 0.6),
                new("N° OT", ExportColumnKind.Integer, 0.7),
                new("Fecha", ExportColumnKind.Text, 0.9),
                new("Solicitante", ExportColumnKind.Text, 1.8),
                new("Cant.", ExportColumnKind.Integer, 0.55),
                new("Detalle", ExportColumnKind.Text, 2.8),
                new("Guía", ExportColumnKind.Integer, 0.6),
                new("Estado", ExportColumnKind.Text, 1.1)
            ],
            Rows = [.. _rows.Select(static r => new object?[]
            {
                r.IdOt,
                r.NumeroOt,
                r.Fecha?.ToString("dd-MM-yyyy") ?? string.Empty,
                r.Solicitante,
                r.CantidadItems,
                r.Detalle,
                r.GuiaDespacho,
                r.EstadoDisplay
            })]
        };

        ExportUiHelper.ShowReportExportMenu(anchor, this, _ctx.DocumentExportService, $"Access_OTs_Prov_{_source.IdProv}", buildReport);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _toolTip.Dispose();
        }

        base.Dispose(disposing);
    }

    private sealed class AccessOtGridRow(AccessWorkOrderSummary src)
    {
        public int IdOt => src.IdOt;
        public int NumeroOt => src.NumeroOt;
        public string FechaTexto => src.Fecha?.ToString("dd-MM-yyyy") ?? "-";
        public string Solicitante => src.Solicitante;
        public int CantidadItems => src.CantidadItems;
        public string Detalle => src.Detalle;
        public int GuiaDespacho => src.GuiaDespacho;
        public string Estado => src.EstadoDisplay;
    }
}
