using System.Globalization;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Forms;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Printing;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Módulo 4: Control de recepciones en bodega, asignación de N° Pedido SAP e ingresos parciales/totales.</summary>
public sealed class RecepcionesTab : TabControlBase
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly AppSettings _settings;
    private readonly IAppSettingsStore? _settingsStore;

    private readonly ComboBox _cbPlanta;
    private readonly TextBox _txtFiltro;
    private readonly ComboBox _cbPedidos;
    private readonly Label _lblInfoPedido;
    private readonly TextBox _txtNumeroSap;
    private readonly DoubleBufferedDataGridView _grid;

    private readonly Button _btnFiltrar;
    private readonly Button _btnGuardarSap;
    private readonly Button _btnIngreso;
    private readonly Button _btnRecibido;
    private readonly Button _btnPendiente;
    private readonly Button _btnExcel;

    private List<PedidoImportacion> _pedidos = [];
    private PedidoImportacion? _currentPedido;
    private bool _suppressReload;

    public RecepcionesTab(ImportacionesAppService app, AuthSessionService session, AppSettings settings, IAppSettingsStore? settingsStore = null)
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

        // 1. Selección y filtro de solicitudes
        Panel topCard = AppTheme.CreateCard("SELECCIÓN DE SOLICITUD DE IMPORTACIÓN A RECEPCIONAR");
        topCard.Dock = DockStyle.Fill;
        topCard.AutoSize = true;
        topCard.Margin = new Padding(0, 0, 0, 6);

        FlowLayoutPanel f1 = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        f1.Controls.Add(new Label { Text = "Planta :", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(0, 7, 4, 0) });
        _cbPlanta = AppTheme.CreateComboBox(95);
        _cbPlanta.Items.AddRange(["Todas", "PE", "TE"]);
        _cbPlanta.SelectedIndex = 0;
        _cbPlanta.SelectedIndexChanged += (_, _) => { if (!_suppressReload) RunSafe(() => LoadOrdersListAsync()); };
        f1.Controls.Add(_cbPlanta);

        f1.Controls.Add(new Label { Text = "Buscar :", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(8, 7, 4, 0) });
        _txtFiltro = AppTheme.CreateTextBox(200, "PE-..., Proveedor o N° SAP...");
        _txtFiltro.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                RunSafe(() => LoadOrdersListAsync());
            }
        };
        f1.Controls.Add(_txtFiltro);

        _btnFiltrar = AppTheme.CreateButton("Filtrar Pedidos", IconKind.Filter, ButtonVariant.Secondary, (_, _) => RunSafe(() => LoadOrdersListAsync(), _btnFiltrar), "Filtra solicitudes de importación por planta o texto", ToolTipControl);
        f1.Controls.Add(_btnFiltrar);

        f1.Controls.Add(new Label { Text = "Solicitud :", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(10, 7, 4, 0) });
        _cbPedidos = AppTheme.CreateComboBox(340);
        _cbPedidos.SelectedIndexChanged += (_, _) => { if (!_suppressReload) RunSafe(LoadSelectedOrderDetailsAsync); };
        f1.Controls.Add(_cbPedidos);

        topCard.Controls.Add(f1);
        f1.BringToFront();

        // 2. Ficha cabecera y N° SAP
        Panel hdrCard = AppTheme.CreateCard();
        hdrCard.Dock = DockStyle.Fill;
        hdrCard.AutoSize = true;
        hdrCard.Margin = new Padding(0, 0, 0, 6);

        FlowLayoutPanel f2 = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        _lblInfoPedido = new Label
        {
            Text = "Seleccione una solicitud para consultar su recepción.",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.SidebarDark,
            AutoSize = true,
            Margin = new Padding(0, 7, 16, 0)
        };
        f2.Controls.Add(_lblInfoPedido);

        f2.Controls.Add(new Label { Text = "N° Pedido SAP :", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(6, 7, 4, 0) });
        _txtNumeroSap = AppTheme.CreateTextBox(150, "4500...");
        f2.Controls.Add(_txtNumeroSap);

        _btnGuardarSap = AppTheme.CreateButton("Guardar N° SAP", IconKind.Save, ButtonVariant.Primary, (_, _) => RunSafe(SaveSapNumberAsync, _btnGuardarSap), "Asigna o actualiza el número de orden SAP en la solicitud", ToolTipControl);
        f2.Controls.Add(_btnGuardarSap);

        hdrCard.Controls.Add(f2);

        // 3. Grilla detalle de recepción
        Panel gridCard = AppTheme.CreateCard();
        gridCard.Dock = DockStyle.Fill;
        gridCard.Padding = new Padding(1);
        _grid = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_grid, readOnly: true);
        ConfigureColumns();
        _grid.CellFormatting += OnGridCellFormatting;
        _grid.SelectionChanged += (_, _) => UpdateActionButtons();
        _grid.CellDoubleClick += (_, _) =>
        {
            if (_session.HasPermission(PermisoSistema.GestionarRecepciones) && _currentPedido?.EstadoPedido != EstadoPedido.Anulado)
            {
                RunSafe(OpenIngresoDialogAsync);
            }
        };
        gridCard.Controls.Add(_grid);

        // 4. Barra de acciones inferior
        FlowLayoutPanel bottom = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Padding = new Padding(0, 8, 0, 0) };
        _btnIngreso = AppTheme.CreateButton("Registrar Ingreso Bodega", IconKind.Package, ButtonVariant.Success, (_, _) => RunSafe(OpenIngresoDialogAsync, _btnIngreso), "Registra un ingreso parcial o total del ítem seleccionado", ToolTipControl);
        _btnRecibido = AppTheme.CreateButton("Marcar 100% Recibido", IconKind.Check, ButtonVariant.Primary, (_, _) => RunSafe(() => SetManualStatusAsync(EstadoRecepcion.Recibido), _btnRecibido), "Marca la línea seleccionada como recibida completamente", ToolTipControl);
        _btnPendiente = AppTheme.CreateButton("Volver a Pendiente", IconKind.Refresh, ButtonVariant.Warning, (_, _) => RunSafe(() => SetManualStatusAsync(EstadoRecepcion.Pendiente), _btnPendiente), "Revierte el estado de la línea a Pendiente", ToolTipControl);
        _btnExcel = AppTheme.CreateButton("Exportar Recepción Excel", IconKind.Excel, ButtonVariant.Secondary, (_, _) => RunSafe(ExportExcelAsync, _btnExcel), "Exporta la planilla de recepción a Excel (.xlsx)", ToolTipControl);
        bottom.Controls.AddRange([_btnIngreso, _btnRecibido, _btnPendiente, _btnExcel]);

        root.Controls.Add(topCard, 0, 0);
        root.Controls.Add(hdrCard, 0, 1);
        root.Controls.Add(gridCard, 0, 2);
        root.Controls.Add(bottom, 0, 3);
        Controls.Add(root);

        ContextMenuHelper.AttachGridMenu(
            _grid,
            this,
            () => $"Recepción en Bodega — {_currentPedido?.IdPedido ?? "Sin Selección"}",
            () => _lblInfoPedido.Text,
            onRefresh: () => RunSafe(LoadSelectedOrderDetailsAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Registrar Ingreso Bodega...", IconKind.Package, () => RunSafe(OpenIngresoDialogAsync, _btnIngreso), () => CanModifyCurrentReception() && GetSelectedDetail() is not null),
                new ContextMenuEntry("Marcar 100% Recibido", IconKind.Check, () => RunSafe(() => SetManualStatusAsync(EstadoRecepcion.Recibido), _btnRecibido), () => CanModifyCurrentReception() && GetSelectedDetail() is not null),
                new ContextMenuEntry("Volver a Pendiente", IconKind.Refresh, () => RunSafe(() => SetManualStatusAsync(EstadoRecepcion.Pendiente), _btnPendiente), () => CanModifyCurrentReception() && GetSelectedDetail() is not null),
                new ContextMenuEntry("Previsualizar Solicitud Oficial...", IconKind.Order, () => RunSafe(() => PrintCurrentPedidoAsync(directPrint: false)), () => _currentPedido is not null),
                new ContextMenuEntry("Imprimir Solicitud Oficial Directo...", IconKind.Print, () => RunSafe(() => PrintCurrentPedidoAsync(directPrint: true)), () => _currentPedido is not null),
                new ContextMenuEntry("Guardar N° Pedido SAP", IconKind.Save, () => RunSafe(SaveSapNumberAsync, _btnGuardarSap), () => CanModifyCurrentReception() && _currentPedido is not null, SeparatorBefore: true),
                new ContextMenuEntry("Exportar Recepción Excel (.xlsx)", IconKind.Excel, () => RunSafe(ExportExcelAsync, _btnExcel), () => _currentPedido is not null)
            ]);

        ContextMenuHelper.AttachContainerMenu(
            hdrCard,
            this,
            "Recepción en Bodega",
            () => _currentPedido?.IdPedido ?? string.Empty,
            () =>
            [
                ("Solicitud", _currentPedido?.IdPedido ?? "—"),
                ("Planta", _currentPedido?.Planta.ToString() ?? "—"),
                ("Proveedor", _currentPedido?.AsuntoProveedor ?? "—"),
                ("Estado", _currentPedido?.EstadoPedido.ToString() ?? "—"),
                ("N° Pedido SAP", _txtNumeroSap.Text.Trim())
            ],
            null,
            new ContextMenuEntry("Previsualizar Solicitud Oficial...", IconKind.Order, () => RunSafe(() => PrintCurrentPedidoAsync(directPrint: false)), () => _currentPedido is not null),
            new ContextMenuEntry("Imprimir Solicitud Oficial Directo...", IconKind.Print, () => RunSafe(() => PrintCurrentPedidoAsync(directPrint: true)), () => _currentPedido is not null),
            new ContextMenuEntry("Guardar N° Pedido SAP", IconKind.Save, () => RunSafe(SaveSapNumberAsync, _btnGuardarSap), () => CanModifyCurrentReception() && _currentPedido is not null, SeparatorBefore: true),
            new ContextMenuEntry("Exportar Recepción Excel", IconKind.Excel, () => RunSafe(ExportExcelAsync, _btnExcel), () => _currentPedido is not null));
    }

    public override async Task ActivateAsync()
    {
        RefreshPermissions();
        await LoadOrdersListAsync();
    }

    public override void RefreshPermissions()
    {
        UpdateActionButtons();
    }

    private bool CanModifyCurrentReception() =>
        _session.HasPermission(PermisoSistema.GestionarRecepciones)
        && (_currentPedido is null || _currentPedido.EstadoPedido != EstadoPedido.Anulado);

    private void UpdateActionButtons()
    {
        bool canWrite = _session.HasPermission(PermisoSistema.GestionarRecepciones);
        bool notAnulado = _currentPedido is null || _currentPedido.EstadoPedido != EstadoPedido.Anulado;

        _txtNumeroSap.ReadOnly = !(canWrite && notAnulado);
        _btnGuardarSap.Enabled = canWrite && notAnulado;
        _btnIngreso.Enabled = canWrite && notAnulado;
        _btnRecibido.Enabled = canWrite && notAnulado;
        _btnPendiente.Enabled = canWrite && notAnulado;
        _btnExcel.Enabled = _currentPedido is not null;
    }

    public async Task OpenOrderAsync(string idPedido)
    {
        RefreshPermissions();
        _suppressReload = true;
        try
        {
            _cbPlanta.SelectedIndex = 0;
            _txtFiltro.Clear();
        }
        finally
        {
            _suppressReload = false;
        }

        await LoadOrdersListAsync(idPedido);
    }

    private void ConfigureColumns()
    {
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Pos", HeaderText = "Pos.", Width = 55 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CodSap", HeaderText = "Código SAP", Width = 110 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CodProv", HeaderText = "Cód. Proveedor", Width = 130 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Desc", HeaderText = "Descripción Repuesto", Width = 320 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Solicitado", HeaderText = "Solicitado", Width = 90 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Recibido", HeaderText = "Recibido", Width = 90 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Pendiente", HeaderText = "Pendiente", Width = 90 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Estado", HeaderText = "Estado", Width = 105 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Fecha", HeaderText = "Últ. Recepción", Width = 115 });
    }

    private async Task LoadOrdersListAsync(string? selectId = null)
    {
        PlantaCodigo? planta = _cbPlanta.SelectedIndex switch
        {
            1 => PlantaCodigo.PE,
            2 => PlantaCodigo.TE,
            _ => null
        };

        string? keepId = selectId ?? _currentPedido?.IdPedido;
        IReadOnlyList<PedidoImportacion> lista = await _app.GetPedidosAsync(planta, incluirAnulados: true, _txtFiltro.Text);
        _pedidos = [.. lista];

        _suppressReload = true;
        try
        {
            _cbPedidos.Items.Clear();
            int selIndex = -1;
            for (int i = 0; i < _pedidos.Count; i++)
            {
                PedidoImportacion p = _pedidos[i];
                string sapLabel = string.IsNullOrWhiteSpace(p.NumeroPedidoSap) ? "Sin SAP" : $"SAP {p.NumeroPedidoSap}";
                string anulPrefix = p.EstadoPedido == EstadoPedido.Anulado ? "[ANULADO] " : string.Empty;
                _cbPedidos.Items.Add($"{anulPrefix}{p.IdPedido} — {p.AsuntoProveedor} ({sapLabel})");
                if (!string.IsNullOrWhiteSpace(keepId) && string.Equals(p.IdPedido, keepId, StringComparison.OrdinalIgnoreCase))
                {
                    selIndex = i;
                }
            }

            if (_cbPedidos.Items.Count > 0)
            {
                _cbPedidos.SelectedIndex = selIndex >= 0 ? selIndex : 0;
            }
        }
        finally
        {
            _suppressReload = false;
        }

        await LoadSelectedOrderDetailsAsync();
    }

    private async Task LoadSelectedOrderDetailsAsync()
    {
        _grid.Rows.Clear();
        if (_cbPedidos.SelectedIndex < 0 || _cbPedidos.SelectedIndex >= _pedidos.Count)
        {
            _currentPedido = null;
            _lblInfoPedido.Text = "Sin solicitudes para mostrar.";
            _txtNumeroSap.Clear();
            UpdateActionButtons();
            return;
        }

        string id = _pedidos[_cbPedidos.SelectedIndex].IdPedido;
        _currentPedido = await _app.GetPedidoCompletoAsync(id);
        if (_currentPedido is null)
        {
            UpdateActionButtons();
            return;
        }

        _lblInfoPedido.Text = $"Solicitud {_currentPedido.IdPedido} ({_currentPedido.Planta}) | Fecha: {_currentPedido.FechaPedido:dd-MM-yyyy} | Proveedor: {_currentPedido.AsuntoProveedor} | Estado: {_currentPedido.EstadoPedido}";
        _txtNumeroSap.Text = _currentPedido.NumeroPedidoSap;

        DataGridViewRow[] rows = new DataGridViewRow[_currentPedido.Detalles.Count];
        for (int i = 0; i < _currentPedido.Detalles.Count; i++)
        {
            DetallePedido det = _currentPedido.Detalles[i];
            rows[i] = AppTheme.CreateStyledRow(
                _grid,
                det,
                det.Posicion,
                det.CodSap,
                det.CodProveedor,
                det.Descripcion,
                det.Cantidad.ToString("N2", CultureInfo.InvariantCulture),
                det.CantidadRecibida.ToString("N2", CultureInfo.InvariantCulture),
                det.CantidadPendiente.ToString("N2", CultureInfo.InvariantCulture),
                det.EstadoRecepcion.ToString(),
                det.FechaRecepcion?.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture) ?? "—");
        }

        AppTheme.PopulateGridFast(_grid, rows);
        UpdateActionButtons();
        SetStatus($"Recepción cargada: {_currentPedido.IdPedido} ({_currentPedido.Detalles.Count} ítems).");
    }

    private void OnGridCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || _grid.Rows[e.RowIndex].Tag is not DetallePedido det)
        {
            return;
        }

        if (det.EstadoRecepcion == EstadoRecepcion.Recibido)
        {
            e.CellStyle!.BackColor = Color.FromArgb(220, 252, 231);
            e.CellStyle.ForeColor = Color.FromArgb(22, 101, 52);
        }
        else if (det.EstadoRecepcion == EstadoRecepcion.Parcial)
        {
            e.CellStyle!.BackColor = Color.FromArgb(254, 243, 199);
            e.CellStyle.ForeColor = Color.FromArgb(146, 64, 14);
        }
    }

    private async Task SaveSapNumberAsync()
    {
        if (_currentPedido is null)
        {
            MessageBox.Show(this, "Seleccione una solicitud primero para asignar N° de Pedido SAP.", "Recepción", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        await _app.UpdateNumeroPedidoSapAsync(_currentPedido.IdPedido, _txtNumeroSap.Text);
        SetStatus($"N° Pedido SAP actualizado en {_currentPedido.IdPedido}.");
        await LoadOrdersListAsync(_currentPedido.IdPedido);
    }

    private DetallePedido? GetSelectedDetail()
    {
        if (_grid.SelectedRows.Count == 0 || _grid.SelectedRows[0].Tag is not DetallePedido det)
        {
            return null;
        }

        return det;
    }

    private async Task OpenIngresoDialogAsync()
    {
        if (_currentPedido is null)
        {
            return;
        }

        DetallePedido? det = GetSelectedDetail();
        if (det is null)
        {
            MessageBox.Show(this, "Seleccione un ítem del pedido para registrar recepción.", "Recepción", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using RecepcionIngresoDialog dlg = new(
            _app,
            _currentPedido.IdPedido,
            _currentPedido.NumeroPedidoSap,
            det.IdItem,
            det.CodSap,
            det.Descripcion,
            det.Cantidad,
            _session);
        dlg.ShowDialog(this);
        await LoadOrdersListAsync(_currentPedido.IdPedido);
    }

    private async Task SetManualStatusAsync(EstadoRecepcion estado)
    {
        if (_currentPedido is null)
        {
            MessageBox.Show(this, "Seleccione una solicitud primero.", "Recepción", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        DetallePedido? det = GetSelectedDetail();
        if (det is null)
        {
            MessageBox.Show(this, "Seleccione un ítem del pedido para cambiar su estado de recepción.", "Recepción", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        await _app.SetEstadoRecepcionManualAsync(_currentPedido.IdPedido, det.IdItem, estado, DateOnly.FromDateTime(DateTime.Today));
        SetStatus($"Estado de recepción actualizado a {estado} para {det.CodSap}.");
        await LoadOrdersListAsync(_currentPedido.IdPedido);
    }

    private async Task ExportExcelAsync()
    {
        if (_currentPedido is null)
        {
            return;
        }

        string idPedido = _currentPedido.IdPedido;
        await RunExportDialogAsync(
            "Libro de Excel (*.xlsx)|*.xlsx",
            "xlsx",
            $"Recepcion_{idPedido}_{_currentPedido.AsuntoProveedor}",
            _settings,
            _settingsStore,
            filePath => Task.Run(() => _app.ExportRecepcionAsync(idPedido, filePath)));
    }

    private async Task PrintCurrentPedidoAsync(bool directPrint)
    {
        if (_currentPedido is null) return;
        IReadOnlyList<PlantaConfiguracion> plantas = await _app.GetPlantasConfigAsync();
        PlantaConfiguracion cfg = plantas.FirstOrDefault(p => p.Planta == _currentPedido.Planta) ?? new PlantaConfiguracion { Planta = _currentPedido.Planta };
        if (directPrint)
        {
            DirectPrintService.PrintPedidoDirect(this, _currentPedido, cfg);
        }
        else
        {
            DirectPrintService.ShowPrintPreviewPedido(this, _currentPedido, cfg);
        }
    }
}
