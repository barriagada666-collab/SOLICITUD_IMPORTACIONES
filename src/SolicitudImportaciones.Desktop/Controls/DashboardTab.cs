using System.Globalization;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Controls;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Printing;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Tablero ejecutivo con KPIs operativos, stock crítico SAP y pedidos recientes.</summary>
public sealed class DashboardTab : TabControlBase
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly INavigationBridge _nav;

    private readonly Label _lblKpiItems;
    private readonly Label _lblKpiCriticos;
    private readonly Label _lblKpiPedidos;
    private readonly Label _lblKpiPendientes;
    private readonly Label _lblKpiMonto;
    private readonly Label _lblConsultaInfo;
    private readonly DoubleBufferedDataGridView _gridRecientes;
    private readonly Button _btnRefresh;
    private readonly Button _btnGoPedido;
    private readonly Button _btnGoGestion;
    private readonly Button _btnGoSap;
    private readonly Button _btnGoRecepcion;
    private readonly Button _btnGoMdb;

    public DashboardTab(ImportacionesAppService app, AuthSessionService session, INavigationBridge nav)
    {
        _app = app;
        _session = session;
        _nav = nav;

        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            RowCount = 3,
            ColumnCount = 1
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 124));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        TableLayoutPanel kpiRow = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 8)
        };
        for (int i = 0; i < 5; i++)
        {
            kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        }

        _lblKpiItems = CreateKpiCard(kpiRow, 0, "MAESTRO REPUESTOS", "0", AppTheme.SidebarDark);
        _lblKpiCriticos = CreateKpiCard(kpiRow, 1, "CRÍTICOS SAP (P020)", "0", AppTheme.AccentRed);
        _lblKpiPedidos = CreateKpiCard(kpiRow, 2, "SOLICITUDES PE / TE", "0", AppTheme.AccentCyan);
        _lblKpiPendientes = CreateKpiCard(kpiRow, 3, "LÍNEAS PENDIENTES", "0", AppTheme.AccentAmber);
        _lblKpiMonto = CreateKpiCard(kpiRow, 4, "MONTO ACTIVO CLP", "$ 0", AppTheme.AccentEmerald);

        Panel actionBar = AppTheme.CreateCard();
        actionBar.Dock = DockStyle.Fill;
        actionBar.AutoSize = true;
        actionBar.Margin = new Padding(0, 0, 0, 8);

        TableLayoutPanel actionGrid = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 1 };
        actionGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actionGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        FlowLayoutPanel flow = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        _btnRefresh = AppTheme.CreateButton("Actualizar KPIs", IconKind.Refresh, ButtonVariant.Secondary, (_, _) => RunSafe(ActivateAsync, _btnRefresh), "Recargar métricas operativas", ToolTipControl);
        _btnGoPedido = AppTheme.CreateButton("Nueva Solicitud PE/TE", IconKind.Order, ButtonVariant.Success, (_, _) => _nav.NavigateTo(1), "Crear solicitud Planta PE o TE", ToolTipControl);
        _btnGoGestion = AppTheme.CreateButton("Informes y Moderación", IconKind.Report, ButtonVariant.Primary, (_, _) => _nav.NavigateTo(2), "Panel CRUD completo, moderación e informes PE/TE", ToolTipControl);
        _btnGoSap = AppTheme.CreateButton("Consulta SAP P020", IconKind.Search, ButtonVariant.Secondary, (_, _) => _nav.NavigateTo(3), "Ir a Consulta de Stock Crítico", ToolTipControl);
        _btnGoRecepcion = AppTheme.CreateButton("Recepción Bodega", IconKind.Package, ButtonVariant.Gold, (_, _) => _nav.NavigateTo(5), "Registrar recepciones e ingresos SAP", ToolTipControl);
        _btnGoMdb = AppTheme.CreateButton("Importar BDPañol.mdb", IconKind.Database, ButtonVariant.Warning, (_, _) => _nav.NavigateTo(7), "Auditar o migrar base Access", ToolTipControl);
        flow.Controls.AddRange([_btnRefresh, _btnGoPedido, _btnGoGestion, _btnGoSap, _btnGoRecepcion, _btnGoMdb]);

        _lblConsultaInfo = new Label
        {
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            TextAlign = ContentAlignment.MiddleRight,
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.TextSecondary,
            Margin = new Padding(12, 8, 2, 0),
            Text = "Última consulta SAP: —"
        };
        actionGrid.Controls.Add(flow, 0, 0);
        actionGrid.Controls.Add(_lblConsultaInfo, 1, 0);
        actionBar.Controls.Add(actionGrid);

        Panel gridCard = AppTheme.CreateCard("SOLICITUDES DE IMPORTACIÓN RECIENTES (PE / TE)");
        gridCard.Dock = DockStyle.Fill;
        _gridRecientes = new DoubleBufferedDataGridView { Dock = DockStyle.Fill };
        AppTheme.StyleGrid(_gridRecientes);
        _gridRecientes.MultiSelect = false;
        _gridRecientes.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IdPedido", HeaderText = "N° Pedido", Width = 110 });
        _gridRecientes.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Planta", HeaderText = "Planta", Width = 70 });
        _gridRecientes.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FechaPedido", HeaderText = "Fecha", Width = 100 });
        _gridRecientes.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "AsuntoProveedor", HeaderText = "Proveedor / Asunto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _gridRecientes.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Tramite", HeaderText = "Trámite", Width = 175 });
        _gridRecientes.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "MonedaPrincipal", HeaderText = "Moneda", Width = 80 });
        _gridRecientes.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = "Total",
            HeaderText = "Total Origen",
            Width = 115,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N2", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _gridRecientes.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = "TotalPesos",
            HeaderText = "Total CLP",
            Width = 125,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "$ #,##0", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _gridRecientes.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "EstadoPedido", HeaderText = "Estado", Width = 95 });
        _gridRecientes.CellDoubleClick += (_, _) =>
        {
            if (_gridRecientes.CurrentRow?.DataBoundItem is PedidoImportacion p)
            {
                _nav.OpenOrderInEditor(p.IdPedido);
            }
        };
        gridCard.Controls.Add(_gridRecientes);
        _gridRecientes.BringToFront();

        ContextMenuHelper.AttachGridMenu(
            _gridRecientes,
            this,
            () => "Solicitudes de Importación Recientes (PE / TE)",
            () => _lblConsultaInfo.Text,
            onRefresh: () => RunSafe(ActivateAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Nueva Solicitud PE/TE", IconKind.Plus, () => _nav.NavigateTo(1), () => _session.HasPermission(PermisoSistema.CrearPedidos)),
                new ContextMenuEntry("Editar en Solicitudes PE/TE", IconKind.Edit, () =>
                {
                    if (_gridRecientes.CurrentRow?.DataBoundItem is PedidoImportacion p) _nav.OpenOrderInEditor(p.IdPedido);
                }, () => _gridRecientes.CurrentRow?.DataBoundItem is PedidoImportacion),
                new ContextMenuEntry("Abrir Informes y Moderación", IconKind.Report, () => _nav.NavigateTo(2)),
                new ContextMenuEntry("Ir a Recepción en Bodega", IconKind.Package, () =>
                {
                    if (_gridRecientes.CurrentRow?.DataBoundItem is PedidoImportacion p) _nav.OpenReceptionForOrder(p.IdPedido);
                }, () => _gridRecientes.CurrentRow?.DataBoundItem is PedidoImportacion && _session.HasPermission(PermisoSistema.GestionarRecepciones), SeparatorBefore: true)
            ]);

        ContextMenuHelper.AttachContainerMenu(
            kpiRow,
            this,
            "Dashboard Ejecutivo — Cambiaso Hnos.",
            () => _lblConsultaInfo.Text,
            () =>
            [
                ("Maestro de Repuestos", _lblKpiItems.Text),
                ("Críticos SAP (P020)", _lblKpiCriticos.Text),
                ("Solicitudes PE / TE", _lblKpiPedidos.Text),
                ("Líneas Pendientes", _lblKpiPendientes.Text),
                ("Monto Activo CLP", _lblKpiMonto.Text),
                ("Estado Consulta SAP", _lblConsultaInfo.Text)
            ],
            () => DirectPrintService.CreateFichaPrintDocument(
                "DASHBOARD EJECUTIVO — SOLICITUDES DE IMPORTACIÓN",
                _lblConsultaInfo.Text,
                [
                    ("Maestro de Repuestos", _lblKpiItems.Text),
                    ("Críticos SAP (P020)", _lblKpiCriticos.Text),
                    ("Solicitudes PE / TE", _lblKpiPedidos.Text),
                    ("Líneas Pendientes", _lblKpiPendientes.Text),
                    ("Monto Activo CLP", _lblKpiMonto.Text)
                ],
                _gridRecientes),
            new ContextMenuEntry("Nueva Solicitud PE/TE", IconKind.Order, () => _nav.NavigateTo(1), () => _session.HasPermission(PermisoSistema.CrearPedidos)),
            new ContextMenuEntry("Informes y Moderación", IconKind.Report, () => _nav.NavigateTo(2)),
            new ContextMenuEntry("Actualizar KPIs", IconKind.Refresh, () => RunSafe(ActivateAsync)));

        root.Controls.Add(kpiRow, 0, 0);
        root.Controls.Add(actionBar, 0, 1);
        root.Controls.Add(gridCard, 0, 2);
        Controls.Add(root);
    }

    private static Label CreateKpiCard(TableLayoutPanel parent, int col, string title, string initialVal, Color accent)
    {
        Panel card = new()
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.CardSurface,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(col == 0 ? 0 : 6, 0, 0, 0),
            Padding = new Padding(12, 8, 12, 8)
        };

        Panel bar = new() { Dock = DockStyle.Top, Height = 4, BackColor = accent };
        Label lblTit = new()
        {
            Text = title,
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 24,
            TextAlign = ContentAlignment.BottomLeft
        };
        Label lblVal = new()
        {
            Text = initialVal,
            Font = AppTheme.FontKpiValue,
            ForeColor = accent,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        card.Controls.Add(lblVal);
        card.Controls.Add(lblTit);
        card.Controls.Add(bar);
        parent.Controls.Add(card, col, 0);
        return lblVal;
    }

    public override void RefreshPermissions()
    {
        EnsureAdminOrWarn(_session, PermisoSistema.CrearPedidos, _btnGoPedido);
        EnsureAdminOrWarn(_session, PermisoSistema.GestionarRecepciones, _btnGoRecepcion);
        EnsureAdminOrWarn(_session, PermisoSistema.MigrarBaseDatos, _btnGoMdb);
    }

    public override async Task ActivateAsync()
    {
        RefreshPermissions();
        DashboardResumen res = await Task.Run(() => _app.GetDashboardResumenAsync());
        CultureInfo esCl = CultureInfo.GetCultureInfo("es-CL");

        _lblKpiItems.Text = res.TotalItemsMaestro.ToString("N0", esCl);
        _lblKpiCriticos.Text = res.ItemsCriticosUltimaConsulta.ToString("N0", esCl);
        _lblKpiPedidos.Text = $"{res.TotalPedidosActivos:N0} ({res.PedidosPe} PE / {res.PedidosTe} TE)";
        _lblKpiPendientes.Text = res.LineasPendientes.ToString("N0", esCl);
        _lblKpiMonto.Text = $"$ {res.MontoTotalPesosActivos.ToString("N0", esCl)}";
        _lblConsultaInfo.Text = res.UltimaConsultaId > 0
            ? $"Última consulta SAP #{res.UltimaConsultaId} ({res.UltimaConsultaFecha})"
            : "Sin consultas SAP cargadas (importe P020 o BDPañol.mdb)";

        _gridRecientes.DataSource = res.PedidosRecientes;
        SetStatus($"Tablero actualizado: {res.TotalPedidosActivos:N0} pedidos activos, {res.TotalItemsMaestro:N0} repuestos.");
    }
}
