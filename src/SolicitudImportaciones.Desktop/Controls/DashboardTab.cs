using System.Globalization;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Controls;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Printing;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Tablero ejecutivo con KPIs operativos modernizados por planta, proveedor, trámite, proformas y bodega.</summary>
public sealed class DashboardTab : TabControlBase
{
    private static readonly Font FontKpiTitle = new("Segoe UI", 7.8f, FontStyle.Bold);
    private static readonly Font FontKpiSub = new("Segoe UI", 8.0f, FontStyle.Regular);
    private static readonly Font FontKpiValLarge = new("Segoe UI", 16f, FontStyle.Bold);
    private static readonly Font FontKpiValCompact = new("Segoe UI", 13.5f, FontStyle.Bold);

    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly INavigationBridge _nav;

    private readonly Label _lblKpiMesTitle;
    private readonly Label _lblKpiMesVal;
    private readonly Label _lblKpiMesSub;

    private readonly Label _lblKpiAnioTitle;
    private readonly Label _lblKpiAnioVal;
    private readonly Label _lblKpiAnioSub;

    private readonly Label _lblKpiHistoricoVal;
    private readonly Label _lblKpiHistoricoSub;

    private readonly Label _lblKpiMontoVal;
    private readonly Label _lblKpiMontoSub;

    private readonly Label _lblKpiProveedorVal;
    private readonly Label _lblKpiProveedorSub;

    private readonly Label _lblKpiTramiteVal;
    private readonly Label _lblKpiTramiteSub;

    private readonly Label _lblKpiProformasVal;
    private readonly Label _lblKpiProformasSub;

    private readonly Label _lblKpiBodegaVal;
    private readonly Label _lblKpiBodegaSub;

    private readonly Label _lblResumenInfo;
    private readonly DoubleBufferedDataGridView _gridRecientes;
    private readonly Button _btnRefresh;
    private readonly Button _btnGoPedido;
    private readonly Button _btnGoGestion;
    private readonly Button _btnGoProformas;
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 206));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        TableLayoutPanel kpiGrid = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 8)
        };
        for (int c = 0; c < 4; c++)
        {
            kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        }

        kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        (_lblKpiMesTitle, _lblKpiMesVal, _lblKpiMesSub) = CreateKpiCard(
            kpiGrid, 0, 0, "SOLICITUDES ESTE MES", "0", "0 PE · 0 TE · $ 0,000", AppTheme.AccentCyan, () => _nav.NavigateToModule<PedidosGestionTab>());
        (_lblKpiAnioTitle, _lblKpiAnioVal, _lblKpiAnioSub) = CreateKpiCard(
            kpiGrid, 1, 0, $"SOLICITUDES AÑO {DateTime.Today.Year}", "0", "0 PE · 0 TE · $ 0,000", AppTheme.AccentBlue, () => _nav.NavigateToModule<PedidosGestionTab>());
        (_, _lblKpiHistoricoVal, _lblKpiHistoricoSub) = CreateKpiCard(
            kpiGrid, 2, 0, "HISTÓRICO ACTIVO (PE / TE)", "0", "0 PE · 0 TE · Anul.: 0", AppTheme.SidebarDark, () => _nav.NavigateToModule<PedidosTab>());
        (_, _lblKpiMontoVal, _lblKpiMontoSub) = CreateKpiCard(
            kpiGrid, 3, 0, "MONTO ACTIVO ACUMULADO", "$ 0,000", "Este año: $ 0,000", AppTheme.AccentEmerald, () => _nav.NavigateToModule<PedidosGestionTab>(), valueSizePt: 13.5f);

        (_, _lblKpiProveedorVal, _lblKpiProveedorSub) = CreateKpiCard(
            kpiGrid, 0, 1, "PROVEEDOR PRINCIPAL", "—", "0 solicitudes · $ 0,000", Color.FromArgb(109, 40, 217), () => _nav.NavigateToModule<PedidosGestionTab>(), valueSizePt: 13.5f);
        (_, _lblKpiTramiteVal, _lblKpiTramiteSub) = CreateKpiCard(
            kpiGrid, 1, 1, "CANTIDAD POR TRÁMITE", "0 / 0 / 0", "Rep.: 0 · Inmed.: 0 · Urg.: 0", AppTheme.AccentAmber, () => _nav.NavigateToModule<PedidosGestionTab>(), valueSizePt: 13f);
        (_, _lblKpiProformasVal, _lblKpiProformasSub) = CreateKpiCard(
            kpiGrid, 2, 1, "ANÁLISIS PROFORMAS", "0", "Con archivo: 0 · Pedidos: 0", Color.FromArgb(15, 118, 110), () => _nav.NavigateToModule<ProformasTab>());
        (_, _lblKpiBodegaVal, _lblKpiBodegaSub) = CreateKpiCard(
            kpiGrid, 3, 1, "BODEGA, SAP Y MAESTRO", "0 pend.", "Rec.: 0 · Sin SAP: 0 · Ítems: 0", Color.FromArgb(51, 65, 85), () => _nav.NavigateToModule<RecepcionesTab>(), valueSizePt: 14f);

        Panel actionBar = AppTheme.CreateCard();
        actionBar.Dock = DockStyle.Fill;
        actionBar.AutoSize = true;
        actionBar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        actionBar.Padding = new Padding(10, 7, 10, 6);
        actionBar.Margin = new Padding(0, 0, 0, 8);

        FlowLayoutPanel flow = new()
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(0)
        };
        _btnRefresh = AppTheme.CreateButton("Actualizar KPIs", IconKind.Refresh, ButtonVariant.Secondary, (_, _) => RunSafe(ActivateAsync, _btnRefresh), "Recargar métricas ejecutivas", ToolTipControl, height: 32);
        _btnGoPedido = AppTheme.CreateButton("Nueva PE/TE", IconKind.Order, ButtonVariant.Success, (_, _) => _nav.NavigateToModule<PedidosTab>(), "Crear solicitud Planta PE o TE", ToolTipControl, height: 32);
        _btnGoGestion = AppTheme.CreateButton("Informes / Moderación", IconKind.Report, ButtonVariant.Primary, (_, _) => _nav.NavigateToModule<PedidosGestionTab>(), "Panel CRUD completo, moderación e informes PE/TE", ToolTipControl, height: 32);
        _btnGoProformas = AppTheme.CreateButton("Análisis Proformas", IconKind.Link, ButtonVariant.Secondary, (_, _) => _nav.NavigateToModule<ProformasTab>(), "Consultar e imprimir análisis de proformas asociadas", ToolTipControl, height: 32);
        _btnGoRecepcion = AppTheme.CreateButton("Recepción Bodega", IconKind.Package, ButtonVariant.Gold, (_, _) => _nav.NavigateToModule<RecepcionesTab>(), "Registrar recepciones e ingresos SAP", ToolTipControl, height: 32);
        _btnGoMdb = AppTheme.CreateButton("Importar MDB", IconKind.Database, ButtonVariant.Warning, (_, _) => _nav.NavigateToModule<MigracionMdbTab>(), "Auditar o migrar base Access BDPañol.mdb", ToolTipControl, height: 32);
        flow.Controls.AddRange([_btnRefresh, _btnGoPedido, _btnGoGestion, _btnGoProformas, _btnGoRecepcion, _btnGoMdb]);

        _lblResumenInfo = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 20,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = FontKpiSub,
            ForeColor = AppTheme.TextSecondary,
            Padding = new Padding(2, 4, 2, 0),
            Text = "Resumen operativo PE / TE · SQLite WAL"
        };
        actionBar.Controls.Add(_lblResumenInfo);
        actionBar.Controls.Add(flow);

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
            Width = 120,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N3", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _gridRecientes.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = "TotalPesos",
            HeaderText = "Total CLP",
            Width = 148,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "$ #,##0.000", Alignment = DataGridViewContentAlignment.MiddleRight }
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
            () => _lblResumenInfo.Text,
            onRefresh: () => RunSafe(ActivateAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Previsualizar Solicitud Oficial...", IconKind.Order, () => RunSafe(PreviewSelectedOrderDocAsync), () => _gridRecientes.CurrentRow?.DataBoundItem is PedidoImportacion),
                new ContextMenuEntry("Imprimir Solicitud Oficial Directo...", IconKind.Print, () => RunSafe(PrintSelectedOrderDocAsync), () => _gridRecientes.CurrentRow?.DataBoundItem is PedidoImportacion),
                new ContextMenuEntry("Nueva Solicitud PE/TE", IconKind.Plus, () => _nav.NavigateToModule<PedidosTab>(), () => _session.HasPermission(PermisoSistema.CrearPedidos), SeparatorBefore: true),
                new ContextMenuEntry("Editar en Solicitudes PE/TE", IconKind.Edit, () =>
                {
                    if (_gridRecientes.CurrentRow?.DataBoundItem is PedidoImportacion p) _nav.OpenOrderInEditor(p.IdPedido);
                }, () => _gridRecientes.CurrentRow?.DataBoundItem is PedidoImportacion),
                new ContextMenuEntry("Abrir Informes y Moderación", IconKind.Report, () => _nav.NavigateToModule<PedidosGestionTab>()),
                new ContextMenuEntry("Abrir Análisis Proformas", IconKind.Link, () => _nav.NavigateToModule<ProformasTab>()),
                new ContextMenuEntry("Ir a Recepción en Bodega", IconKind.Package, () =>
                {
                    if (_gridRecientes.CurrentRow?.DataBoundItem is PedidoImportacion p) _nav.OpenReceptionForOrder(p.IdPedido);
                }, () => _gridRecientes.CurrentRow?.DataBoundItem is PedidoImportacion && _session.HasPermission(PermisoSistema.GestionarRecepciones), SeparatorBefore: true)
            ]);

        ContextMenuHelper.AttachContainerMenu(
            kpiGrid,
            this,
            "Dashboard Ejecutivo — Cambiaso Hnos.",
            () => _lblResumenInfo.Text,
            BuildKpiSummaryFields,
            () => DirectPrintService.CreateFichaPrintDocument(
                "DASHBOARD EJECUTIVO — INDICADORES DE IMPORTACIÓN",
                _lblResumenInfo.Text,
                BuildKpiSummaryFields(),
                _gridRecientes),
            new ContextMenuEntry("Nueva Solicitud PE/TE", IconKind.Order, () => _nav.NavigateToModule<PedidosTab>(), () => _session.HasPermission(PermisoSistema.CrearPedidos)),
            new ContextMenuEntry("Informes y Moderación", IconKind.Report, () => _nav.NavigateToModule<PedidosGestionTab>()),
            new ContextMenuEntry("Análisis Proformas", IconKind.Link, () => _nav.NavigateToModule<ProformasTab>()),
            new ContextMenuEntry("Actualizar KPIs", IconKind.Refresh, () => RunSafe(ActivateAsync)));

        root.Controls.Add(kpiGrid, 0, 0);
        root.Controls.Add(actionBar, 0, 1);
        root.Controls.Add(gridCard, 0, 2);
        Controls.Add(root);
    }

    private IReadOnlyList<(string Campo, string Valor)> BuildKpiSummaryFields() =>
    [
        (_lblKpiMesTitle.Text, $"{_lblKpiMesVal.Text} ({_lblKpiMesSub.Text})"),
        (_lblKpiAnioTitle.Text, $"{_lblKpiAnioVal.Text} ({_lblKpiAnioSub.Text})"),
        ("Histórico Activo (PE / TE)", $"{_lblKpiHistoricoVal.Text} ({_lblKpiHistoricoSub.Text})"),
        ("Monto Activo Acumulado", $"{_lblKpiMontoVal.Text} ({_lblKpiMontoSub.Text})"),
        ("Proveedor Principal", $"{_lblKpiProveedorVal.Text} ({_lblKpiProveedorSub.Text})"),
        ("Cantidad por Trámite", $"{_lblKpiTramiteVal.Text} ({_lblKpiTramiteSub.Text})"),
        ("Análisis de Proformas", $"{_lblKpiProformasVal.Text} ({_lblKpiProformasSub.Text})"),
        ("Bodega, SAP y Maestro", $"{_lblKpiBodegaVal.Text} ({_lblKpiBodegaSub.Text})"),
        ("Resumen Ejecutivo", _lblResumenInfo.Text)
    ];

    private (Label TitleLabel, Label ValueLabel, Label SubLabel) CreateKpiCard(
        TableLayoutPanel parent,
        int col,
        int row,
        string title,
        string initialVal,
        string initialSub,
        Color accent,
        Action? onClick = null,
        float valueSizePt = 16f)
    {
        Panel card = new()
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.CardSurface,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(col == 0 ? 0 : 6, row == 0 ? 0 : 6, 0, 0),
            Padding = new Padding(10, 6, 10, 6),
            Cursor = onClick is null ? Cursors.Default : Cursors.Hand
        };

        Panel bar = new() { Dock = DockStyle.Top, Height = 4, BackColor = accent };
        Label lblTit = new()
        {
            Text = title,
            Font = FontKpiTitle,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Top,
            Height = 20,
            TextAlign = ContentAlignment.BottomLeft
        };
        Label lblSub = new()
        {
            Text = initialSub,
            Font = FontKpiSub,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Bottom,
            Height = 20,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        Label lblVal = new()
        {
            Text = initialVal,
            Font = valueSizePt < 15f ? FontKpiValCompact : FontKpiValLarge,
            ForeColor = accent,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };

        if (onClick is not null)
        {
            EventHandler clickHandler = (_, _) => onClick();
            card.Click += clickHandler;
            bar.Click += clickHandler;
            lblTit.Click += clickHandler;
            lblSub.Click += clickHandler;
            lblVal.Click += clickHandler;
        }

        card.Controls.Add(lblVal);
        card.Controls.Add(lblSub);
        card.Controls.Add(lblTit);
        card.Controls.Add(bar);
        parent.Controls.Add(card, col, row);
        return (lblTit, lblVal, lblSub);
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
        DateTime today = DateTime.Today;

        _lblKpiMesTitle.Text = $"ESTE MES ({today.ToString("MMM yyyy", esCl).ToUpperInvariant()})";
        _lblKpiMesVal.Text = res.PedidosMesTotal.ToString("N0", esCl);
        _lblKpiMesSub.Text = $"{res.PedidosMesPe:N0} PE · {res.PedidosMesTe:N0} TE · $ {res.MontoMesClp.ToString("N3", esCl)}";

        _lblKpiAnioTitle.Text = $"AÑO {today.Year} (PE / TE)";
        _lblKpiAnioVal.Text = res.PedidosAnioTotal.ToString("N0", esCl);
        _lblKpiAnioSub.Text = $"{res.PedidosAnioPe:N0} PE · {res.PedidosAnioTe:N0} TE · $ {res.MontoAnioClp.ToString("N3", esCl)}";

        _lblKpiHistoricoVal.Text = res.TotalPedidosActivos.ToString("N0", esCl);
        _lblKpiHistoricoSub.Text = $"{res.PedidosPe:N0} PE · {res.PedidosTe:N0} TE · Anuladas: {res.PedidosAnulados:N0}";

        _lblKpiMontoVal.Text = $"$ {res.MontoTotalPesosActivos.ToString("N3", esCl)}";
        _lblKpiMontoSub.Text = $"Año {today.Year}: $ {res.MontoAnioClp.ToString("N3", esCl)}";

        _lblKpiProveedorVal.Text = string.IsNullOrWhiteSpace(res.TopProveedorNombre) ? "—" : res.TopProveedorNombre;
        _lblKpiProveedorSub.Text = $"{res.TopProveedorSolicitudes:N0} sol. · $ {res.TopProveedorMontoClp.ToString("N3", esCl)}";
        if (!string.IsNullOrWhiteSpace(res.TopProveedoresResumen))
        {
            ToolTipControl.SetToolTip(_lblKpiProveedorVal, $"Top Proveedores: {res.TopProveedoresResumen}");
            ToolTipControl.SetToolTip(_lblKpiProveedorSub, $"Top Proveedores: {res.TopProveedoresResumen}");
        }

        _lblKpiTramiteVal.Text = $"R:{res.TramiteRepuesto:N0} | I:{res.TramiteInstalacionInmediata:N0} | U:{res.TramiteInstalacionInmediataUrgente:N0}";
        _lblKpiTramiteSub.Text = $"Rep.: {res.TramiteRepuesto:N0} · Inst. Inm.: {res.TramiteInstalacionInmediata:N0} · Urg.: {res.TramiteInstalacionInmediataUrgente:N0}";

        _lblKpiProformasVal.Text = res.TotalProformasDistintas.ToString("N0", esCl);
        _lblKpiProformasSub.Text = $"Con archivo: {res.ProformasConArchivo:N0} · En {res.PedidosConProforma:N0} pedidos";

        _lblKpiBodegaVal.Text = $"{res.LineasPendientes:N0} pend.";
        _lblKpiBodegaSub.Text = $"Rec.: {res.LineasRecibidas:N0} · Sin SAP: {res.PedidosSinSap:N0} · Ítems: {res.TotalItemsMaestro:N0}";

        string topTxt = string.IsNullOrWhiteSpace(res.TopProveedoresResumen) ? string.Empty : $" · Top: {res.TopProveedoresResumen}";
        _lblResumenInfo.Text = $"Cotizaciones: {res.TotalCotizaciones:N0} · Sin SAP: {res.PedidosSinSap:N0}{topTxt}";

        _gridRecientes.DataSource = res.PedidosRecientes;
        SetStatus($"Tablero actualizado: {res.PedidosMesTotal:N0} este mes, {res.PedidosAnioTotal:N0} en {today.Year}, {res.TotalPedidosActivos:N0} activas.");
    }

    private Task PreviewSelectedOrderDocAsync() => PrintSelectedOrderDocAsync(directPrint: false);

    private Task PrintSelectedOrderDocAsync() => PrintSelectedOrderDocAsync(directPrint: true);

    private async Task PrintSelectedOrderDocAsync(bool directPrint)
    {
        if (_gridRecientes.CurrentRow?.DataBoundItem is not PedidoImportacion sel) return;
        PedidoImportacion? full = await _app.GetPedidoCompletoAsync(sel.IdPedido);
        if (full is null) return;
        IReadOnlyList<PlantaConfiguracion> plantas = await _app.GetPlantasConfigAsync();
        PlantaConfiguracion cfg = plantas.FirstOrDefault(p => p.Planta == full.Planta) ?? new PlantaConfiguracion { Planta = full.Planta };
        if (directPrint)
        {
            DirectPrintService.PrintPedidoDirect(this, full, cfg);
        }
        else
        {
            DirectPrintService.ShowPrintPreviewPedido(this, full, cfg);
        }
    }
}
