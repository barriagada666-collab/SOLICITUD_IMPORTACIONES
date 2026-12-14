using System.Diagnostics;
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

/// <summary>Módulo 9: Análisis e informe de proformas asociadas a solicitudes PE / TE por fecha, planta, estado y adjunto.</summary>
public sealed class ProformasTab : TabControlBase
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly AppSettings _settings;
    private readonly INavigationBridge _nav;
    private readonly IAppSettingsStore? _settingsStore;

    private readonly ComboBox _cbPlanta;
    private readonly ComboBox _cbEstado;
    private readonly CheckBox _chkFechas;
    private readonly DateTimePicker _dtpDesde;
    private readonly DateTimePicker _dtpHasta;
    private readonly CheckBox _chkSoloArchivo;
    private readonly TextBox _txtFiltro;
    private readonly Button _btnBuscar;
    private readonly Button _btnLimpiar;

    private readonly Label _lblKpiResumen;
    private readonly DoubleBufferedDataGridView _gridProformas;
    private readonly DoubleBufferedDataGridView _gridDetalle;

    private readonly Button _btnAbrirPedido;
    private readonly Button _btnAbrirArchivo;
    private readonly Button _btnPreviewInf;
    private readonly Button _btnPrintInf;
    private readonly Button _btnExcelInf;
    private readonly Button _btnPdfInf;

    private List<ProformaAnalisisItem> _currentProformas = [];
    private bool _suppressSelection;
    private bool _suppressFilterEvents;
    private CancellationTokenSource? _loadCts;

    public ProformasTab(
        ImportacionesAppService app,
        AuthSessionService session,
        AppSettings settings,
        INavigationBridge nav,
        IAppSettingsStore? settingsStore = null)
    {
        _app = app;
        _session = session;
        _settings = settings;
        _nav = nav;
        _settingsStore = settingsStore;

        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14, 10, 14, 10),
            ColumnCount = 1,
            RowCount = 4
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // 1. Barra de filtros
        FlowLayoutPanel fFilter = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 6) };
        _cbPlanta = AppTheme.CreateComboBox(74);
        _cbPlanta.Items.AddRange(["Todas", "PE", "TE"]);
        _cbPlanta.SelectedIndex = 0;
        _cbPlanta.SelectedIndexChanged += (_, _) => { if (!_suppressFilterEvents) RunSafe(LoadProformasAsync); };

        _cbEstado = AppTheme.CreateComboBox(94);
        _cbEstado.Items.AddRange(["Todos", "Activo", "Pendiente", "Completado", "Anulado"]);
        _cbEstado.SelectedIndex = 0;
        _cbEstado.SelectedIndexChanged += (_, _) => { if (!_suppressFilterEvents) RunSafe(LoadProformasAsync); };

        DateTime today = DateTime.Today;
        DateTime monthStart = new(today.Year, today.Month, 1);
        _chkFechas = new CheckBox { Text = "Fechas:", Checked = false, Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(6, 7, 2, 0) };
        _dtpDesde = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 96, Font = AppTheme.FontBody, Value = monthStart, Enabled = false };
        _dtpHasta = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 96, Font = AppTheme.FontBody, Value = today, Enabled = false };
        _chkFechas.CheckedChanged += (_, _) =>
        {
            _dtpDesde.Enabled = _chkFechas.Checked;
            _dtpHasta.Enabled = _chkFechas.Checked;
            if (!_suppressFilterEvents) RunSafe(LoadProformasAsync);
        };
        _dtpDesde.ValueChanged += (_, _) => { if (!_suppressFilterEvents && _chkFechas.Checked) RunSafe(LoadProformasAsync); };
        _dtpHasta.ValueChanged += (_, _) => { if (!_suppressFilterEvents && _chkFechas.Checked) RunSafe(LoadProformasAsync); };

        _chkSoloArchivo = new CheckBox { Text = "Con archivo", Checked = false, Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(6, 7, 6, 0) };
        _chkSoloArchivo.CheckedChanged += (_, _) => { if (!_suppressFilterEvents) RunSafe(LoadProformasAsync); };

        _txtFiltro = AppTheme.CreateTextBox(145, "Proforma, Solicitud, SAP...");
        _txtFiltro.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                RunSafe(LoadProformasAsync, _btnBuscar);
            }
        };

        _btnBuscar = AppTheme.CreateButton("Buscar", IconKind.Search, ButtonVariant.Primary, (_, _) => RunSafe(LoadProformasAsync, _btnBuscar), "Consultar proformas según filtros", ToolTipControl);
        _btnLimpiar = AppTheme.CreateButton("Limpiar", IconKind.Refresh, ButtonVariant.Secondary, (_, _) => ResetFilters(), "Restablecer filtros de búsqueda", ToolTipControl);

        fFilter.Controls.Add(new Label { Text = "Planta:", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(0, 7, 3, 0) });
        fFilter.Controls.Add(_cbPlanta);
        fFilter.Controls.Add(new Label { Text = "Estado:", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(6, 7, 3, 0) });
        fFilter.Controls.Add(_cbEstado);
        fFilter.Controls.Add(_chkFechas);
        fFilter.Controls.Add(_dtpDesde);
        fFilter.Controls.Add(_dtpHasta);
        fFilter.Controls.Add(_chkSoloArchivo);
        fFilter.Controls.Add(_txtFiltro);
        fFilter.Controls.AddRange([_btnBuscar, _btnLimpiar]);

        // 2. Barra resumen KPI
        Panel kpiCard = AppTheme.CreateCard();
        kpiCard.Dock = DockStyle.Fill;
        kpiCard.AutoSize = true;
        kpiCard.Margin = new Padding(0, 0, 0, 6);
        _lblKpiResumen = new Label
        {
            Text = "Proformas: 0 | Solicitudes: 0 | Líneas: 0 | Con Archivo: 0 | Monto CLP Activo: $ 0,000",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.SidebarDark,
            Dock = DockStyle.Top,
            AutoSize = true
        };
        kpiCard.Controls.Add(_lblKpiResumen);

        // 3. Split maestro-detalle
        SplitContainer split = new()
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 300,
            Panel1MinSize = 180,
            Panel2MinSize = 140
        };

        Panel masterCard = AppTheme.CreateCard("ANÁLISIS DE PROFORMAS POR SOLICITUD, FECHA Y PLANTA (Doble clic para abrir solicitud)");
        masterCard.Dock = DockStyle.Fill;
        _gridProformas = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_gridProformas, readOnly: true);
        _gridProformas.Columns.Add(new DataGridViewTextBoxColumn { Name = "Proforma", HeaderText = "N° Proforma", Width = 118 });
        _gridProformas.Columns.Add(new DataGridViewTextBoxColumn { Name = "IdPedido", HeaderText = "N° Solicitud", Width = 104 });
        _gridProformas.Columns.Add(new DataGridViewTextBoxColumn { Name = "Planta", HeaderText = "Pl.", Width = 44 });
        _gridProformas.Columns.Add(new DataGridViewTextBoxColumn { Name = "Fecha", HeaderText = "Fecha", Width = 92 });
        _gridProformas.Columns.Add(new DataGridViewTextBoxColumn { Name = "Estado", HeaderText = "Estado", Width = 84 });
        _gridProformas.Columns.Add(new DataGridViewTextBoxColumn { Name = "Proveedor", HeaderText = "Proveedor / Asunto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 135 });
        _gridProformas.Columns.Add(new DataGridViewTextBoxColumn { Name = "PedidoSap", HeaderText = "Pedido SAP", Width = 92 });
        _gridProformas.Columns.Add(new DataGridViewTextBoxColumn { Name = "Lineas", HeaderText = "Lín.", Width = 44, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });
        _gridProformas.Columns.Add(new DataGridViewTextBoxColumn { Name = "Moneda", HeaderText = "Mon.", Width = 50, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });
        _gridProformas.Columns.Add(new DataGridViewTextBoxColumn { Name = "MontoOrig", HeaderText = "Monto Orig.", Width = 96, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridProformas.Columns.Add(new DataGridViewTextBoxColumn { Name = "MontoClp", HeaderText = "Monto CLP", Width = 114, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridProformas.Columns.Add(new DataGridViewTextBoxColumn { Name = "Archivo", HeaderText = "Archivo Proforma", Width = 140 });
        _gridProformas.SelectionChanged += (_, _) => PopulateSelectedDetail();
        _gridProformas.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0) OpenSelectedInEditor();
        };
        masterCard.Controls.Add(_gridProformas);
        _gridProformas.BringToFront();

        Panel detailCard = AppTheme.CreateCard("ÍTEMS Y ARCHIVOS VINCULADOS A LA PROFORMA SELECCIONADA");
        detailCard.Dock = DockStyle.Fill;
        _gridDetalle = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_gridDetalle, readOnly: true);
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Pos", HeaderText = "N°", Width = 44 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "CodSap", HeaderText = "Cód. SAP", Width = 100 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "CodProv", HeaderText = "Cód. Prov.", Width = 102 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Desc", HeaderText = "Denominación Repuesto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 150 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Destino", HeaderText = "Destino", Width = 96 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Cant", HeaderText = "Cant.", Width = 64, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Valor", HeaderText = "Valor", Width = 88, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Total", HeaderText = "Total", Width = 96, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Moneda", HeaderText = "Mon.", Width = 50, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Recepcion", HeaderText = "Recepción", Width = 84 });
        _gridDetalle.Columns.Add(new DataGridViewTextBoxColumn { Name = "Ruta", HeaderText = "Ruta Archivo", Width = 155 });
        detailCard.Controls.Add(_gridDetalle);
        _gridDetalle.BringToFront();

        split.Panel1.Controls.Add(masterCard);
        split.Panel2.Controls.Add(detailCard);

        // 4. Barra de acciones inferior
        FlowLayoutPanel fBot = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 6, 0, 0) };
        _btnAbrirPedido = AppTheme.CreateButton("Abrir Solicitud", IconKind.Edit, ButtonVariant.Primary, (_, _) => OpenSelectedInEditor(), "Abrir la solicitud asociada en Solicitudes PE / TE", ToolTipControl);
        _btnAbrirArchivo = AppTheme.CreateButton("Abrir Archivo", IconKind.Link, ButtonVariant.Secondary, (_, _) => RunSafe(OpenSelectedProformaFileAsync, _btnAbrirArchivo), "Abrir el archivo adjunto o carpeta de la proforma", ToolTipControl);
        _btnPreviewInf = AppTheme.CreateButton("Prev. Informe", IconKind.Report, ButtonVariant.Secondary, (_, _) => PreviewProformasReport(directPrint: false), "Previsualizar informe consolidado de proformas", ToolTipControl);
        _btnPrintInf = AppTheme.CreateButton("Imprimir Informe", IconKind.Print, ButtonVariant.Secondary, (_, _) => PreviewProformasReport(directPrint: true), "Imprimir informe consolidado de proformas", ToolTipControl);
        _btnExcelInf = AppTheme.CreateButton("Exportar Excel", IconKind.Excel, ButtonVariant.Success, (_, _) => RunSafe(() => ExportProformasAsync(false), _btnExcelInf), "Exportar informe de proformas a Excel (.xlsx)", ToolTipControl);
        _btnPdfInf = AppTheme.CreateButton("Exportar PDF", IconKind.Pdf, ButtonVariant.Danger, (_, _) => RunSafe(() => ExportProformasAsync(true), _btnPdfInf), "Exportar informe de proformas a PDF", ToolTipControl);
        fBot.Controls.AddRange([_btnAbrirPedido, _btnAbrirArchivo, _btnPreviewInf, _btnPrintInf, _btnExcelInf, _btnPdfInf]);

        ContextMenuHelper.AttachGridMenu(
            _gridProformas,
            this,
            () => $"Proforma {SelectedProforma()?.Proforma ?? "—"} — {SelectedProforma()?.IdPedido ?? string.Empty}",
            () => $"{SelectedProforma()?.AsuntoProveedor ?? string.Empty} | {BuildFilterDescription()}",
            onRefresh: () => RunSafe(LoadProformasAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Previsualizar Solicitud Oficial...", IconKind.Order, () => RunSafe(() => PrintSelectedOrderAsync(directPrint: false)), () => SelectedProforma() is not null),
                new ContextMenuEntry("Imprimir Solicitud Oficial Directo...", IconKind.Print, () => RunSafe(() => PrintSelectedOrderAsync(directPrint: true)), () => SelectedProforma() is not null),
                new ContextMenuEntry("Previsualizar Informe de Proformas...", IconKind.Report, () => PreviewProformasReport(directPrint: false), () => _currentProformas.Count > 0, SeparatorBefore: true),
                new ContextMenuEntry("Imprimir Informe de Proformas Directo...", IconKind.Print, () => PreviewProformasReport(directPrint: true), () => _currentProformas.Count > 0),
                new ContextMenuEntry("Abrir Solicitud en PE/TE", IconKind.Edit, OpenSelectedInEditor, () => SelectedProforma() is not null, SeparatorBefore: true),
                new ContextMenuEntry("Ir a Recepción Bodega", IconKind.Package, OpenSelectedInReception, () => SelectedProforma() is not null && _session.HasPermission(PermisoSistema.GestionarRecepciones)),
                new ContextMenuEntry("Abrir Archivo Adjunto de Proforma", IconKind.Link, () => RunSafe(OpenSelectedProformaFileAsync), () => SelectedProforma()?.TieneArchivoAdjunto == true),
                new ContextMenuEntry("Exportar Informe Proformas Excel", IconKind.Excel, () => RunSafe(() => ExportProformasAsync(false), _btnExcelInf), () => _currentProformas.Count > 0, SeparatorBefore: true),
                new ContextMenuEntry("Exportar Informe Proformas PDF", IconKind.Pdf, () => RunSafe(() => ExportProformasAsync(true), _btnPdfInf), () => _currentProformas.Count > 0)
            ]);

        ContextMenuHelper.AttachGridMenu(
            _gridDetalle,
            this,
            () => $"Ítem Proforma {SelectedProforma()?.Proforma ?? "—"}",
            () => $"Solicitud {SelectedProforma()?.IdPedido ?? string.Empty} · {SelectedProforma()?.AsuntoProveedor ?? string.Empty}",
            crudAndExtraActions:
            [
                new ContextMenuEntry("Previsualizar Solicitud Oficial...", IconKind.Order, () => RunSafe(() => PrintSelectedOrderAsync(directPrint: false)), () => SelectedProforma() is not null),
                new ContextMenuEntry("Abrir Solicitud en PE/TE", IconKind.Edit, OpenSelectedInEditor, () => SelectedProforma() is not null),
                new ContextMenuEntry("Abrir Archivo Adjunto", IconKind.Link, () => RunSafe(OpenSelectedLineFileAsync), () => _gridDetalle.CurrentRow?.Tag is DetallePedido d && !string.IsNullOrWhiteSpace(d.PathProforma))
            ]);

        ContextMenuHelper.AttachContainerMenu(
            kpiCard,
            this,
            "Resumen de Análisis de Proformas",
            BuildFilterDescription,
            () =>
            [
                ("Filtros Aplicados", BuildFilterDescription()),
                ("Resumen KPI", _lblKpiResumen.Text)
            ],
            () => DirectPrintService.CreateInformeProformasPrintDocument(_currentProformas, BuildFilterDescription()),
            new ContextMenuEntry("Previsualizar Informe de Proformas...", IconKind.Report, () => PreviewProformasReport(directPrint: false), () => _currentProformas.Count > 0),
            new ContextMenuEntry("Exportar Informe Excel", IconKind.Excel, () => RunSafe(() => ExportProformasAsync(false), _btnExcelInf), () => _currentProformas.Count > 0),
            new ContextMenuEntry("Exportar Informe PDF", IconKind.Pdf, () => RunSafe(() => ExportProformasAsync(true), _btnPdfInf), () => _currentProformas.Count > 0));

        root.Controls.Add(fFilter, 0, 0);
        root.Controls.Add(kpiCard, 0, 1);
        root.Controls.Add(split, 0, 2);
        root.Controls.Add(fBot, 0, 3);
        Controls.Add(root);
    }

    public override async Task ActivateAsync()
    {
        RefreshPermissions();
        await LoadProformasAsync();
    }

    public override void RefreshPermissions()
    {
        bool hasSel = SelectedProforma() is not null;
        _btnAbrirPedido.Enabled = hasSel;
        _btnAbrirArchivo.Enabled = hasSel && SelectedProforma()!.TieneArchivoAdjunto;
        bool hasRows = _currentProformas.Count > 0;
        _btnPreviewInf.Enabled = hasRows;
        _btnPrintInf.Enabled = hasRows;
        _btnExcelInf.Enabled = hasRows;
        _btnPdfInf.Enabled = hasRows;
    }

    private void ResetFilters()
    {
        DateTime today = DateTime.Today;
        _suppressFilterEvents = true;
        try
        {
            _cbPlanta.SelectedIndex = 0;
            _cbEstado.SelectedIndex = 0;
            _chkFechas.Checked = false;
            _dtpDesde.Value = new DateTime(today.Year, today.Month, 1);
            _dtpHasta.Value = today;
            _chkSoloArchivo.Checked = false;
            _txtFiltro.Clear();
        }
        finally
        {
            _suppressFilterEvents = false;
        }

        RunSafe(LoadProformasAsync, _btnLimpiar);
    }

    private (PlantaCodigo? Planta, EstadoPedido? Estado, DateOnly? Desde, DateOnly? Hasta, string? Filtro, bool SoloConArchivo, string Descripcion) GetFilterParams()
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
        DateOnly? desde = _chkFechas.Checked ? DateOnly.FromDateTime(_dtpDesde.Value) : null;
        DateOnly? hasta = _chkFechas.Checked ? DateOnly.FromDateTime(_dtpHasta.Value) : null;
        string? filtro = string.IsNullOrWhiteSpace(_txtFiltro.Text) ? null : _txtFiltro.Text.Trim();
        bool soloArchivo = _chkSoloArchivo.Checked;
        string desc = BuildFilterDescription();
        return (planta, estado, desde, hasta, filtro, soloArchivo, desc);
    }

    private string BuildFilterDescription()
    {
        List<string> parts = [];
        parts.Add($"Planta: {_cbPlanta.SelectedItem}");
        parts.Add($"Estado: {_cbEstado.SelectedItem}");
        if (_chkFechas.Checked) parts.Add($"Del {_dtpDesde.Value:dd-MM-yyyy} al {_dtpHasta.Value:dd-MM-yyyy}");
        if (_chkSoloArchivo.Checked) parts.Add("Solo con archivo");
        if (!string.IsNullOrWhiteSpace(_txtFiltro.Text)) parts.Add($"Filtro: '{_txtFiltro.Text.Trim()}'");
        return string.Join(" · ", parts);
    }

    private async Task LoadProformasAsync()
    {
        var p = GetFilterParams();
        if (p.Desde.HasValue && p.Hasta.HasValue && p.Desde.Value > p.Hasta.Value)
        {
            MessageBox.Show(this, "La fecha inicial no puede ser posterior a la fecha final.", "Rango de Fechas Inválido", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _loadCts?.Cancel();
        _loadCts?.Dispose();
        CancellationTokenSource cts = new();
        _loadCts = cts;

        IReadOnlyList<ProformaAnalisisItem> items;
        try
        {
            items = await Task.Run(
                () => _app.GetProformasAnalisisAsync(p.Planta, p.Estado, p.Desde, p.Hasta, p.Filtro, p.SoloConArchivo, cts.Token),
                cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (cts.IsCancellationRequested || IsDisposed)
        {
            return;
        }

        _currentProformas = [.. items];
        CultureInfo esCl = CultureInfo.GetCultureInfo("es-CL");
        DataGridViewRow[] rows = new DataGridViewRow[_currentProformas.Count];
        for (int i = 0; i < _currentProformas.Count; i++)
        {
            ProformaAnalisisItem it = _currentProformas[i];
            rows[i] = AppTheme.CreateStyledRow(
                _gridProformas,
                it,
                it.Proforma,
                it.IdPedido,
                it.Planta.ToString(),
                it.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture),
                it.EstadoPedido.ToString(),
                it.AsuntoProveedor,
                it.NumeroPedidoSap,
                it.LineasAsociadas,
                it.MonedaPrincipal.ToString(),
                it.MontoProforma.ToString("N3", esCl),
                $"$ {it.MontoClpEstimado.ToString("N3", esCl)}",
                string.IsNullOrWhiteSpace(it.PathProforma) ? "Sin archivo" : it.PathProforma);
        }

        _suppressSelection = true;
        try
        {
            AppTheme.PopulateGridFast(_gridProformas, rows);
        }
        finally
        {
            _suppressSelection = false;
        }

        int uniquePedidos = _currentProformas.Select(x => x.IdPedido).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        int totalLineas = _currentProformas.Sum(x => x.LineasAsociadas);
        int conArchivo = _currentProformas.Count(x => x.TieneArchivoAdjunto);
        decimal montoClpActivo = _currentProformas.Where(x => x.EstadoPedido != EstadoPedido.Anulado).Sum(x => x.MontoClpEstimado);

        _lblKpiResumen.Text = $"Proformas: {_currentProformas.Count:N0} | Solicitudes: {uniquePedidos:N0} | Líneas: {totalLineas:N0} | Con Archivo: {conArchivo:N0} | Monto CLP Activo: $ {montoClpActivo.ToString("N3", esCl)}";
        PopulateSelectedDetail();
        RefreshPermissions();
        SetStatus($"Análisis de Proformas: {_currentProformas.Count:N0} proformas encontradas.");
    }

    private ProformaAnalisisItem? SelectedProforma() =>
        _gridProformas.SelectedRows.Count > 0 ? _gridProformas.SelectedRows[0].Tag as ProformaAnalisisItem : null;

    private void PopulateSelectedDetail()
    {
        if (_suppressSelection) return;
        ProformaAnalisisItem? sel = SelectedProforma();
        if (sel is null)
        {
            _gridDetalle.Rows.Clear();
            RefreshPermissions();
            return;
        }

        CultureInfo esCl = CultureInfo.GetCultureInfo("es-CL");
        DataGridViewRow[] rows = new DataGridViewRow[sel.Lineas.Count];
        for (int i = 0; i < sel.Lineas.Count; i++)
        {
            DetallePedido d = sel.Lineas[i];
            rows[i] = AppTheme.CreateStyledRow(
                _gridDetalle,
                d,
                d.Posicion,
                d.CodSap,
                d.CodProveedor,
                d.Descripcion,
                d.Destino,
                d.Cantidad == decimal.Truncate(d.Cantidad) ? d.Cantidad.ToString("N0", esCl) : d.Cantidad.ToString("N3", esCl),
                d.CostoUnitario.ToString("N3", esCl),
                d.TotalLinea.ToString("N3", esCl),
                d.Moneda.ToString(),
                d.EstadoRecepcion.ToString(),
                d.PathProforma);
        }

        AppTheme.PopulateGridFast(_gridDetalle, rows);
        RefreshPermissions();
    }

    private void OpenSelectedInEditor()
    {
        ProformaAnalisisItem? sel = SelectedProforma();
        if (sel is not null)
        {
            _nav.OpenOrderInEditor(sel.IdPedido);
        }
    }

    private void OpenSelectedInReception()
    {
        ProformaAnalisisItem? sel = SelectedProforma();
        if (sel is not null)
        {
            _nav.OpenReceptionForOrder(sel.IdPedido);
        }
    }

    private Task OpenSelectedProformaFileAsync() => OpenFilePathSafeAsync(SelectedProforma()?.PathProforma);

    private Task OpenSelectedLineFileAsync()
    {
        string? path = (_gridDetalle.CurrentRow?.Tag as DetallePedido)?.PathProforma;
        return OpenFilePathSafeAsync(path);
    }

    private async Task OpenFilePathSafeAsync(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            MessageBox.Show(this, "La proforma seleccionada no tiene ruta de archivo asociada.", "Archivo No Asociado", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Evita bloquear el hilo UI si la ruta apunta a una unidad de red o servidor desconectado
        bool exists = await Task.Run(() => File.Exists(path) || Directory.Exists(path));
        if (!exists)
        {
            MessageBox.Show(this, $"No se encontró el archivo o carpeta en la ruta:\n{path}", "Ruta No Disponible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private async Task PrintSelectedOrderAsync(bool directPrint)
    {
        ProformaAnalisisItem? sel = SelectedProforma();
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

    private void PreviewProformasReport(bool directPrint)
    {
        if (_currentProformas.Count == 0)
        {
            MessageBox.Show(this, "No hay proformas en el filtro actual para previsualizar.", "Informe de Proformas", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string desc = BuildFilterDescription();
        if (directPrint)
        {
            DirectPrintService.PrintInformeProformasDirect(this, _currentProformas, desc);
        }
        else
        {
            DirectPrintService.ShowPrintPreviewInformeProformas(this, _currentProformas, desc);
        }
    }

    private async Task ExportProformasAsync(bool asPdf)
    {
        var p = GetFilterParams();
        await RunExportDialogAsync(
            asPdf ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx",
            asPdf ? "pdf" : "xlsx",
            $"Analisis_Proformas_{DateTime.Today:yyyyMMdd}",
            _settings,
            _settingsStore,
            filePath => Task.Run(() => _app.ExportInformeProformasAsync(filePath, p.Planta, p.Estado, p.Desde, p.Hasta, p.Filtro, p.SoloConArchivo, p.Descripcion, asPdf)));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _loadCts?.Cancel();
            _loadCts?.Dispose();
            _loadCts = null;
        }

        base.Dispose(disposing);
    }
}
