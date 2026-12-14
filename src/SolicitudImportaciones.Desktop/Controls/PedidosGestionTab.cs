using System.Globalization;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Printing;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;

namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>
/// Módulo 2: Panel maestro de Informes, Moderación de Estados y Gestión CRUD completa
/// para Solicitudes de Importación Planta PE y Planta TE.
/// </summary>
public sealed class PedidosGestionTab : TabControlBase
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly AppSettings _settings;
    private readonly IAppSettingsStore? _settingsStore;
    private readonly INavigationBridge _nav;

    private readonly ComboBox _cbPlanta;
    private readonly ComboBox _cbEstado;
    private readonly ComboBox _cbTramite;
    private readonly CheckBox _chkFechas;
    private readonly DateTimePicker _dtpDesde;
    private readonly DateTimePicker _dtpHasta;
    private readonly TextBox _txtFiltro;
    private readonly Button _btnBuscar;
    private readonly Button _btnLimpiar;

    private readonly Label _lblKpis;
    private readonly ComboBox _cbModEstado;
    private readonly TextBox _txtMotivo;
    private readonly Button _btnModerar;

    private readonly DoubleBufferedDataGridView _gridPedidos;
    private readonly DoubleBufferedDataGridView _gridDetalle;

    private readonly Button _btnNuevo;
    private readonly Button _btnEditar;
    private readonly Button _btnDuplicar;
    private readonly Button _btnEliminar;
    private readonly Button _btnRecepcion;
    private readonly Button _btnImprimirPed;
    private readonly Button _btnPedExcel;
    private readonly Button _btnPedPdf;
    private readonly Button _btnImprimirInf;
    private readonly Button _btnInfExcel;
    private readonly Button _btnInfPdf;

    private readonly System.Windows.Forms.Timer _searchDebounce;
    private readonly System.Windows.Forms.Timer _detailDebounce;
    private List<PedidoImportacion> _currentPedidos = [];
    private bool _suppressReload;
    private bool _suppressSelectionDetail;

    public PedidosGestionTab(ImportacionesAppService app, AuthSessionService session, AppSettings settings, INavigationBridge nav, IAppSettingsStore? settingsStore = null)
    {
        _app = app;
        _session = session;
        _settings = settings;
        _settingsStore = settingsStore;
        _nav = nav;

        _searchDebounce = CreateDebounceTimer(220, () => RunSafe(LoadPedidosAsync));
        _detailDebounce = CreateDebounceTimer(90, () => RunSafe(LoadSelectedOrderDetailAsync));

        TableLayoutPanel root = new() { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // 1. Barra de filtros multicriterio
        FlowLayoutPanel fFilter = new()
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(8, 6, 8, 4),
            Margin = new Padding(0, 0, 0, 6)
        };

        fFilter.Controls.Add(new Label { Text = "Planta:", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(0, 9, 3, 0) });
        _cbPlanta = AppTheme.CreateComboBox(74);
        _cbPlanta.Items.AddRange(["Todas", "PE", "TE"]);
        _cbPlanta.SelectedIndex = 0;
        _cbPlanta.SelectedIndexChanged += (_, _) => { if (!_suppressReload) RunSafe(LoadPedidosAsync); };
        fFilter.Controls.Add(_cbPlanta);

        fFilter.Controls.Add(new Label { Text = "Estado:", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(5, 9, 3, 0) });
        _cbEstado = AppTheme.CreateComboBox(90);
        _cbEstado.Items.AddRange(["Todos", "Activo", "Pendiente", "Completado", "Anulado"]);
        _cbEstado.SelectedIndex = 0;
        _cbEstado.SelectedIndexChanged += (_, _) => { if (!_suppressReload) RunSafe(LoadPedidosAsync); };
        fFilter.Controls.Add(_cbEstado);

        fFilter.Controls.Add(new Label { Text = "Trámite:", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(5, 9, 3, 0) });
        _cbTramite = AppTheme.CreateComboBox(112);
        _cbTramite.Items.AddRange(["Todos", "Repuesto", "InstalacionInmediata", "InstalacionInmediataUrgente"]);
        _cbTramite.SelectedIndex = 0;
        _cbTramite.SelectedIndexChanged += (_, _) => { if (!_suppressReload) RunSafe(LoadPedidosAsync); };
        fFilter.Controls.Add(_cbTramite);

        (DateTime primerDiaMes, DateTime hoy) = GetDefaultDateRange();
        _chkFechas = new CheckBox { Text = "Fechas:", Font = AppTheme.FontSmallBold, AutoSize = true, Checked = true, Margin = new Padding(4, 8, 2, 0) };
        _dtpDesde = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 100, Font = AppTheme.FontSmall, Value = primerDiaMes, Enabled = true };
        _dtpHasta = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 100, Font = AppTheme.FontSmall, Value = hoy, Enabled = true };
        _chkFechas.CheckedChanged += (_, _) =>
        {
            _dtpDesde.Enabled = _chkFechas.Checked;
            _dtpHasta.Enabled = _chkFechas.Checked;
            if (!_suppressReload) RunSafe(LoadPedidosAsync);
        };
        _dtpDesde.ValueChanged += (_, _) => OnDateRangeChanged();
        _dtpHasta.ValueChanged += (_, _) => OnDateRangeChanged();
        fFilter.Controls.AddRange([_chkFechas, _dtpDesde, _dtpHasta]);

        _txtFiltro = AppTheme.CreateTextBox(120, "Pedido, Prov., SAP...");
        _txtFiltro.TextChanged += (_, _) =>
        {
            if (!_suppressReload)
            {
                _searchDebounce.Stop();
                _searchDebounce.Start();
            }
        };
        _txtFiltro.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                _searchDebounce.Stop();
                RunSafe(LoadPedidosAsync);
            }
        };
        fFilter.Controls.Add(_txtFiltro);

        _btnBuscar = AppTheme.CreateButton("Buscar", IconKind.Search, ButtonVariant.Primary, (_, _) => RunSafe(LoadPedidosAsync, _btnBuscar), "Aplicar filtros de búsqueda", ToolTipControl, height: 32);
        _btnLimpiar = AppTheme.CreateButton("Limpiar", IconKind.Refresh, ButtonVariant.Secondary, (_, _) => RunSafe(ResetFiltersAsync, _btnLimpiar), "Restablecer todos los filtros", ToolTipControl, height: 32);
        fFilter.Controls.AddRange([_btnBuscar, _btnLimpiar]);

        // 2. Cinta KPI + Moderación rápida de estado
        FlowLayoutPanel fMod = new()
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(8, 6, 8, 4),
            Margin = new Padding(0, 0, 0, 6)
        };

        _lblKpis = new Label
        {
            AutoSize = true,
            MinimumSize = new Size(0, 26),
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.SidebarDark,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 6, 12, 2),
            Text = "Cargando resumen..."
        };
        fMod.Controls.Add(_lblKpis);

        fMod.Controls.Add(new Label { Text = "Moderar estado:", Font = AppTheme.FontSmallBold, ForeColor = AppTheme.AccentBlue, AutoSize = true, Margin = new Padding(4, 9, 3, 0) });
        _cbModEstado = AppTheme.CreateComboBox(102);
        _cbModEstado.DataSource = Enum.GetValues<EstadoPedido>();
        _txtMotivo = AppTheme.CreateTextBox(125, "Motivo / obs...");
        _btnModerar = AppTheme.CreateButton("Aplicar Estado", IconKind.Check, ButtonVariant.Warning, (_, _) => RunSafe(ApplyModerationAsync, _btnModerar), "Cambia el estado de la solicitud seleccionada con auditoría", ToolTipControl, height: 32);
        fMod.Controls.AddRange([_cbModEstado, _txtMotivo, _btnModerar]);

        // 3. Vista Maestro / Detalle
        TableLayoutPanel split = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 40));

        Panel masterCard = AppTheme.CreateCard("LISTADO MAESTRO DE SOLICITUDES PE / TE (Doble clic para editar)");
        masterCard.Dock = DockStyle.Fill;
        masterCard.Margin = new Padding(0, 0, 0, 6);
        _gridPedidos = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_gridPedidos, readOnly: true);
        ConfigureMasterColumns();
        _gridPedidos.CellFormatting += OnMasterCellFormatting;
        _gridPedidos.SelectionChanged += (_, _) =>
        {
            UpdateSelectionButtonStates();
            if (_suppressSelectionDetail) return;
            _detailDebounce.Stop();
            _detailDebounce.Start();
        };
        _gridPedidos.CellDoubleClick += (_, _) => OpenSelectedInEditor();
        masterCard.Controls.Add(_gridPedidos);
        _gridPedidos.BringToFront();

        Panel detailCard = AppTheme.CreateCard("DETALLE DE ÍTEMS Y RECEPCIÓN DE LA SOLICITUD SELECCIONADA");
        detailCard.Dock = DockStyle.Fill;
        _gridDetalle = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_gridDetalle, readOnly: true);
        ConfigureDetailColumns();
        detailCard.Controls.Add(_gridDetalle);
        _gridDetalle.BringToFront();

        split.Controls.Add(masterCard, 0, 0);
        split.Controls.Add(detailCard, 0, 1);

        // 4. Barra inferior CRUD + Impresión Directa + Informes Excel/PDF
        FlowLayoutPanel fActions = new()
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(8, 6, 8, 4),
            Margin = new Padding(0, 6, 0, 0)
        };

        _btnNuevo = AppTheme.CreateButton("Nueva PE/TE", IconKind.Plus, ButtonVariant.Success, (_, _) => OpenNewOrderInEditor(), "Crear nueva solicitud Planta PE o TE", ToolTipControl, height: 32);
        _btnEditar = AppTheme.CreateButton("Editar", IconKind.Edit, ButtonVariant.Primary, (_, _) => OpenSelectedInEditor(), "Abrir solicitud seleccionada en Editor PE/TE", ToolTipControl, height: 32);
        _btnDuplicar = AppTheme.CreateButton("Duplicar", IconKind.Copy, ButtonVariant.Secondary, (_, _) => RunSafe(DuplicateSelectedAsync, _btnDuplicar), "Clonar solicitud seleccionada como nueva orden", ToolTipControl, height: 32);
        _btnEliminar = AppTheme.CreateButton("Eliminar", IconKind.Trash, ButtonVariant.Danger, (_, _) => RunSafe(DeleteSelectedAsync, _btnEliminar), "Eliminar solicitud sin recepciones registradas", ToolTipControl, height: 32);
        _btnRecepcion = AppTheme.CreateButton("Recepción", IconKind.Package, ButtonVariant.Gold, (_, _) => OpenSelectedInReception(), "Ir a Recepción en Bodega para este pedido", ToolTipControl, height: 32);
        _btnImprimirPed = AppTheme.CreateButton("Imprimir", IconKind.Print, ButtonVariant.Secondary, (_, _) => RunSafe(PrintSelectedOrderAsync, _btnImprimirPed), "Vista previa e impresión directa de la solicitud", ToolTipControl, height: 32);
        _btnPedExcel = AppTheme.CreateButton("Ped. Excel", IconKind.Excel, ButtonVariant.Secondary, (_, _) => RunSafe(() => ExportSelectedOrderAsync(false), _btnPedExcel), "Exportar solicitud seleccionada a Excel", ToolTipControl, height: 32);
        _btnPedPdf = AppTheme.CreateButton("Ped. PDF", IconKind.Pdf, ButtonVariant.Secondary, (_, _) => RunSafe(() => ExportSelectedOrderAsync(true), _btnPedPdf), "Exportar solicitud seleccionada a PDF", ToolTipControl, height: 32);
        _btnImprimirInf = AppTheme.CreateButton("Imp. Informe", IconKind.Report, ButtonVariant.Primary, (_, _) => PrintConsolidatedReport(), "Vista previa e impresión del informe consolidado", ToolTipControl, height: 32);
        _btnInfExcel = AppTheme.CreateButton("Inf. Excel", IconKind.Excel, ButtonVariant.Success, (_, _) => RunSafe(() => ExportReportAsync(false), _btnInfExcel), "Exportar informe filtrado a Excel", ToolTipControl, height: 32);
        _btnInfPdf = AppTheme.CreateButton("Inf. PDF", IconKind.Pdf, ButtonVariant.Danger, (_, _) => RunSafe(() => ExportReportAsync(true), _btnInfPdf), "Exportar informe filtrado a PDF", ToolTipControl, height: 32);

        foreach (Button b in new[] { _btnNuevo, _btnEditar, _btnDuplicar, _btnEliminar, _btnRecepcion, _btnImprimirPed, _btnPedExcel, _btnPedPdf, _btnImprimirInf, _btnInfExcel, _btnInfPdf })
        {
            b.Margin = new Padding(0, 0, 4, 2);
        }

        ContextMenuHelper.AttachGridMenu(
            _gridPedidos,
            this,
            () => "Listado Maestro de Solicitudes PE / TE",
            () => GetFilterParams().Descripcion,
            onVisualizar: _ => RunSafe(PreviewSelectedOrderFichaAsync),
            onRefresh: () => RunSafe(LoadPedidosAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Previsualizar Solicitud Individual...", IconKind.Report, () => RunSafe(() => PrintSelectedOrderAsync(directPrint: false)), () => GetSelectedOrder() is not null),
                new ContextMenuEntry("Imprimir Solicitud Directo...", IconKind.Print, () => RunSafe(() => PrintSelectedOrderAsync(directPrint: true)), () => GetSelectedOrder() is not null),
                new ContextMenuEntry("Previsualizar Informe Consolidado...", IconKind.Report, () => PrintConsolidatedReport(directPrint: false), () => _currentPedidos.Count > 0),
                new ContextMenuEntry("Imprimir Informe Consolidado Directo...", IconKind.Print, () => PrintConsolidatedReport(directPrint: true), () => _currentPedidos.Count > 0),
                new ContextMenuEntry("Nueva Solicitud PE/TE", IconKind.Plus, OpenNewOrderInEditor, () => _session.HasPermission(PermisoSistema.CrearPedidos), SeparatorBefore: true),
                new ContextMenuEntry("Editar en Solicitudes PE/TE", IconKind.Edit, OpenSelectedInEditor, () => GetSelectedOrder() is not null),
                new ContextMenuEntry("Duplicar Solicitud...", IconKind.Copy, () => RunSafe(DuplicateSelectedAsync), () => GetSelectedOrder() is not null && _session.HasPermission(PermisoSistema.CrearPedidos)),
                new ContextMenuEntry("Aplicar Moderación de Estado", IconKind.Check, () => RunSafe(ApplyModerationAsync, _btnModerar), () => GetSelectedOrder() is not null && CanModerateSelectedTarget(), SeparatorBefore: false),
                new ContextMenuEntry("Eliminar Solicitud...", IconKind.Trash, () => RunSafe(DeleteSelectedAsync, _btnEliminar), () => GetSelectedOrder() is not null && _session.HasPermission(PermisoSistema.AnularEliminarPedidos)),
                new ContextMenuEntry("Ir a Recepción Bodega", IconKind.Package, OpenSelectedInReception, () => GetSelectedOrder() is not null && _session.HasPermission(PermisoSistema.GestionarRecepciones), SeparatorBefore: true),
                new ContextMenuEntry("Exportar Solicitud a Excel", IconKind.Excel, () => RunSafe(() => ExportSelectedOrderAsync(false)), () => GetSelectedOrder() is not null),
                new ContextMenuEntry("Exportar Solicitud a PDF", IconKind.Pdf, () => RunSafe(() => ExportSelectedOrderAsync(true)), () => GetSelectedOrder() is not null),
                new ContextMenuEntry("Exportar Informe Filtrado Excel", IconKind.Excel, () => RunSafe(() => ExportReportAsync(false)), () => _currentPedidos.Count > 0),
                new ContextMenuEntry("Exportar Informe Filtrado PDF", IconKind.Pdf, () => RunSafe(() => ExportReportAsync(true)), () => _currentPedidos.Count > 0)
            ]);

        ContextMenuHelper.AttachGridMenu(
            _gridDetalle,
            this,
            () => $"Detalle Ítems — {GetSelectedOrder()?.IdPedido ?? "Solicitud"}",
            () => GetSelectedOrder()?.AsuntoProveedor ?? string.Empty,
            onRefresh: () => RunSafe(LoadSelectedOrderDetailAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Previsualizar Solicitud Oficial...", IconKind.Order, () => RunSafe(() => PrintSelectedOrderAsync(directPrint: false)), () => GetSelectedOrder() is not null),
                new ContextMenuEntry("Imprimir Solicitud Oficial Directo...", IconKind.Print, () => RunSafe(() => PrintSelectedOrderAsync(directPrint: true)), () => GetSelectedOrder() is not null),
                new ContextMenuEntry("Editar Solicitud en PE/TE", IconKind.Edit, OpenSelectedInEditor, () => GetSelectedOrder() is not null, SeparatorBefore: true),
                new ContextMenuEntry("Ir a Recepción Bodega", IconKind.Package, OpenSelectedInReception, () => GetSelectedOrder() is not null && _session.HasPermission(PermisoSistema.GestionarRecepciones))
            ]);

        fActions.Controls.AddRange([_btnNuevo, _btnEditar, _btnDuplicar, _btnEliminar, _btnRecepcion, _btnImprimirPed, _btnPedExcel, _btnPedPdf, _btnImprimirInf, _btnInfExcel, _btnInfPdf]);

        root.Controls.Add(fFilter, 0, 0);
        root.Controls.Add(fMod, 0, 1);
        root.Controls.Add(split, 0, 2);
        root.Controls.Add(fActions, 0, 3);
        Controls.Add(root);
    }

    public override async Task ActivateAsync()
    {
        RefreshPermissions();
        await LoadPedidosAsync();
    }

    public override void RefreshPermissions()
    {
        bool canCreate = _session.HasPermission(PermisoSistema.CrearPedidos);
        bool canEdit = _session.HasPermission(PermisoSistema.ModificarPedidos);
        bool canDelete = _session.HasPermission(PermisoSistema.AnularEliminarPedidos);
        bool canModerate = canEdit || canDelete;

        _btnNuevo.Enabled = canCreate;
        _cbModEstado.Enabled = canModerate;
        _txtMotivo.ReadOnly = !canModerate;
        _btnModerar.Enabled = canModerate;
        UpdateSelectionButtonStates();
    }

    private bool CanModerateSelectedTarget()
    {
        EstadoPedido target = _cbModEstado.SelectedItem is EstadoPedido st ? st : EstadoPedido.Activo;
        return target == EstadoPedido.Anulado
            ? _session.HasPermission(PermisoSistema.AnularEliminarPedidos)
            : _session.HasPermission(PermisoSistema.ModificarPedidos);
    }

    private void UpdateSelectionButtonStates()
    {
        bool hasOrder = GetSelectedOrder() is not null;
        bool canCreate = _session.HasPermission(PermisoSistema.CrearPedidos);
        bool canDelete = _session.HasPermission(PermisoSistema.AnularEliminarPedidos);
        bool canEdit = _session.HasPermission(PermisoSistema.ModificarPedidos);
        bool canRecep = _session.HasPermission(PermisoSistema.GestionarRecepciones);

        _btnEditar.Enabled = hasOrder && (canEdit || _session.HasPermission(PermisoSistema.ConsultarInformacion));
        _btnDuplicar.Enabled = hasOrder && canCreate;
        _btnEliminar.Enabled = hasOrder && canDelete;
        _btnRecepcion.Enabled = hasOrder && canRecep;
        _btnImprimirPed.Enabled = hasOrder;
        _btnPedExcel.Enabled = hasOrder;
        _btnPedPdf.Enabled = hasOrder;
        _btnModerar.Enabled = hasOrder && (canEdit || canDelete);
    }

    private void ConfigureMasterColumns()
    {
        _gridPedidos.Columns.Add(new DataGridViewTextBoxColumn { Name = "IdPedido", HeaderText = "N° Solicitud", Width = 94 });
        _gridPedidos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Planta", HeaderText = "Planta", Width = 62 });
        _gridPedidos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Fecha", HeaderText = "Fecha", Width = 84 });
        _gridPedidos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Proveedor", HeaderText = "Proveedor / Asunto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 120 });
        _gridPedidos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Tramite", HeaderText = "Trámite", Width = 104 });
        _gridPedidos.Columns.Add(new DataGridViewTextBoxColumn { Name = "SapPo", HeaderText = "Pedido SAP", Width = 86 });
        _gridPedidos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Lineas", HeaderText = "Líneas", Width = 62 });
        _gridPedidos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Moneda", HeaderText = "Mon.", Width = 52 });
        _gridPedidos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Total", HeaderText = "Total Orig.", Width = 96, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridPedidos.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalClp", HeaderText = "Total CLP", Width = 118, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridPedidos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Estado", HeaderText = "Estado", Width = 76 });
        _gridPedidos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Usuario", HeaderText = "Creado Por", Width = 90 });
    }

    private void ConfigureDetailColumns()
    {
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Pos", HeaderText = "Pos.", Width = 46 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "CodSap", HeaderText = "Cód. SAP", Width = 104 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "CodProv", HeaderText = "Cód. Prov.", Width = 112 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Desc", HeaderText = "Descripción Repuesto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 210 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Destino", HeaderText = "Destino", Width = 120 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Cant", HeaderText = "Solic.", Width = 68 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Recib", HeaderText = "Recib.", Width = 68 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Costo", HeaderText = "P. Unit.", Width = 86 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Tot", HeaderText = "Total", Width = 92 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "EstRec", HeaderText = "Recepción", Width = 90 });
    }

    private (PlantaCodigo? Planta, EstadoPedido? Estado, TipoTramite? Tramite, DateOnly? Desde, DateOnly? Hasta, string Filtro, string Descripcion) GetFilterParams()
    {
        PlantaCodigo? planta = _cbPlanta.SelectedIndex switch { 1 => PlantaCodigo.PE, 2 => PlantaCodigo.TE, _ => null };
        EstadoPedido? estado = _cbEstado.SelectedIndex switch
        {
            1 => EstadoPedido.Activo,
            2 => EstadoPedido.Pendiente,
            3 => EstadoPedido.Completado,
            4 => EstadoPedido.Anulado,
            _ => null
        };
        TipoTramite? tramite = _cbTramite.SelectedIndex switch
        {
            1 => TipoTramite.Repuesto,
            2 => TipoTramite.InstalacionInmediata,
            3 => TipoTramite.InstalacionInmediataUrgente,
            _ => null
        };
        DateOnly? desde = _chkFechas.Checked ? DateOnly.FromDateTime(_dtpDesde.Value.Date) : null;
        DateOnly? hasta = _chkFechas.Checked ? DateOnly.FromDateTime(_dtpHasta.Value.Date) : null;
        string filtro = _txtFiltro.Text.Trim();
        string desc = $"Planta: {_cbPlanta.Text} | Estado: {_cbEstado.Text} | Trámite: {_cbTramite.Text}" +
                      (desde.HasValue ? $" | {desde:dd-MM-yyyy} a {hasta:dd-MM-yyyy}" : string.Empty) +
                      (string.IsNullOrEmpty(filtro) ? string.Empty : $" | Búsqueda: '{filtro}'");
        return (planta, estado, tramite, desde, hasta, filtro, desc);
    }

    private async Task LoadPedidosAsync()
    {
        var f = GetFilterParams();
        if (f.Desde.HasValue && f.Hasta.HasValue && f.Desde.Value > f.Hasta.Value)
        {
            MessageBox.Show(this, "La fecha 'Desde' no puede ser posterior a la fecha 'Hasta'.", "Rango de Fechas Inválido", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        IReadOnlyList<PedidoImportacion> lista = await Task.Run(() => _app.GetPedidosFiltradosAsync(f.Planta, f.Estado, f.Tramite, f.Desde, f.Hasta, f.Filtro, limit: 1500));
        _currentPedidos = [.. lista];

        CultureInfo esCl = CultureInfo.GetCultureInfo("es-CL");
        DataGridViewRow[] rows = new DataGridViewRow[_currentPedidos.Count];
        int peCount = 0;
        int teCount = 0;
        int pendCount = 0;
        int anulCount = 0;
        decimal sumClp = 0m;

        for (int i = 0; i < _currentPedidos.Count; i++)
        {
            PedidoImportacion p = _currentPedidos[i];
            if (p.Planta == PlantaCodigo.PE) peCount++;
            else teCount++;

            if (p.EstadoPedido == EstadoPedido.Anulado) anulCount++;
            else
            {
                sumClp += p.TotalPesos;
                if (p.EstadoPedido is EstadoPedido.Activo or EstadoPedido.Pendiente) pendCount++;
            }

            rows[i] = AppTheme.CreateStyledRow(
                _gridPedidos,
                p,
                p.IdPedido,
                p.Planta.ToString(),
                p.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture),
                p.AsuntoProveedor,
                DomainNormalizer.ToDisplayText(p.Tramite),
                p.NumeroPedidoSap,
                $"{p.LineasRecibidas}/{p.CantidadLineas}",
                p.MonedaPrincipal.ToString(),
                p.Total.ToString("N3", esCl),
                $"$ {p.TotalPesos.ToString("N3", esCl)}",
                p.EstadoPedido.ToString(),
                p.CreadoPor);
        }

        _suppressSelectionDetail = true;
        try
        {
            AppTheme.PopulateGridFast(_gridPedidos, rows);
        }
        finally
        {
            _suppressSelectionDetail = false;
        }

        _detailDebounce.Stop();
        _lblKpis.Text = $"Total: {_currentPedidos.Count:N0} (PE: {peCount:N0} | TE: {teCount:N0} | Vig.: {pendCount:N0} | Anul.: {anulCount:N0}) | Activo CLP: $ {sumClp.ToString("N3", esCl)}";
        SetStatus($"Moderación e Informes: {_currentPedidos.Count:N0} solicitudes encontradas.");

        UpdateSelectionButtonStates();
        if (_currentPedidos.Count > 0)
        {
            await LoadSelectedOrderDetailAsync();
        }
        else
        {
            _gridDetalle.Rows.Clear();
        }
    }

    private void OnMasterCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || _gridPedidos.Rows[e.RowIndex].Tag is not PedidoImportacion p)
        {
            return;
        }

        if (p.EstadoPedido == EstadoPedido.Anulado)
        {
            e.CellStyle!.BackColor = Color.FromArgb(241, 245, 249);
            e.CellStyle.ForeColor = AppTheme.TextSecondary;
        }
        else if (p.EstadoPedido == EstadoPedido.Completado)
        {
            e.CellStyle!.BackColor = Color.FromArgb(220, 252, 231);
            e.CellStyle.ForeColor = Color.FromArgb(22, 101, 52);
        }
        else if (p.Tramite == TipoTramite.InstalacionInmediataUrgente)
        {
            e.CellStyle!.BackColor = Color.FromArgb(254, 243, 199);
            e.CellStyle.ForeColor = Color.FromArgb(146, 64, 14);
        }
    }

    private PedidoImportacion? GetSelectedOrder() =>
        _gridPedidos.SelectedRows.Count > 0 ? _gridPedidos.SelectedRows[0].Tag as PedidoImportacion : null;

    private async Task LoadSelectedOrderDetailAsync()
    {
        PedidoImportacion? sel = GetSelectedOrder();
        if (sel is null)
        {
            _gridDetalle.Rows.Clear();
            return;
        }

        _cbModEstado.SelectedItem = sel.EstadoPedido;
        PedidoImportacion? full = await _app.GetPedidoCompletoAsync(sel.IdPedido);
        if (full is null)
        {
            _gridDetalle.Rows.Clear();
            return;
        }

        CultureInfo esCl = CultureInfo.GetCultureInfo("es-CL");
        DataGridViewRow[] rows = new DataGridViewRow[full.Detalles.Count];
        for (int i = 0; i < full.Detalles.Count; i++)
        {
            DetallePedido d = full.Detalles[i];
            rows[i] = AppTheme.CreateStyledRow(
                _gridDetalle,
                d,
                d.Posicion,
                d.CodSap,
                d.CodProveedor,
                d.Descripcion,
                d.Destino,
                d.Cantidad.ToString("0.###", esCl),
                d.CantidadRecibida.ToString("0.###", esCl),
                d.CostoUnitario.ToString("N3", esCl),
                d.TotalLinea.ToString("N3", esCl),
                d.EstadoRecepcion.ToString());
        }

        AppTheme.PopulateGridFast(_gridDetalle, rows);
    }

    private static (DateTime Desde, DateTime Hasta) GetDefaultDateRange()
    {
        DateTime hoy = DateTime.Today;
        return (new DateTime(hoy.Year, hoy.Month, 1), hoy);
    }

    private void OnDateRangeChanged()
    {
        if (_suppressReload || !_chkFechas.Checked)
        {
            return;
        }

        if (_dtpDesde.Value.Date > _dtpHasta.Value.Date)
        {
            SetStatus("Rango pendiente: la fecha 'Desde' no puede superar a 'Hasta'.");
            return;
        }

        RunSafe(LoadPedidosAsync);
    }

    private async Task ResetFiltersAsync()
    {
        (DateTime primerDiaMes, DateTime hoy) = GetDefaultDateRange();
        _suppressReload = true;
        try
        {
            _cbPlanta.SelectedIndex = 0;
            _cbEstado.SelectedIndex = 0;
            _cbTramite.SelectedIndex = 0;
            _dtpDesde.Value = primerDiaMes;
            _dtpHasta.Value = hoy;
            _chkFechas.Checked = true;
            _dtpDesde.Enabled = true;
            _dtpHasta.Enabled = true;
            _txtFiltro.Clear();
            _txtMotivo.Clear();
        }
        finally
        {
            _suppressReload = false;
        }

        await LoadPedidosAsync();
    }

    private async Task ApplyModerationAsync()
    {
        PedidoImportacion? sel = GetSelectedOrder();
        if (sel is null) return;
        EstadoPedido target = _cbModEstado.SelectedItem is EstadoPedido st ? st : EstadoPedido.Activo;
        await _app.UpdateEstadoPedidoAsync(sel.IdPedido, target, _txtMotivo.Text);
        _txtMotivo.Clear();
        SetStatus($"Estado de {sel.IdPedido} moderado a {target}.");
        await LoadPedidosAsync();
    }

    private void OpenNewOrderInEditor() => _nav.NavigateTo(1);

    private void OpenSelectedInEditor()
    {
        PedidoImportacion? sel = GetSelectedOrder();
        if (sel is null) return;
        _nav.OpenOrderInEditor(sel.IdPedido);
    }

    private async Task DuplicateSelectedAsync()
    {
        PedidoImportacion? sel = GetSelectedOrder();
        if (sel is null) return;
        PedidoImportacion copy = await _app.DuplicatePedidoAsync(sel.IdPedido);
        SetStatus($"Solicitud {sel.IdPedido} duplicada como {copy.IdPedido}.");
        await LoadPedidosAsync();
        if (MessageBox.Show(this, $"Se creó la copia {copy.IdPedido} basada en {sel.IdPedido}.\n¿Desea abrirla ahora en el editor de Solicitudes PE/TE?", "Solicitud Duplicada", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            _nav.OpenOrderInEditor(copy.IdPedido);
        }
    }

    private async Task DeleteSelectedAsync()
    {
        PedidoImportacion? sel = GetSelectedOrder();
        if (sel is null) return;
        if (MessageBox.Show(this, $"¿Eliminar físicamente la solicitud '{sel.IdPedido}'?\n(Solo permitido si no registra recepciones en bodega.)", "Confirmar Eliminación", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
        {
            return;
        }

        await _app.DeletePedidoControladoAsync(sel.IdPedido);
        SetStatus($"Solicitud {sel.IdPedido} eliminada.");
        await LoadPedidosAsync();
    }

    private void OpenSelectedInReception()
    {
        PedidoImportacion? sel = GetSelectedOrder();
        if (sel is null) return;
        _nav.OpenReceptionForOrder(sel.IdPedido);
    }

    private async Task PreviewSelectedOrderFichaAsync()
    {
        PedidoImportacion? sel = GetSelectedOrder();
        if (sel is null) return;
        PedidoImportacion? full = await _app.GetPedidoCompletoAsync(sel.IdPedido);
        if (full is null) return;

        IReadOnlyList<PlantaConfiguracion> plantas = await _app.GetPlantasConfigAsync();
        PlantaConfiguracion cfg = plantas.FirstOrDefault(p => p.Planta == full.Planta) ?? new PlantaConfiguracion { Planta = full.Planta };
        CultureInfo esCl = CultureInfo.GetCultureInfo("es-CL");
        IReadOnlyList<(string Campo, string Valor)> campos =
        [
            ("N° Solicitud", full.IdPedido),
            ("Planta", full.Planta.ToString()),
            ("Fecha", full.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture)),
            ("Estado", full.EstadoPedido.ToString()),
            ("Proveedor / Asunto", full.AsuntoProveedor),
            ("Trámite", DomainNormalizer.ToDisplayText(full.Tramite)),
            ("N° Pedido SAP", string.IsNullOrWhiteSpace(full.NumeroPedidoSap) ? "Sin asignar" : full.NumeroPedidoSap),
            ("Moneda Principal", full.MonedaPrincipal.ToString()),
            ("Sub-Total Detalle", full.Subtotal.ToString("N3", esCl)),
            ("Sub-Total Origen", full.Total.ToString("N3", esCl)),
            ("Tasa CLP", full.TasaClp.ToString("N3", esCl)),
            ("Total Pesos CLP", $"$ {full.TotalPesos.ToString("N3", esCl)}"),
            ("Creado Por", full.CreadoPor),
            ("Líneas de Detalle", full.Detalles.Count.ToString(CultureInfo.InvariantCulture))
        ];

        using Forms.EntityPreviewDialog dlg = new(
            $"Solicitud {full.IdPedido} ({full.Planta})",
            full.AsuntoProveedor,
            campos,
            _gridDetalle,
            () => DirectPrintService.CreatePedidoPrintDocument(full, cfg));
        dlg.ShowDialog(this);
    }

    private Task PrintSelectedOrderAsync() => PrintSelectedOrderAsync(directPrint: false);

    private async Task PrintSelectedOrderAsync(bool directPrint)
    {
        PedidoImportacion? sel = GetSelectedOrder();
        if (sel is null) return;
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

    private void PrintConsolidatedReport() => PrintConsolidatedReport(directPrint: false);

    private void PrintConsolidatedReport(bool directPrint)
    {
        if (_currentPedidos.Count == 0)
        {
            MessageBox.Show(this, "No hay solicitudes en el filtro actual para imprimir.", "Imprimir Informe", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (directPrint)
        {
            DirectPrintService.PrintInformePedidosDirect(this, _currentPedidos, GetFilterParams().Descripcion);
        }
        else
        {
            DirectPrintService.ShowPrintPreviewInformePedidos(this, _currentPedidos, GetFilterParams().Descripcion);
        }
    }

    private async Task ExportSelectedOrderAsync(bool asPdf)
    {
        PedidoImportacion? sel = GetSelectedOrder();
        if (sel is null) return;
        await RunExportDialogAsync(
            asPdf ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx",
            asPdf ? "pdf" : "xlsx",
            $"Solicitud_{sel.IdPedido}_{sel.AsuntoProveedor}",
            _settings,
            _settingsStore,
            filePath => Task.Run(() => _app.ExportPedidoAsync(sel.IdPedido, filePath, asPdf)));
    }

    private async Task ExportReportAsync(bool asPdf)
    {
        var f = GetFilterParams();
        if (f.Desde.HasValue && f.Hasta.HasValue && f.Desde.Value > f.Hasta.Value)
        {
            MessageBox.Show(this, "La fecha 'Desde' no puede ser posterior a la fecha 'Hasta'.", "Rango de Fechas Inválido", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        await RunExportDialogAsync(
            asPdf ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx",
            asPdf ? "pdf" : "xlsx",
            $"Informe_Solicitudes_PE_TE_{DateTime.Today:yyyyMMdd}",
            _settings,
            _settingsStore,
            filePath => Task.Run(() => _app.ExportInformePedidosAsync(f.Planta, f.Estado, f.Tramite, f.Desde, f.Hasta, f.Filtro, f.Descripcion, filePath, asPdf)));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
    }
}
