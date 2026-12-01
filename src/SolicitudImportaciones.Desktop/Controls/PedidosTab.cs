using System.Globalization;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Forms;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Printing;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;
using SolicitudImportaciones.Domain.ValueObjects;

namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Módulo 3: Generación, modificación y anulación de Solicitudes de Importación (Planta PE / TE).</summary>
public sealed class PedidosTab : TabControlBase
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;

    private readonly RadioButton _rbNuevo;
    private readonly RadioButton _rbEditar;
    private readonly ComboBox _cbPlanta;
    private readonly ComboBox _cbPedidosExistentes;
    private readonly TextBox _txtIdPedido;
    private readonly DateTimePicker _dtpFecha;
    private readonly ComboBox _cbTramite;
    private readonly ComboBox _cbMoneda;
    private readonly TextBox _txtProveedor;
    private readonly TextBox _txtPedidoSap;

    private readonly DoubleBufferedDataGridView _grid;

    private readonly TextBox _txtDescA1;
    private readonly TextBox _txtValA1;
    private readonly TextBox _txtDescA2;
    private readonly TextBox _txtValA2;
    private readonly TextBox _txtDescA3;
    private readonly TextBox _txtValA3;
    private readonly TextBox _txtDescA4;
    private readonly TextBox _txtValA4;
    private readonly TextBox _txtTasaDkk;
    private readonly TextBox _txtTasaEur;
    private readonly TextBox _txtTasaClp;
    private readonly Label _lblSubtotalDet;
    private readonly Label _lblTotalOrigen;
    private readonly Label _lblTotalPesos;

    private readonly Button _btnAgregarCat;
    private readonly Button _btnNuevoItem;
    private readonly Button _btnAsignarDestino;
    private readonly Button _btnAsignarCosto;
    private readonly Button _btnAdjuntarProforma;
    private readonly Button _btnQuitarLinea;
    private readonly Button _btnGuardar;
    private readonly Button _btnImprimir;
    private readonly Button _btnExcel;
    private readonly Button _btnPdf;
    private readonly Button _btnAnular;
    private readonly Button _btnEliminar;

    private List<DetallePedido> _lines = [];
    private bool _suppressEvents;

    public PedidosTab(ImportacionesAppService app, AuthSessionService session)
    {
        _app = app;
        _session = session;

        TableLayoutPanel root = new() { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // 1. Cabecera
        Panel hdrCard = AppTheme.CreateCard("CABECERA DE SOLICITUD DE IMPORTACIÓN (PLANTA PE / TE)");
        hdrCard.Dock = DockStyle.Fill;
        hdrCard.AutoSize = true;
        hdrCard.Margin = new Padding(0, 0, 0, 6);

        TableLayoutPanel hdr = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 8, RowCount = 3 };
        hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
        hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));
        hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
        hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
        hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
        hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));

        FlowLayoutPanel modePanel = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        _rbNuevo = new RadioButton { Text = "Nuevo", Checked = true, Font = AppTheme.FontSmallBold, AutoSize = true };
        _rbEditar = new RadioButton { Text = "Modificar Exist.", Font = AppTheme.FontSmallBold, AutoSize = true };
        _rbNuevo.CheckedChanged += (_, _) => { if (!_suppressEvents && _rbNuevo.Checked) RunSafe(SwitchToNewModeAsync); };
        _rbEditar.CheckedChanged += (_, _) => { if (!_suppressEvents && _rbEditar.Checked) RunSafe(SwitchToEditModeAsync); };
        modePanel.Controls.AddRange([_rbNuevo, _rbEditar]);

        _cbPlanta = AppTheme.CreateComboBox(100); _cbPlanta.Dock = DockStyle.Fill;
        _cbPlanta.DataSource = Enum.GetValues<PlantaCodigo>();
        _cbPlanta.SelectedIndexChanged += (_, _) => { if (!_suppressEvents) RunSafe(OnPlantaChangedAsync); };

        _cbPedidosExistentes = AppTheme.CreateComboBox(150); _cbPedidosExistentes.Dock = DockStyle.Fill; _cbPedidosExistentes.Enabled = false;
        _cbPedidosExistentes.SelectedIndexChanged += (_, _) => { if (!_suppressEvents && _rbEditar.Checked) RunSafe(LoadSelectedPedidoAsync); };

        _txtIdPedido = AppTheme.CreateTextBox(120); _txtIdPedido.ReadOnly = true; _txtIdPedido.Dock = DockStyle.Fill; _txtIdPedido.Font = AppTheme.FontBodyBold;
        _dtpFecha = new DateTimePicker { Format = DateTimePickerFormat.Short, Font = AppTheme.FontBody, Dock = DockStyle.Fill };

        _cbTramite = AppTheme.CreateComboBox(180); _cbTramite.Dock = DockStyle.Fill;
        _cbTramite.DataSource = Enum.GetValues<TipoTramite>();

        _cbMoneda = AppTheme.CreateComboBox(100); _cbMoneda.Dock = DockStyle.Fill;
        _cbMoneda.DataSource = Enum.GetValues<MonedaCodigo>();
        _cbMoneda.SelectedIndexChanged += (_, _) => { if (!_suppressEvents) ApplyMonedaToLines(); };

        _txtProveedor = AppTheme.CreateTextBox(220, "Ej: IMA / LEMO / ACMA"); _txtProveedor.Dock = DockStyle.Fill;
        _txtPedidoSap = AppTheme.CreateTextBox(140, "N° Pedido SAP (opcional)"); _txtPedidoSap.Dock = DockStyle.Fill;

        hdr.Controls.Add(new Label { Text = "Operación :", Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill }, 0, 0);
        hdr.Controls.Add(modePanel, 1, 0);
        hdr.Controls.Add(new Label { Text = "Planta (*) :", Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill }, 2, 0);
        hdr.Controls.Add(_cbPlanta, 3, 0);
        hdr.Controls.Add(new Label { Text = "Buscar :", Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill }, 4, 0);
        hdr.Controls.Add(_cbPedidosExistentes, 5, 0);
        hdr.Controls.Add(new Label { Text = "N° Pedido :", Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill }, 6, 0);
        hdr.Controls.Add(_txtIdPedido, 7, 0);

        hdr.Controls.Add(new Label { Text = "Fecha (*) :", Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill }, 0, 1);
        hdr.Controls.Add(_dtpFecha, 1, 1);
        hdr.Controls.Add(new Label { Text = "Trámite (*) :", Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill }, 2, 1);
        hdr.Controls.Add(_cbTramite, 3, 1);
        hdr.Controls.Add(new Label { Text = "Moneda (*) :", Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill }, 4, 1);
        hdr.Controls.Add(_cbMoneda, 5, 1);
        hdr.Controls.Add(new Label { Text = "Pedido SAP :", Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill }, 6, 1);
        hdr.Controls.Add(_txtPedidoSap, 7, 1);

        hdr.Controls.Add(new Label { Text = "Proveedor (*) :", Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill }, 0, 2);
        hdr.SetColumnSpan(_txtProveedor, 7);
        hdr.Controls.Add(_txtProveedor, 1, 2);

        hdrCard.Controls.Add(hdr);
        hdr.BringToFront();

        // 2. Herramientas de líneas
        Panel toolsCard = AppTheme.CreateCard();
        toolsCard.Dock = DockStyle.Fill;
        toolsCard.AutoSize = true;
        toolsCard.Margin = new Padding(0, 0, 0, 6);
        FlowLayoutPanel fTools = new() { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        _btnAgregarCat = AppTheme.CreateButton("Agregar Ítem", IconKind.Search, ButtonVariant.Primary, (_, _) => AddFromPicker(), "Agregar repuestos desde catálogo ITEM", ToolTipControl, height: 30);
        _btnNuevoItem = AppTheme.CreateButton("Nuevo Ítem", IconKind.Plus, ButtonVariant.Success, (_, _) => AddNewManualItem(), "Crear nuevo repuesto y añadir", ToolTipControl, height: 30);
        _btnAsignarDestino = AppTheme.CreateButton("Destino", IconKind.Tag, ButtonVariant.Secondary, (_, _) => RunSafe(AssignDestinoModalAsync), "Seleccionar o asignar destino de máquina", ToolTipControl, height: 30);
        _btnAsignarCosto = AppTheme.CreateButton("Costo / Histórico", IconKind.Dollar, ButtonVariant.Secondary, (_, _) => RunSafe(AssignCostoModalAsync), "Elegir costo histórico o ingresar precio", ToolTipControl, height: 30);
        _btnAdjuntarProforma = AppTheme.CreateButton("Adjuntar Proforma", IconKind.Link, ButtonVariant.Secondary, (_, _) => AttachProformaFile(), "Adjuntar documento proforma (propaga a líneas de igual proforma)", ToolTipControl, height: 30);
        _btnQuitarLinea = AppTheme.CreateButton("Quitar Línea", IconKind.Trash, ButtonVariant.Danger, (_, _) => RemoveSelectedLines(), "Eliminar líneas seleccionadas", ToolTipControl, height: 30);
        fTools.Controls.AddRange([_btnAgregarCat, _btnNuevoItem, _btnAsignarDestino, _btnAsignarCosto, _btnAdjuntarProforma, _btnQuitarLinea]);
        toolsCard.Controls.Add(fTools);

        // 3. Split proporcional fijo entre Grilla de Líneas y Panel de Totales/FX
        TableLayoutPanel split = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Panel gridCard = AppTheme.CreateCard("DETALLE DE SOLICITUD (Edite Destino, Proforma, Cantidad o Valor directo en la grilla)");
        gridCard.Dock = DockStyle.Fill;
        _grid = new DoubleBufferedDataGridView { Dock = DockStyle.Fill };
        AppTheme.StyleGrid(_grid, readOnly: false);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Posicion", HeaderText = "N°", Width = 40, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CodSap", HeaderText = "Cod. SAP", Width = 96, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CodProveedor", HeaderText = "Cod. Prov.", Width = 98, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Destino", HeaderText = "Destino", Width = 115, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Proforma", HeaderText = "Proforma", Width = 90, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Descripcion", HeaderText = "Denominación", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 170, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Cantidad", HeaderText = "Cant.", Width = 64, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CostoUnitario", HeaderText = "Valor", Width = 84, ReadOnly = false, DefaultCellStyle = new DataGridViewCellStyle { Format = "N4", Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TotalLinea", HeaderText = "Total", Width = 86, ReadOnly = true, DefaultCellStyle = new DataGridViewCellStyle { Format = "N2", Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Moneda", HeaderText = "Mon.", Width = 62, ReadOnly = true });
        _grid.CellEndEdit += (_, e) =>
        {
            PropagateSameProformaPath(e.RowIndex);
            RecalculateTotals();
            _grid.Refresh();
        };
        gridCard.Controls.Add(_grid);
        _grid.BringToFront();

        Panel totCard = AppTheme.CreateCard("COSTOS ADICIONALES Y CONVERSIÓN CLP");
        totCard.Dock = DockStyle.Fill;
        totCard.AutoScroll = true;

        TableLayoutPanel tot = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        tot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        tot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));

        _lblSubtotalDet = new Label { Text = "0.00", Font = AppTheme.FontBodyBold, ForeColor = AppTheme.SidebarDark, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill };
        tot.Controls.Add(new Label { Text = "Sub-Total Detalle :", Font = AppTheme.FontSmallBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        tot.Controls.Add(_lblSubtotalDet, 1, 0);

        (_txtDescA1, _txtValA1) = AddExtraCostRow(tot, 1, "Anexo 1 (Flete)");
        (_txtDescA2, _txtValA2) = AddExtraCostRow(tot, 2, "Anexo 2 (Empaque)");
        (_txtDescA3, _txtValA3) = AddExtraCostRow(tot, 3, "Anexo 3 (Seguro)");
        (_txtDescA4, _txtValA4) = AddExtraCostRow(tot, 4, "Anexo 4 (Otros)");

        _lblTotalOrigen = new Label { Text = "0.00", Font = AppTheme.FontSection, ForeColor = AppTheme.AccentBlue, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill };
        tot.Controls.Add(new Label { Text = "Sub-Total Moneda :", Font = AppTheme.FontSmallBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 5);
        tot.Controls.Add(_lblTotalOrigen, 1, 5);

        _txtTasaDkk = AddRateRow(tot, 6, "(LIBRA o DKK) a USD :");
        _txtTasaEur = AddRateRow(tot, 7, "USD a EURO :");
        _txtTasaClp = AddRateRow(tot, 8, "Tasa a CLP ($) :");

        _lblTotalPesos = new Label { Text = "$ 0", Font = new Font("Segoe UI", 12F, FontStyle.Bold), ForeColor = AppTheme.AccentEmerald, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill };
        tot.Controls.Add(new Label { Text = "TOTAL EN PESOS :", Font = AppTheme.FontBodyBold, ForeColor = AppTheme.SidebarDark, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 9);
        tot.Controls.Add(_lblTotalPesos, 1, 9);

        totCard.Controls.Add(tot);
        tot.BringToFront();

        gridCard.Margin = new Padding(0, 0, 8, 0);
        split.Controls.Add(gridCard, 0, 0);
        split.Controls.Add(totCard, 1, 0);

        // 4. Barra inferior acciones
        Panel bottomCard = AppTheme.CreateCard();
        bottomCard.Dock = DockStyle.Fill;
        bottomCard.AutoSize = true;
        bottomCard.Margin = new Padding(0, 6, 0, 0);

        FlowLayoutPanel fBot = new() { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        _btnGuardar = AppTheme.CreateButton("Guardar Solicitud", IconKind.Save, ButtonVariant.Success, (_, _) => RunSafe(SavePedidoAsync), "Guardar pedido en SQLite WAL v3", ToolTipControl);
        _btnImprimir = AppTheme.CreateButton("Imprimir", IconKind.Print, ButtonVariant.Secondary, (_, _) => RunSafe(PrintPedidoAsync), "Vista previa e impresión directa del documento", ToolTipControl);
        _btnExcel = AppTheme.CreateButton("Exportar Excel", IconKind.Excel, ButtonVariant.Primary, (_, _) => RunSafe(() => ExportPedidoAsync(false)), "Generar planilla oficial Planta PE/TE (.xlsx)", ToolTipControl);
        _btnPdf = AppTheme.CreateButton("Exportar PDF", IconKind.Pdf, ButtonVariant.Danger, (_, _) => RunSafe(() => ExportPedidoAsync(true)), "Generar comprobante PDF corporativo", ToolTipControl);
        _btnAnular = AppTheme.CreateButton("Anular Pedido", IconKind.Ban, ButtonVariant.Warning, (_, _) => RunSafe(AnularPedidoAsync), "Anular solicitud manteniendo historial", ToolTipControl);
        _btnEliminar = AppTheme.CreateButton("Eliminar Pedido", IconKind.Trash, ButtonVariant.Danger, (_, _) => RunSafe(DeletePedidoAsync), "Eliminar solicitud sin recepciones en bodega", ToolTipControl);
        fBot.Controls.AddRange([_btnGuardar, _btnImprimir, _btnExcel, _btnPdf, _btnAnular, _btnEliminar]);
        bottomCard.Controls.Add(fBot);

        ContextMenuHelper.AttachGridMenu(
            _grid,
            this,
            () => $"Solicitud {_txtIdPedido.Text.Trim()} ({_cbPlanta.SelectedItem})",
            () => $"Proveedor: {_txtProveedor.Text.Trim()} | Moneda: {_cbMoneda.SelectedItem} | Total: {_lblTotalPesos.Text}",
            onRefresh: () => { if (_rbEditar.Checked) RunSafe(LoadSelectedPedidoAsync); },
            crudAndExtraActions:
            [
                new ContextMenuEntry("Previsualizar Solicitud Oficial...", IconKind.Report, () => RunSafe(() => PrintPedidoAsync(directPrint: false))),
                new ContextMenuEntry("Imprimir Solicitud Oficial Directo...", IconKind.Print, () => RunSafe(() => PrintPedidoAsync(directPrint: true))),
                new ContextMenuEntry("Agregar Ítem del Catálogo...", IconKind.Search, AddFromPicker, () => CanWriteCurrentOrder(), SeparatorBefore: true),
                new ContextMenuEntry("Nuevo Ítem Maestro...", IconKind.Plus, AddNewManualItem, () => CanWriteCurrentOrder()),
                new ContextMenuEntry("Asignar Destino a Línea...", IconKind.Tag, () => RunSafe(AssignDestinoModalAsync), () => CanWriteCurrentOrder() && _grid.CurrentRow?.DataBoundItem is DetallePedido),
                new ContextMenuEntry("Asignar Costo / Histórico...", IconKind.Dollar, () => RunSafe(AssignCostoModalAsync), () => CanWriteCurrentOrder() && _grid.CurrentRow?.DataBoundItem is DetallePedido),
                new ContextMenuEntry("Adjuntar Proforma...", IconKind.Link, AttachProformaFile, () => CanWriteCurrentOrder() && _grid.CurrentRow?.DataBoundItem is DetallePedido),
                new ContextMenuEntry("Quitar Línea(s) Seleccionada(s)", IconKind.Trash, RemoveSelectedLines, () => CanWriteCurrentOrder() && _grid.SelectedRows.Count > 0),
                new ContextMenuEntry("Guardar Solicitud", IconKind.Save, () => RunSafe(SavePedidoAsync), () => CanWriteCurrentOrder(), SeparatorBefore: true),
                new ContextMenuEntry("Nueva Solicitud PE/TE", IconKind.Plus, () => { _rbNuevo.Checked = true; RunSafe(SwitchToNewModeAsync); }, () => _session.HasPermission(PermisoSistema.CrearPedidos)),
                new ContextMenuEntry("Exportar Excel Oficial", IconKind.Excel, () => RunSafe(() => ExportPedidoAsync(false))),
                new ContextMenuEntry("Exportar PDF Corporativo", IconKind.Pdf, () => RunSafe(() => ExportPedidoAsync(true))),
                new ContextMenuEntry("Anular Solicitud", IconKind.Ban, () => RunSafe(AnularPedidoAsync), () => _rbEditar.Checked && _session.HasPermission(PermisoSistema.AnularEliminarPedidos), SeparatorBefore: true),
                new ContextMenuEntry("Eliminar Solicitud", IconKind.Trash, () => RunSafe(DeletePedidoAsync), () => _rbEditar.Checked && _session.HasPermission(PermisoSistema.AnularEliminarPedidos))
            ]);

        ContextMenuEntry[] headerOrderActions =
        [
            new ContextMenuEntry("Nueva Solicitud PE/TE", IconKind.Plus, () => { _rbNuevo.Checked = true; RunSafe(SwitchToNewModeAsync); }, () => _session.HasPermission(PermisoSistema.CrearPedidos)),
            new ContextMenuEntry("Guardar Solicitud", IconKind.Save, () => RunSafe(SavePedidoAsync), () => CanWriteCurrentOrder()),
            new ContextMenuEntry("Previsualizar Solicitud Oficial...", IconKind.Report, () => RunSafe(() => PrintPedidoAsync(directPrint: false))),
            new ContextMenuEntry("Imprimir Solicitud Oficial Directo...", IconKind.Print, () => RunSafe(() => PrintPedidoAsync(directPrint: true))),
            new ContextMenuEntry("Exportar Excel Oficial", IconKind.Excel, () => RunSafe(() => ExportPedidoAsync(false))),
            new ContextMenuEntry("Exportar PDF Corporativo", IconKind.Pdf, () => RunSafe(() => ExportPedidoAsync(true))),
            new ContextMenuEntry("Anular / Eliminar Solicitud", IconKind.Trash, () => RunSafe(AnularPedidoAsync), () => _rbEditar.Checked && _session.HasPermission(PermisoSistema.AnularEliminarPedidos), SeparatorBefore: true)
        ];
        ContextMenuHelper.AttachContainerMenu(hdrCard, this, "Solicitud de Importación PE / TE", () => $"N° {_txtIdPedido.Text.Trim()} · {_txtProveedor.Text.Trim()}", BuildCurrentOrderSummaryFields, null, headerOrderActions);
        ContextMenuHelper.AttachContainerMenu(totCard, this, "Resumen Financiero Solicitud PE / TE", () => $"N° {_txtIdPedido.Text.Trim()} · {_lblTotalPesos.Text}", BuildCurrentOrderSummaryFields, null, headerOrderActions);

        root.Controls.Add(hdrCard, 0, 0);
        root.Controls.Add(toolsCard, 0, 1);
        root.Controls.Add(split, 0, 2);
        root.Controls.Add(bottomCard, 0, 3);
        Controls.Add(root);
    }

    private (TextBox Desc, TextBox Val) AddExtraCostRow(TableLayoutPanel tbl, int row, string placeholder)
    {
        TextBox desc = AppTheme.CreateTextBox(120, placeholder);
        desc.Dock = DockStyle.Fill;
        TextBox val = AppTheme.CreateTextBox(80, "0");
        val.Dock = DockStyle.Fill;
        val.TextAlign = HorizontalAlignment.Right;
        val.TextChanged += (_, _) => RecalculateTotals();
        tbl.Controls.Add(desc, 0, row);
        tbl.Controls.Add(val, 1, row);
        return (desc, val);
    }

    private TextBox AddRateRow(TableLayoutPanel tbl, int row, string label)
    {
        TextBox rate = AppTheme.CreateTextBox(80, "0");
        rate.Dock = DockStyle.Fill;
        rate.TextAlign = HorizontalAlignment.Right;
        rate.TextChanged += (_, _) => RecalculateTotals();
        tbl.Controls.Add(new Label { Text = label, Font = AppTheme.FontSmallBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
        tbl.Controls.Add(rate, 1, row);
        return rate;
    }

    public override void RefreshPermissions()
    {
        bool canCreate = _session.HasPermission(PermisoSistema.CrearPedidos);
        _rbNuevo.Enabled = canCreate;
        if (!canCreate && _rbNuevo.Checked)
        {
            _suppressEvents = true;
            _rbEditar.Checked = true;
            _cbPedidosExistentes.Enabled = true;
            _suppressEvents = false;
        }

        bool canWrite = _rbNuevo.Checked
            ? canCreate
            : _session.HasPermission(PermisoSistema.ModificarPedidos);
        bool canAnular = _session.HasPermission(PermisoSistema.AnularEliminarPedidos);

        _btnAgregarCat.Enabled = canWrite;
        _btnNuevoItem.Enabled = canWrite;
        _btnAsignarDestino.Enabled = canWrite;
        _btnAsignarCosto.Enabled = canWrite;
        _btnAdjuntarProforma.Enabled = canWrite;
        _btnQuitarLinea.Enabled = canWrite;
        _btnGuardar.Enabled = canWrite;
        _btnAnular.Enabled = _rbEditar.Checked && canAnular;
        _btnEliminar.Enabled = _rbEditar.Checked && canAnular;
    }

    public override async Task ActivateAsync()
    {
        RefreshPermissions();
        if (_rbNuevo.Checked && _session.HasPermission(PermisoSistema.CrearPedidos))
        {
            if (string.IsNullOrWhiteSpace(_txtIdPedido.Text))
            {
                await SwitchToNewModeAsync();
            }
        }
        else
        {
            await SwitchToEditModeAsync();
        }
    }

    public void AppendItems(IReadOnlyList<ItemConsultaStock> items, bool switchToNew, string? proveedor)
    {
        if (switchToNew)
        {
            _suppressEvents = true;
            _rbNuevo.Checked = true;
            _cbPedidosExistentes.Enabled = false;
            _suppressEvents = false;
            RunSafe(SwitchToNewModeAsync);
        }
        else
        {
            _suppressEvents = true;
            _rbEditar.Checked = true;
            _cbPedidosExistentes.Enabled = true;
            _suppressEvents = false;
        }

        if (!string.IsNullOrWhiteSpace(proveedor))
        {
            _txtProveedor.Text = proveedor;
        }

        MonedaCodigo mon = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;
        foreach (ItemConsultaStock s in items)
        {
            _lines.Add(new DetallePedido
            {
                IdItem = s.IdItem,
                Posicion = _lines.Count + 1,
                CodSap = s.CodSap,
                CodProveedor = s.CodProveedor,
                Descripcion = s.Descripcion,
                Cantidad = s.CantidadSolicitar > 0m ? s.CantidadSolicitar : 1m,
                Moneda = mon
            });
        }

        RebindLines();
        RefreshPermissions();
    }

    public async Task OpenExistingOrderAsync(string idPedido)
    {
        PedidoImportacion? ped = await _app.GetPedidoCompletoAsync(idPedido);
        if (ped is null) return;

        _suppressEvents = true;
        try
        {
            _rbEditar.Checked = true;
            _cbPlanta.SelectedItem = ped.Planta;
            _cbPedidosExistentes.Enabled = true;
        }
        finally
        {
            _suppressEvents = false;
        }

        await RefreshExistingOrdersComboAsync();
        _suppressEvents = true;
        try
        {
            _cbPedidosExistentes.SelectedValue = ped.IdPedido;
        }
        finally
        {
            _suppressEvents = false;
        }

        await LoadSelectedPedidoAsync();
        RefreshPermissions();
        SetStatus($"Solicitud {ped.IdPedido} cargada en Editor PE/TE.");
    }

    private async Task SwitchToNewModeAsync()
    {
        if (!_session.HasPermission(PermisoSistema.CrearPedidos))
        {
            await SwitchToEditModeAsync();
            return;
        }

        _cbPedidosExistentes.Enabled = false;
        PlantaCodigo planta = _cbPlanta.SelectedItem is PlantaCodigo p ? p : PlantaCodigo.PE;
        _txtIdPedido.Text = await _app.GetNextPedidoIdAsync(planta);
        _dtpFecha.Value = DateTime.Today;
        _txtProveedor.Clear();
        _txtPedidoSap.Clear();
        _txtDescA1.Clear(); _txtValA1.Text = "0";
        _txtDescA2.Clear(); _txtValA2.Text = "0";
        _txtDescA3.Clear(); _txtValA3.Text = "0";
        _txtDescA4.Clear(); _txtValA4.Text = "0";
        _txtTasaDkk.Text = "0"; _txtTasaEur.Text = "0"; _txtTasaClp.Text = "0";
        _lines = [];
        RebindLines();
        RefreshPermissions();
    }

    private async Task SwitchToEditModeAsync()
    {
        _cbPedidosExistentes.Enabled = true;
        await RefreshExistingOrdersComboAsync();
        await LoadSelectedPedidoAsync();
        RefreshPermissions();
    }

    private async Task OnPlantaChangedAsync()
    {
        if (_rbNuevo.Checked)
        {
            PlantaCodigo planta = _cbPlanta.SelectedItem is PlantaCodigo p ? p : PlantaCodigo.PE;
            _txtIdPedido.Text = await _app.GetNextPedidoIdAsync(planta);
        }
        else
        {
            await RefreshExistingOrdersComboAsync();
            await LoadSelectedPedidoAsync();
        }
    }

    private async Task RefreshExistingOrdersComboAsync()
    {
        _suppressEvents = true;
        try
        {
            PlantaCodigo planta = _cbPlanta.SelectedItem is PlantaCodigo p ? p : PlantaCodigo.PE;
            IReadOnlyList<PedidoImportacion> pedidos = await _app.GetPedidosAsync(planta, incluirAnulados: false);
            var list = pedidos.Select(p => new { p.IdPedido, Display = $"{p.IdPedido} — {p.AsuntoProveedor} ({p.FechaPedido:dd-MM-yyyy})" }).ToList();
            _cbPedidosExistentes.DataSource = list;
            _cbPedidosExistentes.DisplayMember = "Display";
            _cbPedidosExistentes.ValueMember = "IdPedido";
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    private async Task LoadSelectedPedidoAsync()
    {
        if (_cbPedidosExistentes.SelectedValue is not string id || string.IsNullOrWhiteSpace(id)) return;
        PedidoImportacion? ped = await _app.GetPedidoCompletoAsync(id);
        if (ped is null) return;

        _suppressEvents = true;
        try
        {
            _txtIdPedido.Text = ped.IdPedido;
            _dtpFecha.Value = ped.FechaPedido.ToDateTime(TimeOnly.MinValue);
            _cbTramite.SelectedItem = ped.Tramite;
            _cbMoneda.SelectedItem = ped.MonedaPrincipal;
            _txtProveedor.Text = ped.AsuntoProveedor;
            _txtPedidoSap.Text = ped.NumeroPedidoSap;

            _txtDescA1.Text = ped.DescCostoA1; _txtValA1.Text = ped.ValorCostoA1.ToString("0.##", CultureInfo.InvariantCulture);
            _txtDescA2.Text = ped.DescCostoA2; _txtValA2.Text = ped.ValorCostoA2.ToString("0.##", CultureInfo.InvariantCulture);
            _txtDescA3.Text = ped.DescCostoA3; _txtValA3.Text = ped.ValorCostoA3.ToString("0.##", CultureInfo.InvariantCulture);
            _txtDescA4.Text = ped.DescCostoA4; _txtValA4.Text = ped.ValorCostoA4.ToString("0.##", CultureInfo.InvariantCulture);

            _txtTasaDkk.Text = ped.TasaDkkLibraUsd.ToString("0.####", CultureInfo.InvariantCulture);
            _txtTasaEur.Text = ped.TasaUsdEuro.ToString("0.####", CultureInfo.InvariantCulture);
            _txtTasaClp.Text = ped.TasaClp.ToString("0.##", CultureInfo.InvariantCulture);

            _lines = [.. ped.Detalles];
        }
        finally
        {
            _suppressEvents = false;
        }

        RebindLines();
    }

    private void ApplyMonedaToLines()
    {
        MonedaCodigo mon = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;
        foreach (DetallePedido d in _lines)
        {
            d.Moneda = mon;
        }

        _grid.Refresh();
    }

    private void AddFromPicker()
    {
        using ItemPickerDialog dlg = new(_app);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        MonedaCodigo mon = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;
        foreach (RepuestoItem it in dlg.SelectedItems)
        {
            _lines.Add(new DetallePedido
            {
                IdItem = it.IdItem,
                Posicion = _lines.Count + 1,
                CodSap = it.CodSap,
                CodProveedor = it.CodProveedor,
                Descripcion = it.Descripcion,
                Cantidad = 1m,
                Moneda = mon
            });
        }

        RebindLines();
    }

    private void AddNewManualItem()
    {
        using ItemEditorDialog dlg = new(_app);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        RepuestoItem it = dlg.ResultItem;
        MonedaCodigo mon = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;
        _lines.Add(new DetallePedido
        {
            IdItem = it.IdItem,
            Posicion = _lines.Count + 1,
            CodSap = it.CodSap,
            CodProveedor = it.CodProveedor,
            Descripcion = it.Descripcion,
            Cantidad = 1m,
            Moneda = mon
        });
        RebindLines();
    }

    private Task AssignDestinoModalAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DetallePedido det) return Task.CompletedTask;
        using ItemDestinosDialog dlg = new(_app, det.IdItem, det.CodSap, det.Descripcion);
        if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedDestino))
        {
            det.Destino = dlg.SelectedDestino;
            _grid.Refresh();
        }

        return Task.CompletedTask;
    }

    private Task AssignCostoModalAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DetallePedido det) return Task.CompletedTask;
        MonedaCodigo mon = _cbMoneda.SelectedItem is MonedaCodigo m ? m : det.Moneda;
        using ItemCostosDialog dlg = new(_app, det.IdItem, det.CodSap, det.Descripcion, mon);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            det.CostoUnitario = dlg.SelectedCosto;
            det.Moneda = dlg.SelectedMoneda;
            _suppressEvents = true;
            _cbMoneda.SelectedItem = dlg.SelectedMoneda;
            _suppressEvents = false;
            ApplyMonedaToLines();
            RecalculateTotals();
            _grid.Refresh();
        }

        return Task.CompletedTask;
    }

    private void AttachProformaFile()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DetallePedido det) return;
        if (string.IsNullOrWhiteSpace(det.Proforma))
        {
            MessageBox.Show(this, "Ingrese primero el nombre o número de Proforma en la fila seleccionada.", "Proforma Requerida", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using OpenFileDialog ofd = new()
        {
            Title = "Seleccionar Archivo Proforma",
            Filter = "Documentos e Imágenes (*.pdf;*.png;*.jpg;*.bmp;*.doc;*.docx;*.xls;*.xlsx)|*.pdf;*.png;*.jpg;*.bmp;*.doc;*.docx;*.xls;*.xlsx|Todos (*.*)|*.*"
        };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;

        foreach (DetallePedido line in _lines)
        {
            if (line.Proforma.Equals(det.Proforma, StringComparison.OrdinalIgnoreCase))
            {
                line.PathProforma = ofd.FileName;
            }
        }

        SetStatus($"Proforma '{det.Proforma}' vinculada a archivo.");
    }

    private void PropagateSameProformaPath(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _lines.Count) return;
        DetallePedido edited = _lines[rowIndex];
        if (string.IsNullOrWhiteSpace(edited.Proforma) || !string.IsNullOrWhiteSpace(edited.PathProforma)) return;
        DetallePedido? match = _lines.FirstOrDefault(l => !ReferenceEquals(l, edited) && l.Proforma.Equals(edited.Proforma, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(l.PathProforma));
        if (match is not null)
        {
            edited.PathProforma = match.PathProforma;
        }
    }

    private void RemoveSelectedLines()
    {
        List<DetallePedido> sel = [];
        foreach (DataGridViewRow r in _grid.SelectedRows)
        {
            if (r.DataBoundItem is DetallePedido d) sel.Add(d);
        }

        foreach (DetallePedido d in sel)
        {
            _lines.Remove(d);
        }

        RebindLines();
    }

    private void RebindLines()
    {
        for (int i = 0; i < _lines.Count; i++)
        {
            _lines[i].Posicion = i + 1;
        }

        _grid.DataSource = null;
        _grid.DataSource = _lines.ToList();
        RecalculateTotals();
    }

    private void RecalculateTotals()
    {
        PedidoTotalesCalculo calc = ImportacionCalculator.CalcularTotales(
            _lines,
            DomainNormalizer.ParseFlexibleDecimal(_txtValA1.Text),
            DomainNormalizer.ParseFlexibleDecimal(_txtValA2.Text),
            DomainNormalizer.ParseFlexibleDecimal(_txtValA3.Text),
            DomainNormalizer.ParseFlexibleDecimal(_txtValA4.Text),
            DomainNormalizer.ParseFlexibleDecimal(_txtTasaDkk.Text),
            DomainNormalizer.ParseFlexibleDecimal(_txtTasaEur.Text),
            DomainNormalizer.ParseFlexibleDecimal(_txtTasaClp.Text));

        CultureInfo esCl = CultureInfo.GetCultureInfo("es-CL");
        _lblSubtotalDet.Text = calc.SubtotalDetalle.ToString("N2", esCl);
        _lblTotalOrigen.Text = calc.TotalMonedaOrigen.ToString("N2", esCl);
        _lblTotalPesos.Text = $"$ {calc.TotalPesos.ToString("N0", esCl)}";
    }

    private async Task SavePedidoAsync()
    {
        _grid.EndEdit();
        PlantaCodigo planta = _cbPlanta.SelectedItem is PlantaCodigo p ? p : PlantaCodigo.PE;
        TipoTramite tramite = _cbTramite.SelectedItem is TipoTramite t ? t : TipoTramite.Repuesto;
        MonedaCodigo moneda = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;

        PedidoImportacion pedido = new()
        {
            IdPedido = _txtIdPedido.Text.Trim(),
            Planta = planta,
            FechaPedido = DateOnly.FromDateTime(_dtpFecha.Value),
            EstadoPedido = EstadoPedido.Activo,
            Tramite = tramite,
            AsuntoProveedor = _txtProveedor.Text.Trim(),
            MonedaPrincipal = moneda,
            DescCostoA1 = _txtDescA1.Text.Trim(),
            ValorCostoA1 = DomainNormalizer.ParseFlexibleDecimal(_txtValA1.Text),
            DescCostoA2 = _txtDescA2.Text.Trim(),
            ValorCostoA2 = DomainNormalizer.ParseFlexibleDecimal(_txtValA2.Text),
            DescCostoA3 = _txtDescA3.Text.Trim(),
            ValorCostoA3 = DomainNormalizer.ParseFlexibleDecimal(_txtValA3.Text),
            DescCostoA4 = _txtDescA4.Text.Trim(),
            ValorCostoA4 = DomainNormalizer.ParseFlexibleDecimal(_txtValA4.Text),
            TasaDkkLibraUsd = DomainNormalizer.ParseFlexibleDecimal(_txtTasaDkk.Text),
            TasaUsdEuro = DomainNormalizer.ParseFlexibleDecimal(_txtTasaEur.Text),
            TasaClp = DomainNormalizer.ParseFlexibleDecimal(_txtTasaClp.Text),
            NumeroPedidoSap = _txtPedidoSap.Text.Trim(),
            Detalles = [.. _lines]
        };

        PedidoImportacion saved = await _app.SavePedidoAsync(pedido, _rbNuevo.Checked);
        _txtIdPedido.Text = saved.IdPedido;
        MessageBox.Show(this, $"Solicitud {saved.IdPedido} guardada correctamente en SQLite WAL v3.", "Solicitud Guardada", MessageBoxButtons.OK, MessageBoxIcon.Information);
        if (_rbNuevo.Checked)
        {
            await SwitchToNewModeAsync();
        }
    }

    private bool CanWriteCurrentOrder() => _rbNuevo.Checked
        ? _session.HasPermission(PermisoSistema.CrearPedidos)
        : _session.HasPermission(PermisoSistema.ModificarPedidos);

    private IReadOnlyList<(string Campo, string Valor)> BuildCurrentOrderSummaryFields() =>
    [
        ("N° Solicitud", _txtIdPedido.Text.Trim()),
        ("Planta", _cbPlanta.SelectedItem?.ToString() ?? "PE"),
        ("Fecha", _dtpFecha.Value.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture)),
        ("Trámite", _cbTramite.SelectedItem?.ToString() ?? "Repuesto"),
        ("Moneda", _cbMoneda.SelectedItem?.ToString() ?? "EURO"),
        ("Proveedor / Asunto", _txtProveedor.Text.Trim()),
        ("N° Pedido SAP", _txtPedidoSap.Text.Trim()),
        ("Cantidad de Líneas", _lines.Count.ToString(CultureInfo.InvariantCulture)),
        ("Sub-Total Detalle", _lblSubtotalDet.Text),
        ("Sub-Total Moneda", _lblTotalOrigen.Text),
        ("Total CLP", _lblTotalPesos.Text)
    ];

    private Task PrintPedidoAsync() => PrintPedidoAsync(directPrint: false);

    private async Task PrintPedidoAsync(bool directPrint)
    {
        string id = _txtIdPedido.Text.Trim();
        if (string.IsNullOrEmpty(id)) return;
        PedidoImportacion? ped = await _app.GetPedidoCompletoAsync(id);
        if (ped is null)
        {
            await SavePedidoAsync();
            id = _txtIdPedido.Text.Trim();
            ped = await _app.GetPedidoCompletoAsync(id);
            if (ped is null) return;
        }

        IReadOnlyList<PlantaConfiguracion> plantas = await _app.GetPlantasConfigAsync();
        PlantaConfiguracion cfg = plantas.FirstOrDefault(p => p.Planta == ped.Planta) ?? new PlantaConfiguracion { Planta = ped.Planta };
        if (directPrint)
        {
            DirectPrintService.PrintPedidoDirect(this, ped, cfg);
        }
        else
        {
            DirectPrintService.ShowPrintPreviewPedido(this, ped, cfg);
        }
    }

    private async Task ExportPedidoAsync(bool asPdf)
    {
        string id = _txtIdPedido.Text.Trim();
        if (string.IsNullOrEmpty(id)) return;
        if (await _app.GetPedidoCompletoAsync(id) is null)
        {
            await SavePedidoAsync();
        }

        using SaveFileDialog sfd = new()
        {
            Title = asPdf ? "Exportar Solicitud (PDF)" : "Exportar Solicitud (Excel)",
            Filter = asPdf ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx",
            FileName = $"{id}_{_txtProveedor.Text.Trim()}.{(asPdf ? "pdf" : "xlsx")}"
        };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;

        string path = await _app.ExportPedidoAsync(id, sfd.FileName, asPdf);
        MessageBox.Show(this, $"Documento generado en:\n{path}", "Exportación Exitosa", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task AnularPedidoAsync()
    {
        if (!_rbEditar.Checked || string.IsNullOrWhiteSpace(_txtIdPedido.Text)) return;
        string id = _txtIdPedido.Text.Trim();
        if (MessageBox.Show(this, $"¿Está seguro de ANULAR la solicitud {id}?", "Confirmar Anulación", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        await _app.AnularPedidoAsync(id);
        await SwitchToEditModeAsync();
    }

    private async Task DeletePedidoAsync()
    {
        if (!_rbEditar.Checked || string.IsNullOrWhiteSpace(_txtIdPedido.Text)) return;
        string id = _txtIdPedido.Text.Trim();
        if (MessageBox.Show(this, $"¿Eliminar permanentemente la solicitud {id}?\n(Bloqueado automáticamente si existen ingresos en bodega)", "Confirmar Eliminación", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        await _app.DeletePedidoControladoAsync(id);
        await SwitchToEditModeAsync();
    }
}
