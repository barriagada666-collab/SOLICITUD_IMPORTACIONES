using System.Globalization;
using SolicitudImportaciones.Application.Interfaces;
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
    private readonly AppSettings? _settings;
    private readonly IAppSettingsStore? _settingsStore;
    private readonly Font _totalPesosFont = new("Segoe UI", 12F, FontStyle.Bold);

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
    private readonly Button _btnSubirLinea;
    private readonly Button _btnBajarLinea;
    private readonly Button _btnQuitarLinea;
    private readonly Button _btnDeParaCc;
    private readonly Button _btnGuardar;
    private readonly Button _btnPrevisualizar;
    private readonly Button _btnPrevisualizarFicha;
    private readonly Button _btnImprimir;
    private readonly Button _btnExcel;
    private readonly Button _btnPdf;
    private readonly Button _btnAnular;
    private readonly Button _btnEliminar;

    private List<DetallePedido> _lines = [];
    private EstadoPedido _loadedEstadoPedido = EstadoPedido.Activo;
    private string _deRemitentes = string.Empty;
    private string _paraDestinatario = string.Empty;
    private string _ccDestinatario = string.Empty;
    private IReadOnlyList<PlantaConfiguracion> _plantasCache = [];
    private bool _suppressEvents;
    private bool _isDirty;

    public PedidosTab(ImportacionesAppService app, AuthSessionService session, AppSettings? settings = null, IAppSettingsStore? settingsStore = null)
    {
        _app = app;
        _session = session;
        _settings = settings;
        _settingsStore = settingsStore;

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
        _rbNuevo.CheckedChanged += (_, _) =>
        {
            if (_suppressEvents || !_rbNuevo.Checked) return;
            if (!ConfirmDiscardIfDirty())
            {
                RestoreModeRadio(isNew: false);
                return;
            }

            RunSafe(SwitchToNewModeAsync);
        };
        _rbEditar.CheckedChanged += (_, _) =>
        {
            if (_suppressEvents || !_rbEditar.Checked) return;
            if (!ConfirmDiscardIfDirty())
            {
                RestoreModeRadio(isNew: true);
                return;
            }

            RunSafe(SwitchToEditModeAsync);
        };
        modePanel.Controls.AddRange([_rbNuevo, _rbEditar]);

        _cbPlanta = AppTheme.CreateComboBox(100); _cbPlanta.Dock = DockStyle.Fill;
        _cbPlanta.DataSource = Enum.GetValues<PlantaCodigo>();
        _cbPlanta.SelectedIndexChanged += (_, _) => { if (!_suppressEvents) RunSafe(OnPlantaChangedAsync); };

        _cbPedidosExistentes = AppTheme.CreateComboBox(150); _cbPedidosExistentes.Dock = DockStyle.Fill; _cbPedidosExistentes.Enabled = false;
        _cbPedidosExistentes.SelectedIndexChanged += (_, _) => { if (!_suppressEvents && _rbEditar.Checked) RunSafe(LoadSelectedPedidoAsync); };

        _txtIdPedido = AppTheme.CreateTextBox(120); _txtIdPedido.ReadOnly = true; _txtIdPedido.Dock = DockStyle.Fill; _txtIdPedido.Font = AppTheme.FontBodyBold;
        _dtpFecha = new DateTimePicker { Format = DateTimePickerFormat.Short, Font = AppTheme.FontBody, Dock = DockStyle.Fill };
        _dtpFecha.ValueChanged += (_, _) => MarkDirty();

        _cbTramite = AppTheme.CreateComboBox(180); _cbTramite.Dock = DockStyle.Fill;
        _cbTramite.DataSource = Enum.GetValues<TipoTramite>();
        _cbTramite.SelectedIndexChanged += (_, _) => MarkDirty();

        _cbMoneda = AppTheme.CreateComboBox(100); _cbMoneda.Dock = DockStyle.Fill;
        _cbMoneda.DataSource = Enum.GetValues<MonedaCodigo>();
        _cbMoneda.SelectedIndexChanged += (_, _) =>
        {
            if (!_suppressEvents)
            {
                ApplyMonedaToLines();
                MarkDirty();
            }
        };

        _txtProveedor = AppTheme.CreateTextBox(220, "Ej: IMA / LEMO / ACMA"); _txtProveedor.Dock = DockStyle.Fill;
        _txtProveedor.TextChanged += (_, _) => MarkDirty();
        _txtPedidoSap = AppTheme.CreateTextBox(140, "N° Pedido SAP (opcional)"); _txtPedidoSap.Dock = DockStyle.Fill;
        _txtPedidoSap.TextChanged += (_, _) => MarkDirty();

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
        _btnAgregarCat = AppTheme.CreateButton("Catálogo", IconKind.Search, ButtonVariant.Primary, (_, _) => AddFromPicker(), "Agregar repuestos desde catálogo ITEM", ToolTipControl, height: 30);
        _btnNuevoItem = AppTheme.CreateButton("Nuevo", IconKind.Plus, ButtonVariant.Success, (_, _) => AddNewManualItem(), "Crear nuevo repuesto y añadir", ToolTipControl, height: 30);
        _btnAsignarDestino = AppTheme.CreateButton("Destino", IconKind.Tag, ButtonVariant.Secondary, (_, _) => RunSafe(AssignDestinoModalAsync), "Seleccionar o asignar destino de máquina", ToolTipControl, height: 30);
        _btnAsignarCosto = AppTheme.CreateButton("Costo", IconKind.Dollar, ButtonVariant.Secondary, (_, _) => RunSafe(AssignCostoModalAsync), "Elegir costo histórico o ingresar precio", ToolTipControl, height: 30);
        _btnAdjuntarProforma = AppTheme.CreateButton("Proforma", IconKind.Link, ButtonVariant.Secondary, (_, _) => AttachProformaFile(), "Adjuntar documento proforma (propaga a líneas de igual proforma)", ToolTipControl, height: 30);
        _btnSubirLinea = AppTheme.CreateButton("Subir", IconKind.ArrowUp, ButtonVariant.Secondary, (_, _) => MoveSelectedLine(-1), "Subir la línea seleccionada en el orden (N°)", ToolTipControl, height: 30);
        _btnBajarLinea = AppTheme.CreateButton("Bajar", IconKind.ArrowDown, ButtonVariant.Secondary, (_, _) => MoveSelectedLine(1), "Bajar la línea seleccionada en el orden (N°)", ToolTipControl, height: 30);
        _btnQuitarLinea = AppTheme.CreateButton("Quitar", IconKind.Trash, ButtonVariant.Danger, (_, _) => RemoveSelectedLines(), "Eliminar líneas seleccionadas", ToolTipControl, height: 30);
        _btnDeParaCc = AppTheme.CreateButton("DE/PARA/CC", IconKind.Edit, ButtonVariant.Secondary, (_, _) => RunSafe(EditPartiesAsync), "Revisar o editar remitentes (DE), destinatario (PARA) y copia (CC)", ToolTipControl, height: 30);
        fTools.Controls.AddRange([_btnAgregarCat, _btnNuevoItem, _btnAsignarDestino, _btnAsignarCosto, _btnAdjuntarProforma, _btnSubirLinea, _btnBajarLinea, _btnQuitarLinea, _btnDeParaCc]);
        toolsCard.Controls.Add(fTools);

        // 3. Split proporcional fijo entre Grilla de Líneas y Panel de Totales/FX
        TableLayoutPanel split = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 364));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Panel gridCard = AppTheme.CreateCard("DETALLE DE SOLICITUD (Edite cualquier campo en la grilla, o use doble clic / clic derecho)");
        gridCard.Dock = DockStyle.Fill;
        _grid = new DoubleBufferedDataGridView { Dock = DockStyle.Fill };
        AppTheme.StyleGrid(_grid, readOnly: false);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Posicion", HeaderText = "N°", Width = 44, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CodSap", HeaderText = "Cod. SAP", Width = 96, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CodProveedor", HeaderText = "Cod. Prov.", Width = 98, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Destino", HeaderText = "Destino", Width = 115, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Proforma", HeaderText = "Proforma", Width = 90, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Descripcion", HeaderText = "Denominación", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 170, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Cantidad", HeaderText = "Cant.", Width = 68, ReadOnly = false, DefaultCellStyle = new DataGridViewCellStyle { Format = "0.###", Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CostoUnitario", HeaderText = "Valor", Width = 94, ReadOnly = false, DefaultCellStyle = new DataGridViewCellStyle { Format = "N3", Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TotalLinea", HeaderText = "Total", Width = 96, ReadOnly = true, DefaultCellStyle = new DataGridViewCellStyle { Format = "N3", Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewComboBoxColumn
        {
            DataPropertyName = "Moneda",
            HeaderText = "Mon.",
            Width = 72,
            ReadOnly = false,
            DataSource = Enum.GetValues<MonedaCodigo>(),
            ValueType = typeof(MonedaCodigo),
            FlatStyle = FlatStyle.Flat
        });
        _grid.CellEndEdit += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.RowIndex < _lines.Count && e.ColumnIndex == 0)
            {
                DetallePedido editedLine = _lines[e.RowIndex];
                int targetIndex = Math.Clamp(editedLine.Posicion - 1, 0, _lines.Count - 1);
                if (targetIndex != e.RowIndex)
                {
                    _lines.RemoveAt(e.RowIndex);
                    _lines.Insert(targetIndex, editedLine);
                    BeginInvoke(() =>
                    {
                        RebindLines();
                        int newIdx = _lines.IndexOf(editedLine);
                        if (newIdx >= 0 && newIdx < _grid.Rows.Count)
                        {
                            _grid.CurrentCell = _grid.Rows[newIdx].Cells[0];
                        }
                    });
                }
            }

            PropagateSameProformaPath(e.RowIndex);
            RecalculateTotals();
            _grid.Refresh();
            MarkDirty();
        };
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[Math.Max(0, e.ColumnIndex)];
                EditSelectedLine();
            }
        };
        _grid.DataError += (_, e) =>
        {
            e.ThrowException = false;
            MessageBox.Show(this, "Ingrese un valor numérico válido en la celda (ej: Cantidad o Valor).", "Error de Formato", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        };
        gridCard.Controls.Add(_grid);
        _grid.BringToFront();

        Panel totCard = AppTheme.CreateCard("COSTOS ADICIONALES Y CONVERSIÓN CLP");
        totCard.Dock = DockStyle.Fill;
        totCard.AutoScroll = true;

        TableLayoutPanel tot = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        tot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        tot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));

        _lblSubtotalDet = new Label { Text = "0,000", Font = AppTheme.FontBodyBold, ForeColor = AppTheme.SidebarDark, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill };
        tot.Controls.Add(new Label { Text = "Sub-Total Detalle :", Font = AppTheme.FontSmallBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        tot.Controls.Add(_lblSubtotalDet, 1, 0);

        (_txtDescA1, _txtValA1) = AddExtraCostRow(tot, 1, "Anexo 1 (Flete)");
        (_txtDescA2, _txtValA2) = AddExtraCostRow(tot, 2, "Anexo 2 (Empaque)");
        (_txtDescA3, _txtValA3) = AddExtraCostRow(tot, 3, "Anexo 3 (Seguro)");
        (_txtDescA4, _txtValA4) = AddExtraCostRow(tot, 4, "Anexo 4 (Otros)");

        _lblTotalOrigen = new Label { Text = "0,000", Font = AppTheme.FontSection, ForeColor = AppTheme.AccentBlue, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill };
        tot.Controls.Add(new Label { Text = "Sub-Total Moneda :", Font = AppTheme.FontSmallBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 5);
        tot.Controls.Add(_lblTotalOrigen, 1, 5);

        _txtTasaDkk = AddRateRow(tot, 6, "(LIBRA o DKK) a USD :");
        _txtTasaEur = AddRateRow(tot, 7, "USD a EURO :");
        _txtTasaClp = AddRateRow(tot, 8, "Tasa a CLP ($) :");

        _lblTotalPesos = new Label { Text = "$ 0,000", Font = _totalPesosFont, ForeColor = AppTheme.AccentEmerald, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill };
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
        _btnGuardar = AppTheme.CreateButton("Guardar Solicitud", IconKind.Save, ButtonVariant.Success, (_, _) => RunSafe(() => SavePedidoAsync(), _btnGuardar), "Guardar solicitud en SQLite WAL v3", ToolTipControl);
        _btnPrevisualizar = AppTheme.CreateButton("Prev. Solicitud", IconKind.Order, ButtonVariant.Primary, (_, _) => RunSafe(PreviewDraftPedidoAsync, _btnPrevisualizar), "Previsualizar la solicitud oficial tal como está en pantalla antes de guardar o exportar", ToolTipControl);
        _btnPrevisualizarFicha = AppTheme.CreateButton("Prev. Ficha", IconKind.Report, ButtonVariant.Secondary, (_, _) => PreviewDraftFicha(), "Visualizar y previsualizar la ficha resumen de la solicitud sin guardar", ToolTipControl);
        _btnImprimir = AppTheme.CreateButton("Imprimir", IconKind.Print, ButtonVariant.Secondary, (_, _) => RunSafe(PrintPedidoAsync, _btnImprimir), "Vista previa e impresión directa del documento", ToolTipControl);
        _btnExcel = AppTheme.CreateButton("Excel", IconKind.Excel, ButtonVariant.Primary, (_, _) => RunSafe(() => ExportPedidoAsync(false), _btnExcel), "Generar planilla oficial Planta PE/TE (.xlsx)", ToolTipControl);
        _btnPdf = AppTheme.CreateButton("PDF", IconKind.Pdf, ButtonVariant.Danger, (_, _) => RunSafe(() => ExportPedidoAsync(true), _btnPdf), "Generar comprobante PDF corporativo", ToolTipControl);
        _btnAnular = AppTheme.CreateButton("Anular", IconKind.Ban, ButtonVariant.Warning, (_, _) => RunSafe(AnularPedidoAsync, _btnAnular), "Anular solicitud manteniendo historial", ToolTipControl);
        _btnEliminar = AppTheme.CreateButton("Eliminar", IconKind.Trash, ButtonVariant.Danger, (_, _) => RunSafe(DeletePedidoAsync, _btnEliminar), "Eliminar solicitud sin recepciones en bodega", ToolTipControl);
        fBot.Controls.AddRange([_btnGuardar, _btnPrevisualizar, _btnPrevisualizarFicha, _btnImprimir, _btnExcel, _btnPdf, _btnAnular, _btnEliminar]);
        bottomCard.Controls.Add(fBot);

        ContextMenuHelper.AttachGridMenu(
            _grid,
            this,
            () => $"Solicitud {_txtIdPedido.Text.Trim()} ({_cbPlanta.SelectedItem})",
            () => $"Proveedor: {_txtProveedor.Text.Trim()} | Moneda: {_cbMoneda.SelectedItem} | Total: {_lblTotalPesos.Text}",
            onRefresh: () =>
            {
                if (_rbEditar.Checked && ConfirmDiscardIfDirty())
                {
                    RunSafe(LoadSelectedPedidoAsync);
                }
            },
            crudAndExtraActions:
            [
                new ContextMenuEntry("Previsualizar Solicitud Oficial (Sin Guardar)...", IconKind.Order, () => RunSafe(PreviewDraftPedidoAsync, _btnPrevisualizar)),
                new ContextMenuEntry("Visualizar / Previsualizar Ficha de Solicitud...", IconKind.Info, PreviewDraftFicha),
                new ContextMenuEntry("Imprimir Solicitud Oficial Directo...", IconKind.Print, () => RunSafe(() => PrintPedidoAsync(directPrint: true))),
                new ContextMenuEntry("Editar Línea Completa...", IconKind.Edit, EditSelectedLine, () => CanWriteCurrentOrder() && _grid.CurrentRow?.DataBoundItem is DetallePedido, SeparatorBefore: true),
                new ContextMenuEntry("Subir Línea (↑)", IconKind.ArrowUp, () => MoveSelectedLine(-1), () => CanWriteCurrentOrder() && _grid.CurrentRow?.DataBoundItem is DetallePedido),
                new ContextMenuEntry("Bajar Línea (↓)", IconKind.ArrowDown, () => MoveSelectedLine(1), () => CanWriteCurrentOrder() && _grid.CurrentRow?.DataBoundItem is DetallePedido),
                new ContextMenuEntry("Duplicar Línea", IconKind.Copy, DuplicateSelectedLine, () => CanWriteCurrentOrder() && _grid.CurrentRow?.DataBoundItem is DetallePedido),
                new ContextMenuEntry("Agregar Ítem del Catálogo...", IconKind.Search, AddFromPicker, () => CanWriteCurrentOrder(), SeparatorBefore: true),
                new ContextMenuEntry("Nuevo Ítem Maestro...", IconKind.Plus, AddNewManualItem, () => CanWriteCurrentOrder()),
                new ContextMenuEntry("Asignar Destino a Línea...", IconKind.Tag, () => RunSafe(AssignDestinoModalAsync), () => CanWriteCurrentOrder() && _grid.CurrentRow?.DataBoundItem is DetallePedido),
                new ContextMenuEntry("Asignar Costo / Histórico...", IconKind.Dollar, () => RunSafe(AssignCostoModalAsync), () => CanWriteCurrentOrder() && _grid.CurrentRow?.DataBoundItem is DetallePedido),
                new ContextMenuEntry("Adjuntar Proforma...", IconKind.Link, AttachProformaFile, () => CanWriteCurrentOrder() && _grid.CurrentRow?.DataBoundItem is DetallePedido),
                new ContextMenuEntry("Quitar Línea(s) Seleccionada(s)", IconKind.Trash, RemoveSelectedLines, () => CanWriteCurrentOrder() && _grid.SelectedRows.Count > 0),
                new ContextMenuEntry("Revisar / Editar DE, PARA y CC...", IconKind.Edit, () => RunSafe(EditPartiesAsync), () => CanWriteCurrentOrder(), SeparatorBefore: true),
                new ContextMenuEntry("Guardar Solicitud", IconKind.Save, () => RunSafe(() => SavePedidoAsync(), _btnGuardar), () => CanWriteCurrentOrder(), SeparatorBefore: true),
                new ContextMenuEntry("Nueva Solicitud PE/TE", IconKind.Plus, TriggerNewOrderFromMenu, () => _session.HasPermission(PermisoSistema.CrearPedidos)),
                new ContextMenuEntry("Exportar Excel Oficial", IconKind.Excel, () => RunSafe(() => ExportPedidoAsync(false), _btnExcel)),
                new ContextMenuEntry("Exportar PDF Corporativo", IconKind.Pdf, () => RunSafe(() => ExportPedidoAsync(true), _btnPdf)),
                new ContextMenuEntry("Anular Solicitud", IconKind.Ban, () => RunSafe(AnularPedidoAsync, _btnAnular), () => CanAnularCurrentOrder(), SeparatorBefore: true),
                new ContextMenuEntry("Eliminar Solicitud", IconKind.Trash, () => RunSafe(DeletePedidoAsync, _btnEliminar), () => CanDeleteCurrentOrder())
            ]);

        ContextMenuEntry[] headerOrderActions =
        [
            new ContextMenuEntry("Previsualizar Solicitud Oficial (Sin Guardar)...", IconKind.Order, () => RunSafe(PreviewDraftPedidoAsync, _btnPrevisualizar)),
            new ContextMenuEntry("Imprimir Solicitud Oficial Directo...", IconKind.Print, () => RunSafe(() => PrintPedidoAsync(directPrint: true))),
            new ContextMenuEntry("Nueva Solicitud PE/TE", IconKind.Plus, TriggerNewOrderFromMenu, () => _session.HasPermission(PermisoSistema.CrearPedidos), SeparatorBefore: true),
            new ContextMenuEntry("Revisar / Editar DE, PARA y CC...", IconKind.Edit, () => RunSafe(EditPartiesAsync), () => CanWriteCurrentOrder()),
            new ContextMenuEntry("Guardar Solicitud", IconKind.Save, () => RunSafe(() => SavePedidoAsync(), _btnGuardar), () => CanWriteCurrentOrder()),
            new ContextMenuEntry("Exportar Excel Oficial", IconKind.Excel, () => RunSafe(() => ExportPedidoAsync(false), _btnExcel), SeparatorBefore: true),
            new ContextMenuEntry("Exportar PDF Corporativo", IconKind.Pdf, () => RunSafe(() => ExportPedidoAsync(true), _btnPdf)),
            new ContextMenuEntry("Anular Solicitud", IconKind.Ban, () => RunSafe(AnularPedidoAsync, _btnAnular), () => CanAnularCurrentOrder(), SeparatorBefore: true),
            new ContextMenuEntry("Eliminar Solicitud", IconKind.Trash, () => RunSafe(DeletePedidoAsync, _btnEliminar), () => CanDeleteCurrentOrder())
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
        desc.TextChanged += (_, _) => MarkDirty();
        TextBox val = AppTheme.CreateTextBox(80, "0");
        val.Dock = DockStyle.Fill;
        val.TextAlign = HorizontalAlignment.Right;
        val.TextChanged += (_, _) =>
        {
            RecalculateTotals();
            MarkDirty();
        };
        tbl.Controls.Add(desc, 0, row);
        tbl.Controls.Add(val, 1, row);
        return (desc, val);
    }

    private TextBox AddRateRow(TableLayoutPanel tbl, int row, string label)
    {
        TextBox rate = AppTheme.CreateTextBox(80, "0");
        rate.Dock = DockStyle.Fill;
        rate.TextAlign = HorizontalAlignment.Right;
        rate.TextChanged += (_, _) =>
        {
            RecalculateTotals();
            MarkDirty();
        };
        tbl.Controls.Add(new Label { Text = label, Font = AppTheme.FontSmallBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
        tbl.Controls.Add(rate, 1, row);
        return rate;
    }

    private void MarkDirty()
    {
        if (!_suppressEvents) _isDirty = true;
    }

    private bool ConfirmDiscardIfDirty()
    {
        if (!_isDirty || !CanWriteCurrentOrder() || !ShouldPromptInteractiveDirty()) return true;
        return MessageBox.Show(
            this,
            "Hay modificaciones sin guardar en la solicitud actual.\n¿Desea descartar los cambios?",
            "Cambios Sin Guardar",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question) == DialogResult.Yes;
    }

    public override bool CanLeaveTab() => ConfirmDiscardIfDirty();

    private void RestoreModeRadio(bool isNew)
    {
        _suppressEvents = true;
        try
        {
            _rbNuevo.Checked = isNew;
            _rbEditar.Checked = !isNew;
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    private void TriggerNewOrderFromMenu()
    {
        if (!_rbNuevo.Checked)
        {
            _rbNuevo.Checked = true;
        }
        else if (ConfirmDiscardIfDirty())
        {
            RunSafe(SwitchToNewModeAsync);
        }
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

        bool isAnulado = _rbEditar.Checked && _loadedEstadoPedido == EstadoPedido.Anulado;
        bool hasSelectedOrder = !_rbEditar.Checked || !string.IsNullOrWhiteSpace(_txtIdPedido.Text);
        bool canWrite = CanWriteCurrentOrder() && hasSelectedOrder;
        bool canAnular = CanAnularCurrentOrder();
        bool canDelete = CanDeleteCurrentOrder();

        _dtpFecha.Enabled = canWrite;
        _cbTramite.Enabled = canWrite;
        _cbMoneda.Enabled = canWrite;
        _txtProveedor.ReadOnly = !canWrite;
        _txtPedidoSap.ReadOnly = !canWrite;
        _cbPlanta.Enabled = _rbEditar.Checked || canCreate;

        foreach (TextBox tb in new[] { _txtDescA1, _txtValA1, _txtDescA2, _txtValA2, _txtDescA3, _txtValA3, _txtDescA4, _txtValA4, _txtTasaDkk, _txtTasaEur, _txtTasaClp })
        {
            tb.ReadOnly = !canWrite;
        }

        foreach (DataGridViewColumn col in _grid.Columns)
        {
            if (col.DataPropertyName is "Posicion" or "CodSap" or "CodProveedor" or "Destino" or "Proforma" or "Descripcion" or "Cantidad" or "CostoUnitario" or "Moneda")
            {
                col.ReadOnly = !canWrite;
            }
        }

        _btnAgregarCat.Enabled = canWrite;
        _btnNuevoItem.Enabled = canWrite;
        _btnAsignarDestino.Enabled = canWrite;
        _btnAsignarCosto.Enabled = canWrite;
        _btnAdjuntarProforma.Enabled = canWrite;
        _btnSubirLinea.Enabled = canWrite;
        _btnBajarLinea.Enabled = canWrite;
        _btnQuitarLinea.Enabled = canWrite;
        _btnDeParaCc.Enabled = canWrite;
        _btnGuardar.Enabled = canWrite;
        _btnPrevisualizar.Enabled = hasSelectedOrder;
        _btnPrevisualizarFicha.Enabled = hasSelectedOrder;
        _btnAnular.Enabled = canAnular;
        _btnEliminar.Enabled = canDelete;
        if (isAnulado && _rbEditar.Checked)
        {
            SetStatus($"Solicitud {_txtIdPedido.Text} ANULADA — modo solo lectura.");
        }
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
        else if (!_isDirty)
        {
            await SwitchToEditModeAsync();
        }
    }

    public async Task AppendItemsAsync(IReadOnlyList<ItemTransferenciaPedido> items, bool switchToNew, string? proveedor)
    {
        if (switchToNew)
        {
            _suppressEvents = true;
            try
            {
                _rbNuevo.Checked = true;
                _cbPedidosExistentes.Enabled = false;
            }
            finally
            {
                _suppressEvents = false;
            }

            await SwitchToNewModeAsync();
        }
        else
        {
            _suppressEvents = true;
            try
            {
                _rbEditar.Checked = true;
                _cbPedidosExistentes.Enabled = true;
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        if (!string.IsNullOrWhiteSpace(proveedor))
        {
            _txtProveedor.Text = proveedor;
        }

        MonedaCodigo mon = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;
        foreach (ItemTransferenciaPedido s in items)
        {
            _lines.Add(new DetallePedido
            {
                IdItem = s.IdItem,
                Posicion = _lines.Count + 1,
                CodSap = s.CodSap,
                CodProveedor = s.CodProveedor,
                Descripcion = s.Descripcion,
                Cantidad = s.Cantidad > 0m ? s.Cantidad : 1m,
                Moneda = mon
            });
        }

        RebindLines();
        _isDirty = true;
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

        PlantaCodigo planta = _cbPlanta.SelectedItem is PlantaCodigo p ? p : PlantaCodigo.PE;
        string suggested = await _app.GetNextPedidoIdAsync(planta);
        ClearOrderFields(suggested);
        await LoadDefaultPartiesForPlantaAsync(planta);
        _loadedEstadoPedido = EstadoPedido.Activo;
        _cbPedidosExistentes.Enabled = false;
        _isDirty = false;
        RefreshPermissions();
    }

    private void ClearOrderFields(string idDisplay = "")
    {
        _suppressEvents = true;
        try
        {
            _txtIdPedido.Text = idDisplay;
            _dtpFecha.Value = DateTime.Today;
            _txtProveedor.Clear();
            _txtPedidoSap.Clear();
            _txtDescA1.Clear(); _txtValA1.Text = "0";
            _txtDescA2.Clear(); _txtValA2.Text = "0";
            _txtDescA3.Clear(); _txtValA3.Text = "0";
            _txtDescA4.Clear(); _txtValA4.Text = "0";
            _txtTasaDkk.Text = "0"; _txtTasaEur.Text = "0"; _txtTasaClp.Text = "0";
            _loadedEstadoPedido = EstadoPedido.Activo;
            _deRemitentes = string.Empty;
            _paraDestinatario = string.Empty;
            _ccDestinatario = string.Empty;
            _lines = [];
            RebindLines();
            _isDirty = false;
        }
        finally
        {
            _suppressEvents = false;
        }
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
            await LoadDefaultPartiesForPlantaAsync(planta);
        }
        else
        {
            await RefreshExistingOrdersComboAsync();
            await LoadSelectedPedidoAsync();
            RefreshPermissions();
        }
    }

    private async Task RefreshExistingOrdersComboAsync()
    {
        _suppressEvents = true;
        try
        {
            PlantaCodigo planta = _cbPlanta.SelectedItem is PlantaCodigo p ? p : PlantaCodigo.PE;
            IReadOnlyList<PedidoImportacion> pedidos = await _app.GetPedidosAsync(planta, incluirAnulados: true);
            var list = pedidos.Select(p => new
            {
                p.IdPedido,
                Display = p.EstadoPedido == EstadoPedido.Anulado
                    ? $"[ANULADO] {p.IdPedido} — {p.AsuntoProveedor} ({p.FechaPedido:dd-MM-yyyy})"
                    : $"{p.IdPedido} — {p.AsuntoProveedor} ({p.FechaPedido:dd-MM-yyyy})"
            }).ToList();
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
        if (_cbPedidosExistentes.SelectedValue is not string id || string.IsNullOrWhiteSpace(id))
        {
            ClearOrderFields();
            RefreshPermissions();
            return;
        }

        PedidoImportacion? ped = await _app.GetPedidoCompletoAsync(id);
        if (ped is null)
        {
            ClearOrderFields();
            RefreshPermissions();
            return;
        }

        _suppressEvents = true;
        try
        {
            _loadedEstadoPedido = ped.EstadoPedido;
            _txtIdPedido.Text = ped.IdPedido;
            _dtpFecha.Value = ped.FechaPedido.ToDateTime(TimeOnly.MinValue);
            _cbTramite.SelectedItem = ped.Tramite;
            _cbMoneda.SelectedItem = ped.MonedaPrincipal;
            _txtProveedor.Text = ped.AsuntoProveedor;
            _txtPedidoSap.Text = ped.NumeroPedidoSap;

            _txtDescA1.Text = ped.DescCostoA1; _txtValA1.Text = ped.ValorCostoA1.ToString("0.###", CultureInfo.InvariantCulture);
            _txtDescA2.Text = ped.DescCostoA2; _txtValA2.Text = ped.ValorCostoA2.ToString("0.###", CultureInfo.InvariantCulture);
            _txtDescA3.Text = ped.DescCostoA3; _txtValA3.Text = ped.ValorCostoA3.ToString("0.###", CultureInfo.InvariantCulture);
            _txtDescA4.Text = ped.DescCostoA4; _txtValA4.Text = ped.ValorCostoA4.ToString("0.###", CultureInfo.InvariantCulture);

            _txtTasaDkk.Text = ped.TasaDkkLibraUsd.ToString("0.####", CultureInfo.InvariantCulture);
            _txtTasaEur.Text = ped.TasaUsdEuro.ToString("0.####", CultureInfo.InvariantCulture);
            _txtTasaClp.Text = ped.TasaClp.ToString("0.###", CultureInfo.InvariantCulture);

            IReadOnlyList<PlantaConfiguracion> plantas = await _app.GetPlantasConfigAsync();
            PlantaConfiguracion plantaCfg = plantas.FirstOrDefault(p => p.Planta == ped.Planta) ?? new PlantaConfiguracion { Planta = ped.Planta };
            (string resolvedDe, string resolvedPara, string resolvedCc) = DomainNormalizer.ResolveOrderParties(ped, plantaCfg);
            _deRemitentes = resolvedDe;
            _paraDestinatario = resolvedPara;
            _ccDestinatario = resolvedCc;

            _lines = [.. ped.Detalles];
        }
        finally
        {
            _suppressEvents = false;
        }

        RebindLines();
        _isDirty = false;
        RefreshPermissions();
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
        using ItemPickerDialog dlg = new(_app, _session);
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
        _isDirty = true;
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
        _isDirty = true;
    }

    private Task AssignDestinoModalAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DetallePedido det) return Task.CompletedTask;
        using ItemDestinosDialog dlg = new(_app, det.IdItem, det.CodSap, det.Descripcion, _session);
        if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedDestino))
        {
            det.Destino = dlg.SelectedDestino;
            _grid.Refresh();
            _isDirty = true;
        }

        return Task.CompletedTask;
    }

    private void EditSelectedLine()
    {
        if (!CanWriteCurrentOrder() || _grid.CurrentRow?.DataBoundItem is not DetallePedido line)
        {
            return;
        }

        using DetallePedidoDialog dlg = new(_app, _session, line, _lines.Count);
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        line.CodSap = dlg.ResultCodSap;
        line.CodProveedor = dlg.ResultCodProveedor;
        line.Descripcion = dlg.ResultDescripcion;
        line.Destino = dlg.ResultDestino;
        line.Proforma = dlg.ResultProforma;
        line.PathProforma = dlg.ResultPathProforma;
        line.Cantidad = dlg.ResultCantidad;
        line.CostoUnitario = dlg.ResultCostoUnitario;
        line.Moneda = dlg.ResultMoneda;

        int currentIndex = _lines.IndexOf(line);
        PropagateSameProformaPath(currentIndex);
        int requestedIndex = Math.Clamp(dlg.ResultPosicion - 1, 0, _lines.Count - 1);
        if (currentIndex >= 0 && currentIndex != requestedIndex)
        {
            _lines.RemoveAt(currentIndex);
            _lines.Insert(Math.Clamp(requestedIndex, 0, _lines.Count), line);
        }

        RebindLines();
        int editedIndex = _lines.IndexOf(line);
        if (editedIndex >= 0 && _grid.Columns.Count > 0)
        {
            _grid.CurrentCell = _grid.Rows[editedIndex].Cells[0];
        }

        MarkDirty();
        SetStatus($"Línea {line.Posicion} actualizada. Guarde la solicitud para persistir los cambios.");
    }

    private Task AssignCostoModalAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DetallePedido det) return Task.CompletedTask;
        MonedaCodigo mon = _cbMoneda.SelectedItem is MonedaCodigo m ? m : det.Moneda;
        using ItemCostosDialog dlg = new(_app, det.IdItem, det.CodSap, det.Descripcion, mon, _session);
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
            _isDirty = true;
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

    private void MoveSelectedLine(int delta)
    {
        if (!CanWriteCurrentOrder() || _grid.CurrentRow?.DataBoundItem is not DetallePedido line)
        {
            return;
        }

        int currentIndex = _lines.IndexOf(line);
        int targetIndex = currentIndex + delta;
        if (currentIndex < 0 || targetIndex < 0 || targetIndex >= _lines.Count)
        {
            return;
        }

        _lines.RemoveAt(currentIndex);
        _lines.Insert(targetIndex, line);
        RebindLines();
        if (_grid.Columns.Count > 0 && targetIndex < _grid.Rows.Count)
        {
            _grid.CurrentCell = _grid.Rows[targetIndex].Cells[0];
        }

        MarkDirty();
        SetStatus($"Línea movida a posición {line.Posicion}.");
    }

    private void DuplicateSelectedLine()
    {
        if (!CanWriteCurrentOrder() || _grid.CurrentRow?.DataBoundItem is not DetallePedido src)
        {
            return;
        }

        int idx = _lines.IndexOf(src);
        DetallePedido copy = new()
        {
            IdItem = src.IdItem,
            CodSap = src.CodSap,
            CodProveedor = src.CodProveedor,
            Destino = src.Destino,
            Proforma = src.Proforma,
            PathProforma = src.PathProforma,
            Descripcion = src.Descripcion,
            Cantidad = src.Cantidad,
            CostoUnitario = src.CostoUnitario,
            Moneda = src.Moneda
        };
        if (idx >= 0 && idx + 1 <= _lines.Count)
        {
            _lines.Insert(idx + 1, copy);
        }
        else
        {
            _lines.Add(copy);
        }

        RebindLines();
        int newIdx = _lines.IndexOf(copy);
        if (newIdx >= 0 && _grid.Columns.Count > 0)
        {
            _grid.CurrentCell = _grid.Rows[newIdx].Cells[0];
        }

        MarkDirty();
        SetStatus($"Línea {copy.Posicion} duplicada.");
    }

    private async Task LoadDefaultPartiesForPlantaAsync(PlantaCodigo planta)
    {
        _plantasCache = await _app.GetPlantasConfigAsync();
        PlantaConfiguracion cfg = _plantasCache.FirstOrDefault(p => p.Planta == planta) ?? new PlantaConfiguracion { Planta = planta };
        _deRemitentes = DomainNormalizer.BuildDefaultDeRemitentes(cfg);
        _paraDestinatario = cfg.DestinatarioPara;
        _ccDestinatario = cfg.DestinatarioCc;
    }

    private async Task EditPartiesAsync()
    {
        if (!CanWriteCurrentOrder())
        {
            return;
        }

        PlantaCodigo planta = _cbPlanta.SelectedItem is PlantaCodigo p ? p : PlantaCodigo.PE;
        if (string.IsNullOrWhiteSpace(_deRemitentes) && string.IsNullOrWhiteSpace(_paraDestinatario))
        {
            await LoadDefaultPartiesForPlantaAsync(planta);
        }

        using RemitentesDestinatariosDialog dlg = new(_app, _session, planta, _deRemitentes, _paraDestinatario, _ccDestinatario);
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        _deRemitentes = dlg.DeRemitentes;
        _paraDestinatario = dlg.ParaDestinatario;
        _ccDestinatario = dlg.CcDestinatario;
        MarkDirty();
        SetStatus("Remitentes (DE) y destinatarios (PARA / CC) actualizados. Guarde la solicitud para persistir.");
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
        if (sel.Count > 0) _isDirty = true;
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
        try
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
            _lblSubtotalDet.Text = calc.SubtotalDetalle.ToString("N3", esCl);
            _lblTotalOrigen.Text = calc.TotalMonedaOrigen.ToString("N3", esCl);
            _lblTotalPesos.Text = $"$ {calc.TotalPesos.ToString("N3", esCl)}";
        }
        catch (ArgumentException ex)
        {
            SetStatus($"Validación de línea: {ex.Message}");
        }
    }

    private async Task<PedidoImportacion?> SavePedidoAsync(bool showConfirmation = true)
    {
        _grid.EndEdit();
        if (string.IsNullOrWhiteSpace(_txtProveedor.Text))
        {
            throw new ArgumentException("Debe ingresar el Proveedor o Asunto de la solicitud.");
        }

        if (!AppTheme.TryParseDecimalInput(_txtValA1.Text, out decimal valA1) ||
            !AppTheme.TryParseDecimalInput(_txtValA2.Text, out decimal valA2) ||
            !AppTheme.TryParseDecimalInput(_txtValA3.Text, out decimal valA3) ||
            !AppTheme.TryParseDecimalInput(_txtValA4.Text, out decimal valA4))
        {
            throw new ArgumentException("Uno de los valores en 'Costos Adicionales' no es numérico válido.");
        }

        if (!AppTheme.TryParseDecimalInput(_txtTasaDkk.Text, out decimal tasaDkk) || tasaDkk < 0m ||
            !AppTheme.TryParseDecimalInput(_txtTasaEur.Text, out decimal tasaEur) || tasaEur < 0m ||
            !AppTheme.TryParseDecimalInput(_txtTasaClp.Text, out decimal tasaClp) || tasaClp < 0m)
        {
            throw new ArgumentException("Las tasas de conversión FX / CLP deben ser números válidos mayores o iguales a cero.");
        }

        PlantaCodigo planta = _cbPlanta.SelectedItem is PlantaCodigo p ? p : PlantaCodigo.PE;
        TipoTramite tramite = _cbTramite.SelectedItem is TipoTramite t ? t : TipoTramite.Repuesto;
        MonedaCodigo moneda = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;
        bool esNuevo = _rbNuevo.Checked;

        PedidoImportacion pedido = new()
        {
            // En alta nueva se delega la generación atómica al repositorio para evitar colisiones concurrentes
            IdPedido = esNuevo ? string.Empty : _txtIdPedido.Text.Trim(),
            Planta = planta,
            FechaPedido = DateOnly.FromDateTime(_dtpFecha.Value),
            EstadoPedido = esNuevo ? EstadoPedido.Activo : _loadedEstadoPedido,
            Tramite = tramite,
            AsuntoProveedor = _txtProveedor.Text.Trim(),
            MonedaPrincipal = moneda,
            DescCostoA1 = _txtDescA1.Text.Trim(),
            ValorCostoA1 = valA1,
            DescCostoA2 = _txtDescA2.Text.Trim(),
            ValorCostoA2 = valA2,
            DescCostoA3 = _txtDescA3.Text.Trim(),
            ValorCostoA3 = valA3,
            DescCostoA4 = _txtDescA4.Text.Trim(),
            ValorCostoA4 = valA4,
            TasaDkkLibraUsd = tasaDkk,
            TasaUsdEuro = tasaEur,
            TasaClp = tasaClp,
            NumeroPedidoSap = _txtPedidoSap.Text.Trim(),
            DeRemitentes = _deRemitentes.Trim(),
            ParaDestinatario = _paraDestinatario.Trim(),
            CcDestinatario = _ccDestinatario.Trim(),
            Detalles = [.. _lines]
        };

        PedidoImportacion saved = await _app.SavePedidoAsync(pedido, esNuevo);
        _isDirty = false;
        _loadedEstadoPedido = saved.EstadoPedido;
        _txtIdPedido.Text = saved.IdPedido;

        if (showConfirmation)
        {
            MessageBox.Show(this, $"Solicitud {saved.IdPedido} guardada correctamente en SQLite WAL v3.", "Solicitud Guardada", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        await OpenExistingOrderAsync(saved.IdPedido);
        return saved;
    }

    private bool CanWriteCurrentOrder() => _rbNuevo.Checked
        ? _session.HasPermission(PermisoSistema.CrearPedidos)
        : _session.HasPermission(PermisoSistema.ModificarPedidos) && _loadedEstadoPedido != EstadoPedido.Anulado;

    private bool CanAnularCurrentOrder() =>
        _rbEditar.Checked && _loadedEstadoPedido != EstadoPedido.Anulado && !string.IsNullOrWhiteSpace(_txtIdPedido.Text) && _session.HasPermission(PermisoSistema.AnularEliminarPedidos);

    private bool CanDeleteCurrentOrder() =>
        _rbEditar.Checked && !string.IsNullOrWhiteSpace(_txtIdPedido.Text) && _session.HasPermission(PermisoSistema.AnularEliminarPedidos);

    private IReadOnlyList<(string Campo, string Valor)> BuildCurrentOrderSummaryFields() =>
    [
        ("N° Solicitud", _txtIdPedido.Text.Trim()),
        ("Planta", _cbPlanta.SelectedItem?.ToString() ?? "PE"),
        ("Estado", _rbNuevo.Checked ? "Borrador Nuevo" : _loadedEstadoPedido.ToString()),
        ("Fecha", _dtpFecha.Value.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture)),
        ("Trámite", _cbTramite.SelectedItem?.ToString() ?? "Repuesto"),
        ("Moneda", _cbMoneda.SelectedItem?.ToString() ?? "EURO"),
        ("Proveedor / Asunto", _txtProveedor.Text.Trim()),
        ("N° Pedido SAP", _txtPedidoSap.Text.Trim()),
        ("DE (Firmantes)", _deRemitentes.Replace('\n', ' ').Trim()),
        ("PARA", _paraDestinatario),
        ("CC", _ccDestinatario),
        ("Cantidad de Líneas", _lines.Count.ToString(CultureInfo.InvariantCulture)),
        ("Sub-Total Detalle", _lblSubtotalDet.Text),
        ("Sub-Total Moneda", _lblTotalOrigen.Text),
        ("Total CLP", _lblTotalPesos.Text)
    ];

    private PedidoImportacion BuildDraftPedidoFromUi()
    {
        _grid.EndEdit();
        decimal valA1 = DomainNormalizer.ParseFlexibleDecimal(_txtValA1.Text);
        decimal valA2 = DomainNormalizer.ParseFlexibleDecimal(_txtValA2.Text);
        decimal valA3 = DomainNormalizer.ParseFlexibleDecimal(_txtValA3.Text);
        decimal valA4 = DomainNormalizer.ParseFlexibleDecimal(_txtValA4.Text);
        decimal tasaDkk = DomainNormalizer.ParseFlexibleDecimal(_txtTasaDkk.Text);
        decimal tasaEur = DomainNormalizer.ParseFlexibleDecimal(_txtTasaEur.Text);
        decimal tasaClp = DomainNormalizer.ParseFlexibleDecimal(_txtTasaClp.Text);
        PedidoTotalesCalculo calc = ImportacionCalculator.CalcularTotales(_lines, valA1, valA2, valA3, valA4, tasaDkk, tasaEur, tasaClp);

        PlantaCodigo planta = _cbPlanta.SelectedItem is PlantaCodigo p ? p : PlantaCodigo.PE;
        TipoTramite tramite = _cbTramite.SelectedItem is TipoTramite t ? t : TipoTramite.Repuesto;
        MonedaCodigo moneda = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;

        return new PedidoImportacion
        {
            IdPedido = string.IsNullOrWhiteSpace(_txtIdPedido.Text) ? $"{planta}-BORRADOR" : _txtIdPedido.Text.Trim(),
            Planta = planta,
            FechaPedido = DateOnly.FromDateTime(_dtpFecha.Value),
            EstadoPedido = _rbNuevo.Checked ? EstadoPedido.Activo : _loadedEstadoPedido,
            Tramite = tramite,
            AsuntoProveedor = _txtProveedor.Text.Trim(),
            MonedaPrincipal = moneda,
            Subtotal = calc.SubtotalDetalle,
            DescCostoA1 = _txtDescA1.Text.Trim(),
            ValorCostoA1 = valA1,
            DescCostoA2 = _txtDescA2.Text.Trim(),
            ValorCostoA2 = valA2,
            DescCostoA3 = _txtDescA3.Text.Trim(),
            ValorCostoA3 = valA3,
            DescCostoA4 = _txtDescA4.Text.Trim(),
            ValorCostoA4 = valA4,
            Total = calc.TotalMonedaOrigen,
            TasaDkkLibraUsd = tasaDkk,
            TasaUsdEuro = tasaEur,
            TasaClp = tasaClp,
            TotalPesos = calc.TotalPesos,
            NumeroPedidoSap = _txtPedidoSap.Text.Trim(),
            DeRemitentes = _deRemitentes.Trim(),
            ParaDestinatario = _paraDestinatario.Trim(),
            CcDestinatario = _ccDestinatario.Trim(),
            Detalles = [.. _lines]
        };
    }

    private async Task PreviewDraftPedidoAsync()
    {
        PedidoImportacion draft = BuildDraftPedidoFromUi();
        _plantasCache = await _app.GetPlantasConfigAsync();
        PlantaConfiguracion cfg = _plantasCache.FirstOrDefault(p => p.Planta == draft.Planta) ?? new PlantaConfiguracion { Planta = draft.Planta };
        DirectPrintService.ShowPrintPreviewPedido(this, draft, cfg);
    }

    private void PreviewDraftFicha()
    {
        PedidoImportacion draft = BuildDraftPedidoFromUi();
        PlantaConfiguracion cfg = _plantasCache.FirstOrDefault(p => p.Planta == draft.Planta) ?? new PlantaConfiguracion { Planta = draft.Planta };
        using Forms.EntityPreviewDialog dlg = new(
            $"Ficha de Solicitud {draft.IdPedido} ({draft.Planta})",
            string.IsNullOrWhiteSpace(draft.AsuntoProveedor) ? "Borrador en edición" : draft.AsuntoProveedor,
            BuildCurrentOrderSummaryFields(),
            _grid,
            () => DirectPrintService.CreatePedidoPrintDocument(draft, cfg));
        dlg.ShowDialog(this);
    }

    private Task PrintPedidoAsync() => PrintPedidoAsync(directPrint: false);

    private async Task<PedidoImportacion?> EnsureCurrentOrderPersistedOrLoadAsync()
    {
        if (_rbNuevo.Checked)
        {
            if (!_session.HasPermission(PermisoSistema.CrearPedidos))
            {
                throw new UnauthorizedAccessException("Debe guardar o contar con permiso CrearPedidos para emitir el documento.");
            }

            return await SavePedidoAsync(showConfirmation: false);
        }

        if (_isDirty && CanWriteCurrentOrder())
        {
            return await SavePedidoAsync(showConfirmation: false);
        }

        string id = _txtIdPedido.Text.Trim();
        return string.IsNullOrEmpty(id) ? null : await _app.GetPedidoCompletoAsync(id);
    }

    private async Task PrintPedidoAsync(bool directPrint)
    {
        PedidoImportacion? ped = await EnsureCurrentOrderPersistedOrLoadAsync();
        if (ped is null) return;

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
        PedidoImportacion? ped = await EnsureCurrentOrderPersistedOrLoadAsync();
        if (ped is null) return;

        await RunExportDialogAsync(
            asPdf ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx",
            asPdf ? "pdf" : "xlsx",
            $"{ped.IdPedido}_{ped.AsuntoProveedor}",
            _settings,
            _settingsStore,
            async filePath => await Task.Run(() => _app.ExportPedidoAsync(ped.IdPedido, filePath, asPdf)));
    }

    private async Task AnularPedidoAsync()
    {
        if (!_rbEditar.Checked || string.IsNullOrWhiteSpace(_txtIdPedido.Text)) return;
        string id = _txtIdPedido.Text.Trim();
        if (MessageBox.Show(this, $"¿Está seguro de ANULAR la solicitud {id}?", "Confirmar Anulación", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        await _app.AnularPedidoAsync(id);
        _isDirty = false;
        await SwitchToEditModeAsync();
    }

    private async Task DeletePedidoAsync()
    {
        if (!_rbEditar.Checked || string.IsNullOrWhiteSpace(_txtIdPedido.Text)) return;
        string id = _txtIdPedido.Text.Trim();
        if (MessageBox.Show(this, $"¿Eliminar permanentemente la solicitud {id}?\n(Bloqueado automáticamente si existen ingresos en bodega)", "Confirmar Eliminación", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        await _app.DeletePedidoControladoAsync(id);
        _isDirty = false;
        await SwitchToEditModeAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _totalPesosFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
