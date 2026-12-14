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

namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Módulo 2: Solicitudes de cotización a proveedores con anexos, exportación y traspaso directo a pedido.</summary>
public sealed class CotizacionesTab : TabControlBase
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly INavigationBridge _nav;
    private readonly AppSettings? _settings;
    private readonly IAppSettingsStore? _settingsStore;

    private readonly ComboBox _cbCotizaciones;
    private readonly TextBox _txtNumero;
    private readonly DateTimePicker _dtpFecha;
    private readonly TextBox _txtProveedor;
    private readonly TextBox _txtDireccion;
    private readonly TextBox _txtContacto;
    private readonly TextBox _txtCorreo;
    private readonly TextBox _txtFono;
    private readonly TextBox _txtObservacion;
    private readonly DoubleBufferedDataGridView _grid;

    private readonly Button _btnNueva;
    private readonly Button _btnAgregarCatalogo;
    private readonly Button _btnAgregarNuevo;
    private readonly Button _btnAdjuntarAnexo;
    private readonly Button _btnQuitarLinea;
    private readonly Button _btnGuardar;
    private readonly Button _btnEliminar;
    private readonly Button _btnExcel;
    private readonly Button _btnPdf;
    private readonly Button _btnPasarAPedido;

    private List<DetalleCotizacion> _lines = [];
    private int _editingCotId;
    private bool _suppressLoad;
    private bool _isDirty;

    public CotizacionesTab(ImportacionesAppService app, AuthSessionService session, INavigationBridge nav, AppSettings? settings = null, IAppSettingsStore? settingsStore = null)
    {
        _app = app;
        _session = session;
        _nav = nav;
        _settings = settings;
        _settingsStore = settingsStore;

        TableLayoutPanel root = new() { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Cabecera
        Panel hdrCard = AppTheme.CreateCard("DATOS DE LA COTIZACIÓN");
        hdrCard.Dock = DockStyle.Fill;
        hdrCard.AutoSize = true;
        hdrCard.Margin = new Padding(0, 0, 0, 6);

        TableLayoutPanel form = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 6, RowCount = 3 };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 102));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));

        _cbCotizaciones = AppTheme.CreateComboBox(180); _cbCotizaciones.Dock = DockStyle.Fill;
        _cbCotizaciones.SelectedIndexChanged += (_, _) => { if (!_suppressLoad) RunSafe(LoadSelectedQuoteAsync); };
        _txtNumero = AppTheme.CreateTextBox(120); _txtNumero.ReadOnly = true; _txtNumero.Dock = DockStyle.Fill;
        _dtpFecha = new DateTimePicker { Format = DateTimePickerFormat.Short, Font = AppTheme.FontBody, Dock = DockStyle.Fill };
        _dtpFecha.ValueChanged += (_, _) => MarkDirty();
        _txtProveedor = AppTheme.CreateTextBox(200, "Nombre Proveedor"); _txtProveedor.Dock = DockStyle.Fill; _txtProveedor.TextChanged += (_, _) => MarkDirty();
        _txtDireccion = AppTheme.CreateTextBox(200, "Ciudad / País / Dirección"); _txtDireccion.Dock = DockStyle.Fill; _txtDireccion.TextChanged += (_, _) => MarkDirty();
        _txtContacto = AppTheme.CreateTextBox(200, "Persona contacto"); _txtContacto.Dock = DockStyle.Fill; _txtContacto.TextChanged += (_, _) => MarkDirty();
        _txtCorreo = AppTheme.CreateTextBox(200, "correo@proveedor.com"); _txtCorreo.Dock = DockStyle.Fill; _txtCorreo.TextChanged += (_, _) => MarkDirty();
        _txtFono = AppTheme.CreateTextBox(200, "Fono / Fax"); _txtFono.Dock = DockStyle.Fill; _txtFono.TextChanged += (_, _) => MarkDirty();
        _txtObservacion = AppTheme.CreateTextBox(300, "Observaciones para el proveedor"); _txtObservacion.Dock = DockStyle.Fill; _txtObservacion.TextChanged += (_, _) => MarkDirty();

        AddField(form, 0, 0, "Existente :", _cbCotizaciones);
        AddField(form, 2, 0, "Cotización N° :", _txtNumero);
        AddField(form, 4, 0, "Fecha :", _dtpFecha);
        AddField(form, 0, 1, "Proveedor :", _txtProveedor);
        AddField(form, 2, 1, "Dirección :", _txtDireccion);
        AddField(form, 4, 1, "Contacto :", _txtContacto);
        AddField(form, 0, 2, "Correo :", _txtCorreo);
        AddField(form, 2, 2, "Fono / Fax :", _txtFono);
        AddField(form, 4, 2, "Observación :", _txtObservacion);
        hdrCard.Controls.Add(form);
        form.BringToFront();

        // Barra herramientas líneas
        Panel lineBarCard = AppTheme.CreateCard();
        lineBarCard.Dock = DockStyle.Fill;
        lineBarCard.AutoSize = true;
        lineBarCard.Margin = new Padding(0, 0, 0, 6);
        FlowLayoutPanel fBar = new() { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        _btnNueva = AppTheme.CreateButton("Nueva Cotización", IconKind.Plus, ButtonVariant.Primary, (_, _) => RunSafe(ConfirmAndStartNewQuoteAsync, _btnNueva), "Limpiar formulario y preparar nueva cotización", ToolTipControl, height: 30);
        _btnAgregarCatalogo = AppTheme.CreateButton("Agregar Ítem", IconKind.Search, ButtonVariant.Secondary, (_, _) => AddFromPicker(), "Buscar repuestos en maestro ITEM", ToolTipControl, height: 30);
        _btnAgregarNuevo = AppTheme.CreateButton("Nuevo Ítem", IconKind.Plus, ButtonVariant.Success, (_, _) => AddNewManualItem(), "Crear nuevo repuesto y añadir a cotización", ToolTipControl, height: 30);
        _btnAdjuntarAnexo = AppTheme.CreateButton("Adjuntar Anexo", IconKind.Link, ButtonVariant.Secondary, (_, _) => AttachFile(), "Asociar plano o imagen anexo a la línea", ToolTipControl, height: 30);
        _btnQuitarLinea = AppTheme.CreateButton("Quitar Línea", IconKind.Trash, ButtonVariant.Danger, (_, _) => RemoveSelectedLines(), "Eliminar línea seleccionada", ToolTipControl, height: 30);
        fBar.Controls.AddRange([_btnNueva, _btnAgregarCatalogo, _btnAgregarNuevo, _btnAdjuntarAnexo, _btnQuitarLinea]);
        lineBarCard.Controls.Add(fBar);

        // Grilla editable
        Panel gridCard = AppTheme.CreateCard("DETALLE DE REPUESTOS A COTIZAR (Edite cualquier columna en grilla o clic derecho para modificar / reordenar)");
        gridCard.Dock = DockStyle.Fill;
        _grid = new DoubleBufferedDataGridView { Dock = DockStyle.Fill };
        AppTheme.StyleGrid(_grid, readOnly: false);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Posicion", HeaderText = "N°", Width = 48, ReadOnly = false, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CodSap", HeaderText = "Cod. SAP", Width = 120, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CodProveedor", HeaderText = "Cod. Proveedor", Width = 135, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Descripcion", HeaderText = "Descripción Repuesto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 220, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Cantidad", HeaderText = "Cantidad", Width = 95, ReadOnly = false, DefaultCellStyle = new DataGridViewCellStyle { Format = "0.###", Alignment = DataGridViewContentAlignment.MiddleRight } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "NombreAnexo", HeaderText = "Nombre Anexo", Width = 150, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "RutaAnexo", HeaderText = "Ruta Anexo", Width = 210, ReadOnly = true });
        _grid.CellEndEdit += (_, e) => OnQuoteCellEndEdit(e);
        _grid.DataError += (_, e) =>
        {
            e.ThrowException = false;
            MessageBox.Show(this, "Ingrese un valor válido en la celda (ej: N° entero o Cantidad numérica).", "Error de Formato", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        };
        gridCard.Controls.Add(_grid);
        _grid.BringToFront();

        // Barra inferior acciones
        Panel bottomCard = AppTheme.CreateCard();
        bottomCard.Dock = DockStyle.Fill;
        bottomCard.AutoSize = true;
        bottomCard.Margin = new Padding(0, 6, 0, 0);

        FlowLayoutPanel fBot = new() { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        _btnGuardar = AppTheme.CreateButton("Guardar Cotización", IconKind.Save, ButtonVariant.Success, (_, _) => RunSafe(() => SaveQuoteAsync(), _btnGuardar), "Guardar cotización en SQLite WAL v3", ToolTipControl);
        Button btnImprimir = AppTheme.CreateButton("Imprimir", IconKind.Print, ButtonVariant.Secondary, (_, _) => PrintCotizacion(directPrint: (ModifierKeys & Keys.Shift) == Keys.Shift), "Vista previa (o Shift+Clic para imprimir directo)", ToolTipControl);
        _btnExcel = AppTheme.CreateButton("Exportar Excel", IconKind.Excel, ButtonVariant.Primary, (_, _) => RunSafe(() => ExportQuoteAsync(false), _btnExcel), "Exportar a Plantilla Cotización (.xlsx)", ToolTipControl);
        _btnPdf = AppTheme.CreateButton("Exportar PDF", IconKind.Pdf, ButtonVariant.Danger, (_, _) => RunSafe(() => ExportQuoteAsync(true), _btnPdf), "Exportar cotización a PDF", ToolTipControl);
        _btnEliminar = AppTheme.CreateButton("Eliminar", IconKind.Trash, ButtonVariant.Warning, (_, _) => RunSafe(DeleteQuoteAsync, _btnEliminar), "Eliminar cotización seleccionada", ToolTipControl);
        _btnPasarAPedido = AppTheme.CreateButton("Pasar a Nuevo Pedido", IconKind.Move, ButtonVariant.Gold, (_, _) => TransferToNewOrder(), "Cargar ítems y proveedor en Nueva Solicitud de Importación", ToolTipControl);
        fBot.Controls.AddRange([_btnGuardar, btnImprimir, _btnExcel, _btnPdf, _btnEliminar, _btnPasarAPedido]);
        bottomCard.Controls.Add(fBot);

        ContextMenuHelper.AttachGridMenu(
            _grid,
            this,
            () => $"Cotización N° {_txtNumero.Text}",
            () => $"Proveedor: {_txtProveedor.Text.Trim()} · {_lines.Count} ítems",
            customDocFactory: () => DirectPrintService.CreateCotizacionPrintDocument(BuildCurrentQuoteModel()),
            onRefresh: () => RunSafe(ActivateAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Subir Fila (↑)", IconKind.ArrowUp, () => MoveSelectedLine(-1), () => _session.HasPermission(PermisoSistema.GestionarCotizaciones) && GetSelectedLineIndex() > 0),
                new ContextMenuEntry("Bajar Fila (↓)", IconKind.ArrowDown, () => MoveSelectedLine(1), () => _session.HasPermission(PermisoSistema.GestionarCotizaciones) && GetSelectedLineIndex() >= 0 && GetSelectedLineIndex() < _lines.Count - 1),
                new ContextMenuEntry("Duplicar Línea", IconKind.Copy, DuplicateSelectedLine, () => _session.HasPermission(PermisoSistema.GestionarCotizaciones) && _grid.CurrentRow?.DataBoundItem is DetalleCotizacion),
                new ContextMenuEntry("Agregar Ítem del Catálogo...", IconKind.Search, AddFromPicker, () => _session.HasPermission(PermisoSistema.GestionarCotizaciones), SeparatorBefore: true),
                new ContextMenuEntry("Nuevo Ítem Maestro...", IconKind.Plus, AddNewManualItem, () => _session.HasPermission(PermisoSistema.GestionarCotizaciones)),
                new ContextMenuEntry("Adjuntar Archivo Anexo...", IconKind.Link, AttachFile, () => _session.HasPermission(PermisoSistema.GestionarCotizaciones) && _grid.CurrentRow?.DataBoundItem is DetalleCotizacion),
                new ContextMenuEntry("Quitar Línea(s) Seleccionada(s)", IconKind.Trash, RemoveSelectedLines, () => _session.HasPermission(PermisoSistema.GestionarCotizaciones) && _grid.SelectedRows.Count > 0),
                new ContextMenuEntry("Nueva Cotización", IconKind.Plus, () => RunSafe(ConfirmAndStartNewQuoteAsync, _btnNueva), () => _session.HasPermission(PermisoSistema.GestionarCotizaciones), SeparatorBefore: true),
                new ContextMenuEntry("Guardar Cotización", IconKind.Save, () => RunSafe(() => SaveQuoteAsync(), _btnGuardar), () => _session.HasPermission(PermisoSistema.GestionarCotizaciones)),
                new ContextMenuEntry("Eliminar Cotización", IconKind.Trash, () => RunSafe(DeleteQuoteAsync, _btnEliminar), () => _editingCotId > 0 && _session.HasPermission(PermisoSistema.GestionarCotizaciones)),
                new ContextMenuEntry("Previsualizar Cotización Oficial...", IconKind.Order, () => PrintCotizacion(directPrint: false), SeparatorBefore: true),
                new ContextMenuEntry("Imprimir Cotización Directo...", IconKind.Print, () => PrintCotizacion(directPrint: true)),
                new ContextMenuEntry("Exportar Excel", IconKind.Excel, () => RunSafe(() => ExportQuoteAsync(false), _btnExcel)),
                new ContextMenuEntry("Exportar PDF", IconKind.Pdf, () => RunSafe(() => ExportQuoteAsync(true), _btnPdf)),
                new ContextMenuEntry("Pasar a Nuevo Pedido PE/TE", IconKind.Move, TransferToNewOrder, () => _lines.Count > 0 && _session.HasPermission(PermisoSistema.CrearPedidos))
            ]);

        ContextMenuHelper.AttachContainerMenu(
            hdrCard,
            this,
            "Ficha de Cotización a Proveedor",
            () => $"Cotización N° {_txtNumero.Text} · {_txtProveedor.Text.Trim()}",
            () =>
            [
                ("Cotización N°", _txtNumero.Text),
                ("Fecha", _dtpFecha.Value.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture)),
                ("Proveedor", _txtProveedor.Text.Trim()),
                ("Dirección", _txtDireccion.Text.Trim()),
                ("Contacto", _txtContacto.Text.Trim()),
                ("Correo", _txtCorreo.Text.Trim()),
                ("Fono / Fax", _txtFono.Text.Trim()),
                ("Observación", _txtObservacion.Text.Trim()),
                ("Ítems en Cotización", _lines.Count.ToString(CultureInfo.InvariantCulture))
            ],
            () => DirectPrintService.CreateCotizacionPrintDocument(BuildCurrentQuoteModel()),
            new ContextMenuEntry("Nueva Cotización", IconKind.Plus, () => RunSafe(ConfirmAndStartNewQuoteAsync, _btnNueva), () => _session.HasPermission(PermisoSistema.GestionarCotizaciones)),
            new ContextMenuEntry("Guardar Cotización", IconKind.Save, () => RunSafe(() => SaveQuoteAsync(), _btnGuardar), () => _session.HasPermission(PermisoSistema.GestionarCotizaciones)),
            new ContextMenuEntry("Eliminar Cotización", IconKind.Trash, () => RunSafe(DeleteQuoteAsync, _btnEliminar), () => _editingCotId > 0 && _session.HasPermission(PermisoSistema.GestionarCotizaciones)));

        root.Controls.Add(hdrCard, 0, 0);
        root.Controls.Add(lineBarCard, 0, 1);
        root.Controls.Add(gridCard, 0, 2);
        root.Controls.Add(bottomCard, 0, 3);
        Controls.Add(root);
    }

    private static void AddField(TableLayoutPanel tbl, int col, int row, string label, Control ctrl)
    {
        tbl.Controls.Add(new Label { Text = label, Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill }, col, row);
        tbl.Controls.Add(ctrl, col + 1, row);
    }

    private void MarkDirty()
    {
        if (!_suppressLoad) _isDirty = true;
    }

    private bool ConfirmDiscardIfDirty()
    {
        if (!_isDirty || !_session.HasPermission(PermisoSistema.GestionarCotizaciones) || !ShouldPromptInteractiveDirty()) return true;
        return MessageBox.Show(
            this,
            "Hay cambios sin guardar en la cotización actual.\n¿Desea descartarlos?",
            "Cambios Sin Guardar",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question) == DialogResult.Yes;
    }

    public override bool CanLeaveTab() => ConfirmDiscardIfDirty();

    public override void RefreshPermissions()
    {
        bool canQuote = _session.HasPermission(PermisoSistema.GestionarCotizaciones);
        _dtpFecha.Enabled = canQuote;
        foreach (TextBox tb in new[] { _txtProveedor, _txtDireccion, _txtContacto, _txtCorreo, _txtFono, _txtObservacion })
        {
            tb.ReadOnly = !canQuote;
        }

        foreach (DataGridViewColumn col in _grid.Columns)
        {
            col.ReadOnly = col.DataPropertyName == "RutaAnexo" || !canQuote;
        }

        _btnNueva.Enabled = canQuote;
        _btnAgregarCatalogo.Enabled = canQuote;
        _btnAgregarNuevo.Enabled = canQuote;
        _btnAdjuntarAnexo.Enabled = canQuote;
        _btnQuitarLinea.Enabled = canQuote;
        _btnGuardar.Enabled = canQuote;
        _btnEliminar.Enabled = canQuote && _editingCotId > 0;
        _btnPasarAPedido.Enabled = _lines.Count > 0 && _session.HasPermission(PermisoSistema.CrearPedidos);
    }

    public override async Task ActivateAsync()
    {
        RefreshPermissions();
        await RefreshComboAsync(_editingCotId > 0 ? _editingCotId : null);
        if (_editingCotId == 0 && _session.HasPermission(PermisoSistema.GestionarCotizaciones))
        {
            if (!_isDirty)
            {
                await StartNewQuoteAsync();
            }
        }
        else if (!_session.HasPermission(PermisoSistema.GestionarCotizaciones))
        {
            if (_cbCotizaciones.Items.Count > 1)
            {
                _suppressLoad = true;
                _cbCotizaciones.SelectedIndex = 1;
                _suppressLoad = false;
                await LoadSelectedQuoteAsync();
            }
            else
            {
                _txtNumero.Text = "Solo lectura";
                _lines = [];
                RebindLines();
            }
        }
    }

    public async Task AppendItemsAsync(IReadOnlyList<ItemTransferenciaPedido> items)
    {
        if (!_session.HasPermission(PermisoSistema.GestionarCotizaciones))
        {
            throw new UnauthorizedAccessException("Su perfil no permite gestionar cotizaciones.");
        }

        if (_editingCotId > 0 || _isDirty)
        {
            if (!ConfirmDiscardIfDirty()) return;
            await StartNewQuoteAsync();
        }

        int added = 0;
        foreach (ItemTransferenciaPedido s in items)
        {
            if (_lines.Any(l => l.IdItem == s.IdItem)) continue;
            _lines.Add(new DetalleCotizacion
            {
                IdItem = s.IdItem,
                Posicion = _lines.Count + 1,
                CodSap = s.CodSap,
                CodProveedor = s.CodProveedor,
                Descripcion = s.Descripcion,
                Cantidad = s.Cantidad > 0m ? s.Cantidad : 1m
            });
            added++;
        }

        RebindLines();
        if (added > 0) _isDirty = true;
        SetStatus($"Se agregaron {added} repuestos a la nueva cotización.");
    }

    private async Task RefreshComboAsync(int? selectId = null)
    {
        _suppressLoad = true;
        try
        {
            IReadOnlyList<Cotizacion> list = await _app.GetCotizacionesAsync();
            var items = list.Select(c => new { c.IdCotizacion, Display = $"#{c.IdCotizacion} — {c.Proveedor} ({c.FechaCotizacion:dd-MM-yyyy})" }).ToList();
            items.Insert(0, new { IdCotizacion = 0, Display = "(Nueva Cotización)" });
            _cbCotizaciones.DataSource = items;
            _cbCotizaciones.DisplayMember = "Display";
            _cbCotizaciones.ValueMember = "IdCotizacion";
            _cbCotizaciones.SelectedValue = selectId ?? 0;
        }
        finally
        {
            _suppressLoad = false;
        }
    }

    private async Task ConfirmAndStartNewQuoteAsync()
    {
        if (!ConfirmDiscardIfDirty()) return;
        await StartNewQuoteAsync();
    }

    private async Task StartNewQuoteAsync()
    {
        if (!_session.HasPermission(PermisoSistema.GestionarCotizaciones))
        {
            return;
        }

        _editingCotId = 0;
        int nextId = await _app.GetNextCotizacionIdAsync();
        _suppressLoad = true;
        try
        {
            if (_cbCotizaciones.DataSource is not null && _cbCotizaciones.Items.Count > 0)
            {
                _cbCotizaciones.SelectedValue = 0;
            }

            _txtNumero.Text = nextId.ToString(CultureInfo.InvariantCulture);
            _dtpFecha.Value = DateTime.Today;
            _txtProveedor.Clear();
            _txtDireccion.Clear();
            _txtContacto.Clear();
            _txtCorreo.Clear();
            _txtFono.Clear();
            _txtObservacion.Clear();
            _lines = [];
            RebindLines();
            _isDirty = false;
        }
        finally
        {
            _suppressLoad = false;
        }

        RefreshPermissions();
    }

    private async Task LoadSelectedQuoteAsync()
    {
        if (_cbCotizaciones.SelectedValue is not int id || id <= 0)
        {
            await StartNewQuoteAsync();
            return;
        }

        Cotizacion? cot = await _app.GetCotizacionCompletaAsync(id);
        if (cot is null) return;

        _suppressLoad = true;
        try
        {
            _editingCotId = cot.IdCotizacion;
            _txtNumero.Text = cot.IdCotizacion.ToString(CultureInfo.InvariantCulture);
            _dtpFecha.Value = cot.FechaCotizacion.ToDateTime(TimeOnly.MinValue);
            _txtProveedor.Text = cot.Proveedor;
            _txtDireccion.Text = cot.Direccion;
            _txtContacto.Text = cot.Contacto;
            _txtCorreo.Text = cot.CorreoContacto;
            _txtFono.Text = cot.FonoFaxContacto;
            _txtObservacion.Text = cot.Observacion;
            _lines = [.. cot.Detalles];
            RebindLines();
            _isDirty = false;
        }
        finally
        {
            _suppressLoad = false;
        }

        RefreshPermissions();
    }

    private void AddFromPicker()
    {
        using ItemPickerDialog dlg = new(_app, _session);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        foreach (RepuestoItem it in dlg.SelectedItems)
        {
            if (_lines.Any(l => l.IdItem == it.IdItem)) continue;
            _lines.Add(new DetalleCotizacion
            {
                IdItem = it.IdItem,
                Posicion = _lines.Count + 1,
                CodSap = it.CodSap,
                CodProveedor = it.CodProveedor,
                Descripcion = it.Descripcion,
                Cantidad = 1m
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
        _lines.Add(new DetalleCotizacion
        {
            IdItem = it.IdItem,
            Posicion = _lines.Count + 1,
            CodSap = it.CodSap,
            CodProveedor = it.CodProveedor,
            Descripcion = it.Descripcion,
            Cantidad = 1m
        });
        RebindLines();
        _isDirty = true;
    }

    private void AttachFile()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DetalleCotizacion det) return;
        using OpenFileDialog ofd = new()
        {
            Title = "Seleccionar Archivo Anexo (Plano / Imagen / PDF)",
            Filter = "Documentos e Imágenes (*.pdf;*.png;*.jpg;*.bmp;*.doc;*.docx)|*.pdf;*.png;*.jpg;*.bmp;*.doc;*.docx|Todos (*.*)|*.*"
        };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        det.RutaAnexo = ofd.FileName;
        if (string.IsNullOrWhiteSpace(det.NombreAnexo))
        {
            det.NombreAnexo = Path.GetFileNameWithoutExtension(ofd.FileName);
        }

        RebindLines();
        _isDirty = true;
    }

    private void OnQuoteCellEndEdit(DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _lines.Count) return;
        DetalleCotizacion edited = _lines[e.RowIndex];
        edited.Cantidad = Math.Round(Math.Max(0m, edited.Cantidad), 3, MidpointRounding.AwayFromZero);

        if (e.ColumnIndex == 0)
        {
            int targetIdx = Math.Clamp(edited.Posicion - 1, 0, _lines.Count - 1);
            if (targetIdx != e.RowIndex)
            {
                _lines.RemoveAt(e.RowIndex);
                _lines.Insert(targetIdx, edited);
                BeginInvoke(() => RebindLines(targetIdx));
                MarkDirty();
                return;
            }

            edited.Posicion = e.RowIndex + 1;
        }

        _grid.Refresh();
        MarkDirty();
    }

    private int GetSelectedLineIndex()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DetalleCotizacion det) return -1;
        return _lines.IndexOf(det);
    }

    private void MoveSelectedLine(int delta)
    {
        int idx = GetSelectedLineIndex();
        if (idx < 0) return;
        int target = idx + delta;
        if (target < 0 || target >= _lines.Count) return;

        (_lines[idx], _lines[target]) = (_lines[target], _lines[idx]);
        RebindLines(target);
        _isDirty = true;
    }

    private void DuplicateSelectedLine()
    {
        int idx = GetSelectedLineIndex();
        if (idx < 0 || idx >= _lines.Count) return;
        DetalleCotizacion orig = _lines[idx];
        _lines.Insert(idx + 1, new DetalleCotizacion
        {
            IdCotizacion = orig.IdCotizacion,
            IdItem = orig.IdItem,
            Posicion = idx + 2,
            CodSap = orig.CodSap,
            CodProveedor = orig.CodProveedor,
            Descripcion = orig.Descripcion,
            Cantidad = orig.Cantidad,
            NombreAnexo = orig.NombreAnexo,
            RutaAnexo = orig.RutaAnexo
        });
        RebindLines(idx + 1);
        _isDirty = true;
    }

    private void RemoveSelectedLines()
    {
        List<DetalleCotizacion> sel = [];
        foreach (DataGridViewRow row in _grid.SelectedRows)
        {
            if (row.DataBoundItem is DetalleCotizacion det)
            {
                sel.Add(det);
            }
        }

        foreach (DetalleCotizacion det in sel)
        {
            _lines.Remove(det);
        }

        RebindLines();
        if (sel.Count > 0) _isDirty = true;
    }

    private void RebindLines(int selectRowIndex = -1)
    {
        for (int i = 0; i < _lines.Count; i++)
        {
            _lines[i].Posicion = i + 1;
        }

        _grid.DataSource = null;
        _grid.DataSource = _lines.ToList();
        if (selectRowIndex >= 0 && selectRowIndex < _grid.Rows.Count)
        {
            _grid.ClearSelection();
            _grid.Rows[selectRowIndex].Selected = true;
            _grid.CurrentCell = _grid.Rows[selectRowIndex].Cells[0];
        }

        _btnPasarAPedido.Enabled = _lines.Count > 0 && _session.HasPermission(PermisoSistema.CrearPedidos);
    }

    private Cotizacion BuildCurrentQuoteModel()
    {
        _grid.EndEdit();
        return new Cotizacion
        {
            IdCotizacion = int.TryParse(_txtNumero.Text, out int num) ? num : _editingCotId,
            FechaCotizacion = DateOnly.FromDateTime(_dtpFecha.Value),
            Proveedor = _txtProveedor.Text.Trim(),
            Direccion = _txtDireccion.Text.Trim(),
            Contacto = _txtContacto.Text.Trim(),
            CorreoContacto = _txtCorreo.Text.Trim(),
            FonoFaxContacto = _txtFono.Text.Trim(),
            Observacion = _txtObservacion.Text.Trim(),
            Detalles = [.. _lines]
        };
    }

    private void PrintCotizacion(bool directPrint)
    {
        Cotizacion model = BuildCurrentQuoteModel();
        if (directPrint)
        {
            DirectPrintService.PrintCotizacionDirect(this, model);
        }
        else
        {
            DirectPrintService.ShowPrintPreviewCotizacion(this, model);
        }
    }

    private async Task<Cotizacion?> SaveQuoteAsync(bool showConfirmation = true)
    {
        Cotizacion cot = BuildCurrentQuoteModel();
        if (string.IsNullOrWhiteSpace(cot.Proveedor))
        {
            throw new ArgumentException("Debe ingresar el nombre del Proveedor para la cotización.");
        }

        if (cot.Detalles.Count == 0)
        {
            throw new ArgumentException("Debe agregar al menos un repuesto a la cotización.");
        }

        foreach (DetalleCotizacion d in cot.Detalles)
        {
            if (d.Cantidad <= 0m)
            {
                throw new ArgumentException($"La cantidad del ítem {d.CodSap} debe ser mayor a cero.");
            }
        }

        cot.IdCotizacion = _editingCotId;
        Cotizacion saved = await _app.SaveCotizacionAsync(cot);
        _editingCotId = saved.IdCotizacion;
        _isDirty = false;
        _txtNumero.Text = saved.IdCotizacion.ToString(CultureInfo.InvariantCulture);
        await RefreshComboAsync(saved.IdCotizacion);
        RefreshPermissions();
        if (showConfirmation)
        {
            MessageBox.Show(this, $"Cotización N° {saved.IdCotizacion} guardada correctamente.", "Cotización", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        return saved;
    }

    private async Task ExportQuoteAsync(bool asPdf)
    {
        if ((_editingCotId <= 0 || _isDirty) && _session.HasPermission(PermisoSistema.GestionarCotizaciones))
        {
            await SaveQuoteAsync(showConfirmation: false);
        }

        if (_editingCotId <= 0)
        {
            MessageBox.Show(this, "No hay ninguna cotización seleccionada para exportar.", "Exportación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int idCot = _editingCotId;
        string prov = _txtProveedor.Text.Trim();
        await RunExportDialogAsync(
            asPdf ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx",
            asPdf ? "pdf" : "xlsx",
            $"Cotizacion_{idCot}_{prov}",
            _settings,
            _settingsStore,
            filePath => Task.Run(() => _app.ExportCotizacionAsync(idCot, filePath, asPdf)));
    }

    private async Task DeleteQuoteAsync()
    {
        if (_editingCotId <= 0) return;
        if (MessageBox.Show(this, $"¿Eliminar la cotización N° {_editingCotId}?", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        await _app.DeleteCotizacionAsync(_editingCotId);
        _editingCotId = 0;
        _isDirty = false;
        await ActivateAsync();
    }

    private void TransferToNewOrder()
    {
        if (_lines.Count == 0)
        {
            MessageBox.Show(this, "No hay ítems en la cotización para transferir.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        List<ItemTransferenciaPedido> items = [.. _lines.Select(l => new ItemTransferenciaPedido
        {
            IdItem = l.IdItem,
            CodSap = l.CodSap,
            CodProveedor = l.CodProveedor,
            Descripcion = l.Descripcion,
            Cantidad = l.Cantidad
        })];
        _nav.SendItemsToNewOrder(items, _txtProveedor.Text.Trim());
    }
}
