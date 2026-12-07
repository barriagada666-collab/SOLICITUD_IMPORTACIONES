using System.Globalization;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Forms;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Módulo 3: Consulta SAP (ZMM_PAP / P020), filtros avanzados, grupos, pendientes y conexión SAP PRD.</summary>
public sealed class ConsultaSapTab : TabControlBase
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly AppSettings _settings;
    private readonly IAppSettingsStore _settingsStore;
    private readonly ISapConnectorService _sapConnector;
    private readonly INavigationBridge _nav;
    private readonly System.Windows.Forms.Timer _searchDebounce;

    private readonly ComboBox _cbConsultas;
    private readonly ComboBox _cbGrupos;
    private readonly ComboBox _cbCampo;
    private readonly TextBox _txtBuscar;
    private readonly CheckBox _chkSoloCriticos;
    private readonly CheckBox _chkSoloPendientes;
    private readonly Label _lblInfo;
    private readonly DoubleBufferedDataGridView _grid;

    private readonly Button _btnBuscar;
    private readonly Button _btnMostrarTodo;
    private readonly Button _btnImportarSap;
    private readonly Button _btnSapPrd;
    private readonly Button _btnSelTodos;
    private readonly Button _btnSelNinguno;
    private readonly Button _btnAgrupar;
    private readonly Button _btnNuevoItem;
    private readonly Button _btnEditarItem;
    private readonly Button _btnPendientesItem;
    private readonly Button _btnDestinos;
    private readonly Button _btnCostos;
    private readonly Button _btnExpPendExcel;
    private readonly Button _btnExpPendPdf;
    private readonly Button _btnACotizacion;
    private readonly Button _btnANuevoPedido;
    private readonly Button _btnAModPedido;

    private readonly HashSet<string> _markedKeys = new(StringComparer.OrdinalIgnoreCase);
    private List<ItemConsultaStock> _currentRows = [];
    private bool _suppressReload;

    public ConsultaSapTab(
        ImportacionesAppService app,
        AuthSessionService session,
        AppSettings settings,
        IAppSettingsStore settingsStore,
        ISapConnectorService sapConnector,
        INavigationBridge nav)
    {
        _app = app;
        _session = session;
        _settings = settings;
        _settingsStore = settingsStore;
        _sapConnector = sapConnector;
        _nav = nav;
        _searchDebounce = CreateDebounceTimer(220, () => { if (!_suppressReload) RunSafe(LoadGridAsync); });

        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            RowCount = 4,
            ColumnCount = 1
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Fila 1: Filtros y Carga SAP (FlowLayoutPanel directo en root para cálculo exacto de alto en AutoSize)
        FlowLayoutPanel f1 = new()
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(8, 6, 8, 4),
            Margin = new Padding(0, 0, 0, 6)
        };
        f1.Controls.Add(new Label { Text = "Consulta:", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(0, 9, 3, 0) });
        _cbConsultas = AppTheme.CreateComboBox(118);
        _cbConsultas.SelectedIndexChanged += (_, _) => { if (!_suppressReload) RunSafe(LoadGridAsync); };
        f1.Controls.Add(_cbConsultas);

        f1.Controls.Add(new Label { Text = "Grupo:", Font = AppTheme.FontSmallBold, AutoSize = true, Margin = new Padding(4, 9, 3, 0) });
        _cbGrupos = AppTheme.CreateComboBox(85);
        _cbGrupos.SelectedIndexChanged += (_, _) => { if (!_suppressReload) RunSafe(LoadGridAsync); };
        f1.Controls.Add(_cbGrupos);

        _cbCampo = AppTheme.CreateComboBox(72);
        _cbCampo.DataSource = Enum.GetValues<CampoBusquedaItem>();
        f1.Controls.Add(_cbCampo);

        _txtBuscar = AppTheme.CreateTextBox(85, "Buscar...");
        _cbCampo.SelectedIndexChanged += (_, _) => { if (!_suppressReload && !string.IsNullOrWhiteSpace(_txtBuscar.Text)) RunSafe(LoadGridAsync); };
        _txtBuscar.TextChanged += (_, _) =>
        {
            if (!_suppressReload)
            {
                _searchDebounce.Stop();
                _searchDebounce.Start();
            }
        };
        _txtBuscar.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                _searchDebounce.Stop();
                RunSafe(LoadGridAsync);
            }
        };
        f1.Controls.Add(_txtBuscar);

        _chkSoloCriticos = new CheckBox { Text = "Críticos", Font = AppTheme.FontSmallBold, ForeColor = AppTheme.AccentRed, AutoSize = true, Margin = new Padding(4, 8, 2, 0) };
        _chkSoloCriticos.CheckedChanged += (_, _) => { if (!_suppressReload) RunSafe(LoadGridAsync); };
        _chkSoloPendientes = new CheckBox { Text = "Pendientes", Font = AppTheme.FontSmallBold, ForeColor = AppTheme.SidebarDark, AutoSize = true, Margin = new Padding(2, 8, 4, 0) };
        _chkSoloPendientes.CheckedChanged += (_, _) => { if (!_suppressReload) RunSafe(LoadGridAsync); };
        f1.Controls.AddRange([_chkSoloCriticos, _chkSoloPendientes]);

        _btnBuscar = AppTheme.CreateButton("Buscar", IconKind.Search, ButtonVariant.Primary, (_, _) => RunSafe(LoadGridAsync, _btnBuscar), "Ejecutar búsqueda filtrada", ToolTipControl, height: 32);
        _btnMostrarTodo = AppTheme.CreateButton("Ver Todo", IconKind.Refresh, ButtonVariant.Secondary, (_, _) => RunSafe(ResetFiltersAsync, _btnMostrarTodo), "Limpiar todos los filtros", ToolTipControl, height: 32);
        _btnImportarSap = AppTheme.CreateButton("Imp. P020", IconKind.Import, ButtonVariant.Gold, (_, _) => RunSafe(ImportSapFileAsync, _btnImportarSap), "Cargar archivo SAP P020 (.xls/.xlsx/.csv)", ToolTipControl, height: 32);
        _btnSapPrd = AppTheme.CreateButton("SAP PRD", IconKind.Link, ButtonVariant.Secondary, (_, _) => OpenSapDialog(), "Configurar, probar conexión y abrir SAP Producción (192.168.3.87 PRD)", ToolTipControl, height: 32);
        f1.Controls.AddRange([_btnBuscar, _btnMostrarTodo, _btnImportarSap, _btnSapPrd]);

        // Fila 2: Herramientas de Items y Exportación
        FlowLayoutPanel f2 = new()
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            BackColor = AppTheme.CardSurface,
            Padding = new Padding(8, 6, 8, 4),
            Margin = new Padding(0, 0, 0, 6)
        };
        _btnSelTodos = AppTheme.CreateButton("Todos", IconKind.Check, ButtonVariant.Secondary, (_, _) => ToggleAllMarks(true), "Marcar todos los ítems visibles", ToolTipControl, height: 32);
        _btnSelNinguno = AppTheme.CreateButton("Ninguno", IconKind.Close, ButtonVariant.Secondary, (_, _) => ToggleAllMarks(false), "Desmarcar todos", ToolTipControl, height: 32);
        _btnAgrupar = AppTheme.CreateButton("Agrupar", IconKind.Group, ButtonVariant.Secondary, (_, _) => RunSafe(GroupMarkedAsync, _btnAgrupar), "Asociar ítems marcados a un grupo", ToolTipControl, height: 32);
        _btnNuevoItem = AppTheme.CreateButton("Nuevo", IconKind.Plus, ButtonVariant.Success, (_, _) => CreateItem(), "Crear repuesto en catálogo ITEM", ToolTipControl, height: 32);
        _btnEditarItem = AppTheme.CreateButton("Editar", IconKind.Edit, ButtonVariant.Primary, (_, _) => EditSelectedItem(), "Editar datos maestros del repuesto", ToolTipControl, height: 32);
        _btnDestinos = AppTheme.CreateButton("Destinos", IconKind.Tag, ButtonVariant.Secondary, (_, _) => OpenDestinos(), "Ver/editar máquinas destino del ítem", ToolTipControl, height: 32);
        _btnCostos = AppTheme.CreateButton("Costos", IconKind.Dollar, ButtonVariant.Secondary, (_, _) => OpenCostos(), "Ver/editar historial de precios", ToolTipControl, height: 32);
        _btnPendientesItem = AppTheme.CreateButton("Pend. Ítem", IconKind.Package, ButtonVariant.Warning, (_, _) => OpenPendientes(), "Ver pedidos pendientes del ítem", ToolTipControl, height: 32);
        _btnExpPendExcel = AppTheme.CreateButton("Excel", IconKind.Excel, ButtonVariant.Success, (_, _) => RunSafe(() => ExportPendientesAsync(false), _btnExpPendExcel), "Exportar informe de pendientes a .xlsx", ToolTipControl, height: 32);
        _btnExpPendPdf = AppTheme.CreateButton("PDF", IconKind.Pdf, ButtonVariant.Danger, (_, _) => RunSafe(() => ExportPendientesAsync(true), _btnExpPendPdf), "Exportar informe de pendientes a PDF", ToolTipControl, height: 32);

        foreach (Button b in new[] { _btnSelTodos, _btnSelNinguno, _btnAgrupar, _btnNuevoItem, _btnEditarItem, _btnDestinos, _btnCostos, _btnPendientesItem, _btnExpPendExcel, _btnExpPendPdf })
        {
            b.Margin = new Padding(0, 0, 4, 2);
        }

        f2.Controls.AddRange([_btnSelTodos, _btnSelNinguno, _btnAgrupar, _btnNuevoItem, _btnEditarItem, _btnDestinos, _btnCostos, _btnPendientesItem, _btnExpPendExcel, _btnExpPendPdf]);

        // Fila 3: Grilla principal
        Panel gridCard = AppTheme.CreateCard();
        gridCard.Dock = DockStyle.Fill;
        _grid = new DoubleBufferedDataGridView { Dock = DockStyle.Fill };
        AppTheme.StyleGrid(_grid, readOnly: false);
        _grid.MultiSelect = true;
        BuildGridColumns();
        _grid.CellFormatting += OnGridCellFormatting;
        _grid.CellContentClick += OnGridCellContentClick;
        _grid.CellDoubleClick += (_, _) => EditSelectedItem();
        _grid.SelectionChanged += (_, _) => UpdateSelectionButtonStates();
        gridCard.Controls.Add(_grid);

        // Fila 4: Barra inferior de flujo hacia Cotización / Pedido
        Panel bottomBar = AppTheme.CreateCard();
        bottomBar.Dock = DockStyle.Fill;
        bottomBar.AutoSize = true;
        bottomBar.Margin = new Padding(0, 6, 0, 0);

        FlowLayoutPanel f3 = new() { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        _lblInfo = new Label
        {
            AutoSize = true,
            MinimumSize = new Size(340, 28),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.SidebarDark,
            Margin = new Padding(0, 5, 16, 4),
            Text = "0 ítems cargados"
        };
        _btnACotizacion = AppTheme.CreateButton("A Cotización", IconKind.Quote, ButtonVariant.Primary, (_, _) => SendMarkedTo(0), "Enviar ítems marcados a nueva cotización", ToolTipControl);
        _btnANuevoPedido = AppTheme.CreateButton("A Nuevo Pedido", IconKind.Order, ButtonVariant.Success, (_, _) => SendMarkedTo(1), "Enviar ítems marcados a nueva solicitud PE/TE", ToolTipControl);
        _btnAModPedido = AppTheme.CreateButton("A Modificar Pedido", IconKind.Move, ButtonVariant.Gold, (_, _) => SendMarkedTo(2), "Agregar ítems marcados a solicitud en edición", ToolTipControl);
        f3.Controls.AddRange([_lblInfo, _btnACotizacion, _btnANuevoPedido, _btnAModPedido]);
        bottomBar.Controls.Add(f3);

        root.Controls.Add(f1, 0, 0);
        root.Controls.Add(f2, 0, 1);
        root.Controls.Add(gridCard, 0, 2);
        root.Controls.Add(bottomBar, 0, 3);
        Controls.Add(root);

        ContextMenuHelper.AttachGridMenu(
            _grid,
            this,
            () => $"Consulta SAP P020 (#{_cbConsultas.SelectedValue ?? 0})",
            () => _lblInfo.Text,
            onRefresh: () => RunSafe(LoadGridAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Nuevo Repuesto Maestro...", IconKind.Plus, CreateItem, () => _session.HasPermission(PermisoSistema.EditarMaestroItems)),
                new ContextMenuEntry("Editar Repuesto Seleccionado...", IconKind.Edit, EditSelectedItem, () => _session.HasPermission(PermisoSistema.EditarMaestroItems) && _grid.CurrentRow?.DataBoundItem is ItemConsultaStock it && it.IdItem > 0),
                new ContextMenuEntry("Ver / Editar Destinos...", IconKind.Tag, OpenDestinos, () => _session.HasPermission(PermisoSistema.EditarMaestroItems) && HasSelectedMaestroItem()),
                new ContextMenuEntry("Ver / Editar Costos...", IconKind.Dollar, OpenCostos, () => _session.HasPermission(PermisoSistema.EditarMaestroItems) && HasSelectedMaestroItem()),
                new ContextMenuEntry("Ver Pedidos Pendientes...", IconKind.Package, OpenPendientes, () => HasSelectedMaestroItem()),
                new ContextMenuEntry("Agrupar Ítems Marcados...", IconKind.Group, () => RunSafe(GroupMarkedAsync, _btnAgrupar), () => _session.HasPermission(PermisoSistema.EditarMaestroItems)),
                new ContextMenuEntry("Enviar a Cotización", IconKind.Quote, () => SendMarkedTo(0), () => _session.HasPermission(PermisoSistema.GestionarCotizaciones), SeparatorBefore: true),
                new ContextMenuEntry("Enviar a Nueva Solicitud PE/TE", IconKind.Order, () => SendMarkedTo(1), () => _session.HasPermission(PermisoSistema.CrearPedidos)),
                new ContextMenuEntry("Agregar a Solicitud en Edición", IconKind.Move, () => SendMarkedTo(2), () => _session.HasPermission(PermisoSistema.ModificarPedidos)),
                new ContextMenuEntry("Importar Planilla P020...", IconKind.Import, () => RunSafe(ImportSapFileAsync, _btnImportarSap), () => _session.HasPermission(PermisoSistema.ImportarConsultaSap), SeparatorBefore: true),
                new ContextMenuEntry("Conexión SAP PRD...", IconKind.Link, OpenSapDialog, () => CanOpenSapDialog()),
                new ContextMenuEntry("Exportar Pendientes Excel", IconKind.Excel, () => RunSafe(() => ExportPendientesAsync(false), _btnExpPendExcel)),
                new ContextMenuEntry("Exportar Pendientes PDF", IconKind.Pdf, () => RunSafe(() => ExportPendientesAsync(true), _btnExpPendPdf))
            ]);
    }

    private void BuildGridColumns()
    {
        _grid.Columns.Clear();
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colSel", HeaderText = "Sel", Width = 44, ReadOnly = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colSap", DataPropertyName = "CodSap", HeaderText = "Cod. SAP", Width = 115, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colProv", DataPropertyName = "CodProveedor", HeaderText = "Cod. Proveedor", Width = 120, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDesc", DataPropertyName = "Descripcion", HeaderText = "Descripción", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 220, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colMin", DataPropertyName = "StockMinimo", HeaderText = "Stk Mín", Width = 72, ReadOnly = true, DefaultCellStyle = RightNum() });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colMax", DataPropertyName = "StockMaximo", HeaderText = "Stk Máx", Width = 72, ReadOnly = true, DefaultCellStyle = RightNum() });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colLib", DataPropertyName = "StockLibre", HeaderText = "Stk Libre", Width = 76, ReadOnly = true, DefaultCellStyle = RightNum() });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDias", DataPropertyName = "DiasStockCalculado", HeaderText = "Días Stk", Width = 74, ReadOnly = true, DefaultCellStyle = RightNum() });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colEnt", DataPropertyName = "DiasEntrega", HeaderText = "T. Ent.", Width = 68, ReadOnly = true, DefaultCellStyle = RightNum() });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colPri", DataPropertyName = "Prioridad", HeaderText = "Prior.", Width = 60, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colObs", DataPropertyName = "Observacion", HeaderText = "Observación / Pend.", Width = 140, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colSol", DataPropertyName = "CantidadSolicitar", HeaderText = "Cant. Solic.", Width = 88, ReadOnly = true, DefaultCellStyle = RightNum() });
    }

    private static DataGridViewCellStyle RightNum() => new() { Format = "0.##", Alignment = DataGridViewContentAlignment.MiddleRight };

    public override void RefreshPermissions()
    {
        EnsureAdminOrWarn(_session, PermisoSistema.ImportarConsultaSap, _btnImportarSap);
        EnsureAdminOrWarn(_session, PermisoSistema.EditarMaestroItems, _btnNuevoItem, _btnAgrupar);
        EnsureAdminOrWarn(_session, PermisoSistema.GestionarCotizaciones, _btnACotizacion);
        EnsureAdminOrWarn(_session, PermisoSistema.CrearPedidos, _btnANuevoPedido);
        EnsureAdminOrWarn(_session, PermisoSistema.ModificarPedidos, _btnAModPedido);
        _btnSapPrd.Enabled = CanOpenSapDialog();
        UpdateSelectionButtonStates();
    }

    private bool HasSelectedMaestroItem() => _grid.CurrentRow?.DataBoundItem is ItemConsultaStock it && it.IdItem > 0;

    private bool CanOpenSapDialog() =>
        _session.HasPermission(PermisoSistema.ConfigurarSistema) || _session.HasPermission(PermisoSistema.ImportarConsultaSap);

    private void UpdateSelectionButtonStates()
    {
        bool hasItem = HasSelectedMaestroItem();
        bool canEditItem = _session.HasPermission(PermisoSistema.EditarMaestroItems);
        _btnEditarItem.Enabled = canEditItem && hasItem;
        _btnDestinos.Enabled = canEditItem && hasItem;
        _btnCostos.Enabled = canEditItem && hasItem;
        _btnPendientesItem.Enabled = hasItem;
    }

    public override async Task ActivateAsync()
    {
        RefreshPermissions();
        _suppressReload = true;
        try
        {
            IReadOnlyList<ConsultaStockSap> consultas = await _app.GetConsultasStockAsync();
            var consultaItems = consultas
                .Select(c => new { c.IdConsulta, Display = $"#{c.IdConsulta} ({c.FechaConsulta:dd-MM-yyyy} {c.HoraConsulta:HH:mm})" })
                .ToList();
            _cbConsultas.DataSource = consultaItems;
            _cbConsultas.DisplayMember = "Display";
            _cbConsultas.ValueMember = "IdConsulta";

            IReadOnlyList<GrupoItem> grupos = await _app.GetGruposAsync();
            List<GrupoItem> gList = [new GrupoItem { IdGrupo = 0, Nombre = "(Todos los grupos)" }, .. grupos];
            _cbGrupos.DataSource = gList;
            _cbGrupos.DisplayMember = "Nombre";
            _cbGrupos.ValueMember = "IdGrupo";
        }
        finally
        {
            _suppressReload = false;
        }

        await LoadGridAsync();
    }

    private async Task LoadGridAsync()
    {
        int idConsulta = _cbConsultas.SelectedValue is int idc ? idc : 0;
        int? idGrupo = _cbGrupos.SelectedValue is int idg && idg > 0 ? idg : null;
        CampoBusquedaItem campo = _cbCampo.SelectedItem is CampoBusquedaItem c ? c : CampoBusquedaItem.CodSap;

        if (idConsulta == 0)
        {
            IReadOnlyList<RepuestoItem> items = await _app.SearchItemsAsync(campo, _txtBuscar.Text, 500);
            _currentRows = [.. items.Select(it => new ItemConsultaStock
            {
                IdItem = it.IdItem,
                CodSap = it.CodSap,
                CodProveedor = it.CodProveedor,
                Descripcion = it.Descripcion,
                DiasStockUnidad = it.DiasStockUnidad,
                DiasEntrega = it.DiasEntrega,
                Prioridad = it.Prioridad
            })];
        }
        else
        {
            _currentRows = [.. await _app.GetItemsConsultaAsync(
                idConsulta,
                idGrupo,
                _chkSoloPendientes.Checked,
                _chkSoloCriticos.Checked,
                campo,
                _txtBuscar.Text)];
        }

        _grid.DataSource = _currentRows;
        SyncSelectionCheckboxes();
        UpdateSelectionButtonStates();
        int criticos = _currentRows.Count(x => x.EsCritico);
        _lblInfo.Text = $"{_currentRows.Count:N0} ítems mostrados | {criticos:N0} bajo stock mínimo | {_markedKeys.Count} marcados";
        SetStatus($"Consulta SAP #{idConsulta}: {_currentRows.Count:N0} registros.");
    }

    private async Task ResetFiltersAsync()
    {
        _suppressReload = true;
        try
        {
            _searchDebounce.Stop();
            _cbGrupos.SelectedIndex = 0;
            _txtBuscar.Clear();
            _searchDebounce.Stop();
            _chkSoloCriticos.Checked = false;
            _chkSoloPendientes.Checked = false;
        }
        finally
        {
            _suppressReload = false;
        }

        await LoadGridAsync();
    }

    private async Task ImportSapFileAsync()
    {
        string? initialDir = await ResolveSafeInitialDirectoryAsync(_settings.UltimaCarpetaSap);
        using OpenFileDialog ofd = new()
        {
            Title = "Importar Planilla de Stock SAP (P020)",
            Filter = "Planillas SAP (*.xls;*.xlsx;*.csv)|*.xls;*.xlsx;*.csv|Todos (*.*)|*.*"
        };
        if (!string.IsNullOrWhiteSpace(initialDir))
        {
            ofd.InitialDirectory = initialDir;
        }

        if (ofd.ShowDialog(this) != DialogResult.OK) return;

        string? dir = Path.GetDirectoryName(ofd.FileName);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            _settings.UltimaCarpetaSap = dir;
            await Task.Run(() => _settingsStore.Save(_settings));
        }

        int newId = await Task.Run(() => _app.ImportSapFileAsync(ofd.FileName));
        MessageBox.Show(this, $"Consulta SAP #{newId} importada correctamente en SQLite WAL v3.", "Importación SAP P020", MessageBoxButtons.OK, MessageBoxIcon.Information);
        await ActivateAsync();
    }

    private void OnGridCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _currentRows.Count) return;
        ItemConsultaStock row = _currentRows[e.RowIndex];
        if (row.EsCritico && e.ColumnIndex > 0)
        {
            e.CellStyle!.BackColor = AppTheme.CriticalRowBg;
            e.CellStyle.ForeColor = AppTheme.CriticalRowFg;
        }
    }

    private void OnGridCellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != 0 || e.RowIndex >= _currentRows.Count) return;
        _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        ItemConsultaStock row = _currentRows[e.RowIndex];
        string key = GetRowKey(row);
        bool isChecked = Convert.ToBoolean(_grid.Rows[e.RowIndex].Cells[0].Value, CultureInfo.InvariantCulture);
        if (isChecked) _markedKeys.Add(key);
        else _markedKeys.Remove(key);
        _lblInfo.Text = $"{_currentRows.Count:N0} ítems mostrados | {_currentRows.Count(x => x.EsCritico):N0} bajo stock mínimo | {_markedKeys.Count} marcados";
    }

    private void ToggleAllMarks(bool mark)
    {
        foreach (ItemConsultaStock r in _currentRows)
        {
            string key = GetRowKey(r);
            if (mark) _markedKeys.Add(key);
            else _markedKeys.Remove(key);
        }

        SyncSelectionCheckboxes();
        _lblInfo.Text = $"{_currentRows.Count:N0} ítems mostrados | {_currentRows.Count(x => x.EsCritico):N0} bajo stock mínimo | {_markedKeys.Count} marcados";
    }

    private void SyncSelectionCheckboxes()
    {
        _grid.SuspendLayout();
        try
        {
            for (int i = 0; i < _grid.Rows.Count && i < _currentRows.Count; i++)
            {
                _grid.Rows[i].Cells[0].Value = _markedKeys.Contains(GetRowKey(_currentRows[i]));
            }
        }
        finally
        {
            _grid.ResumeLayout();
        }
    }

    private List<ItemConsultaStock> GetMarkedOrCurrent()
    {
        List<ItemConsultaStock> list = [.. _currentRows.Where(r => _markedKeys.Contains(GetRowKey(r)))];
        if (list.Count == 0 && _grid.CurrentRow?.DataBoundItem is ItemConsultaStock cur)
        {
            list.Add(cur);
        }

        return list;
    }

    private static string GetRowKey(ItemConsultaStock r) => r.IdItem > 0 ? $"ID:{r.IdItem}" : $"SAP:{r.CodSap}";

    private async Task GroupMarkedAsync()
    {
        List<ItemConsultaStock> selected = GetMarkedOrCurrent().Where(x => x.IdItem > 0).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, "Marque al menos un repuesto registrado en maestro ITEM.", "Agrupar", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        IReadOnlyList<GrupoItem> grupos = await _app.GetGruposAsync();
        bool canCreateGroup = _session.HasPermission(PermisoSistema.AdministrarCatalogos);
        string? name = PromptGroupSelection(grupos, canCreateGroup);
        if (string.IsNullOrWhiteSpace(name)) return;

        GrupoItem? target = grupos.FirstOrDefault(g => g.Nombre.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (target is null)
        {
            if (!canCreateGroup)
            {
                MessageBox.Show(this, "Su perfil puede asignar a grupos existentes, pero crear nuevos grupos requiere permiso AdministrarCatalogos.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            target = await _app.SaveGrupoAsync(new GrupoItem { Nombre = name.Trim() });
        }

        await _app.AssignItemsToGrupoAsync(target.IdGrupo, selected.Select(x => x.IdItem));
        MessageBox.Show(this, $"Se asociaron {selected.Count} repuestos al grupo '{target.Nombre}'.", "Agrupar", MessageBoxButtons.OK, MessageBoxIcon.Information);
        await ActivateAsync();
    }

    private string? PromptGroupSelection(IReadOnlyList<GrupoItem> grupos, bool canCreateNew)
    {
        using Form dlg = new()
        {
            Text = "Agrupar Repuestos",
            AutoScaleMode = AutoScaleMode.Dpi,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(420, 175),
            BackColor = AppTheme.CanvasLight,
            Icon = AppTheme.LoadAppIcon()
        };

        Label lbl = new()
        {
            Text = canCreateNew ? "Seleccione un grupo o escriba un nombre nuevo:" : "Seleccione el grupo existente:",
            Font = AppTheme.FontSmallBold,
            Location = new Point(16, 16),
            Size = new Size(372, 22)
        };
        ComboBox cb = new()
        {
            Location = new Point(16, 44),
            Width = 372,
            Font = AppTheme.FontBody,
            DropDownStyle = canCreateNew ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList
        };
        foreach (GrupoItem g in grupos)
        {
            cb.Items.Add(g.Nombre);
        }

        if (cb.Items.Count > 0 && !canCreateNew) cb.SelectedIndex = 0;

        using ToolTip tip = new();
        Button btnOk = AppTheme.CreateButton("Aceptar", IconKind.Check, ButtonVariant.Success, (_, _) => { dlg.DialogResult = DialogResult.OK; dlg.Close(); }, "Confirmar agrupación", tip);
        Button btnCancel = AppTheme.CreateButton("Cancelar", IconKind.Close, ButtonVariant.Secondary, (_, _) => { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); }, "Cancelar", tip);
        FlowLayoutPanel bar = new() { Location = new Point(16, 84), Size = new Size(372, 42), FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        bar.Controls.AddRange([btnOk, btnCancel]);

        dlg.Controls.AddRange([lbl, cb, bar]);
        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnCancel;
        return dlg.ShowDialog(this) == DialogResult.OK ? cb.Text.Trim() : null;
    }

    private void CreateItem()
    {
        if (!_session.HasPermission(PermisoSistema.EditarMaestroItems))
        {
            MessageBox.Show(this, "Su perfil no permite crear repuestos en el catálogo maestro.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using ItemEditorDialog dlg = new(_app);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            RunSafe(LoadGridAsync);
        }
    }

    private void EditSelectedItem()
    {
        if (!_session.HasPermission(PermisoSistema.EditarMaestroItems))
        {
            MessageBox.Show(this, "Su perfil no permite modificar repuestos del catálogo maestro.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_grid.CurrentRow?.DataBoundItem is not ItemConsultaStock sel || sel.IdItem <= 0) return;
        RepuestoItem model = new()
        {
            IdItem = sel.IdItem,
            CodSap = sel.CodSap,
            CodProveedor = sel.CodProveedor,
            Descripcion = sel.Descripcion,
            DiasStockUnidad = sel.DiasStockUnidad,
            DiasEntrega = sel.DiasEntrega,
            Prioridad = sel.Prioridad
        };
        using ItemEditorDialog dlg = new(_app, model);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            RunSafe(LoadGridAsync);
        }
    }

    private void OpenDestinos()
    {
        if (!_session.HasPermission(PermisoSistema.EditarMaestroItems))
        {
            MessageBox.Show(this, "Su perfil no permite editar destinos del maestro de repuestos.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_grid.CurrentRow?.DataBoundItem is not ItemConsultaStock sel || sel.IdItem <= 0) return;
        using ItemDestinosDialog dlg = new(_app, sel.IdItem, sel.CodSap, sel.Descripcion, _session);
        dlg.ShowDialog(this);
    }

    private void OpenCostos()
    {
        if (!_session.HasPermission(PermisoSistema.EditarMaestroItems))
        {
            MessageBox.Show(this, "Su perfil no permite editar precios del maestro de repuestos.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_grid.CurrentRow?.DataBoundItem is not ItemConsultaStock sel || sel.IdItem <= 0) return;
        using ItemCostosDialog dlg = new(_app, sel.IdItem, sel.CodSap, sel.Descripcion, MonedaCodigo.EURO, _session);
        dlg.ShowDialog(this);
    }

    private void OpenPendientes()
    {
        if (_grid.CurrentRow?.DataBoundItem is not ItemConsultaStock sel || sel.IdItem <= 0) return;
        using ItemPendientesDialog dlg = new(_app, sel.IdItem, sel.CodSap, sel.Descripcion);
        dlg.ShowDialog(this);
    }

    private async Task ExportPendientesAsync(bool asPdf)
    {
        if (_cbConsultas.SelectedValue is not int idConsulta || idConsulta <= 0)
        {
            MessageBox.Show(this, "No hay una consulta SAP P020 seleccionada para generar el informe de pendientes.", "Exportar Pendientes", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int? idGrupo = _cbGrupos.SelectedValue is int idg && idg > 0 ? idg : null;
        string grupoNom = _cbGrupos.Text;

        await RunExportDialogAsync(
            asPdf ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx",
            asPdf ? "pdf" : "xlsx",
            $"Pendientes_C{idConsulta}_{DateTime.Now:yyyyMMdd}",
            _settings,
            _settingsStore,
            filePath => Task.Run(() => _app.ExportPendientesAsync(idConsulta, idGrupo, grupoNom, filePath, asPdf)));
    }

    private void OpenSapDialog()
    {
        if (!CanOpenSapDialog())
        {
            MessageBox.Show(this, "Su perfil no tiene acceso a la configuración SAP PRD.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using SapConexionDialog dlg = new(_settingsStore, _settings, _sapConnector, _session.HasPermission(PermisoSistema.ConfigurarSistema));
        dlg.ShowDialog(this);
    }

    private void SendMarkedTo(int mode)
    {
        List<ItemConsultaStock> selected = GetMarkedOrCurrent().Where(x => x.IdItem > 0).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, "Seleccione al menos un repuesto válido.", "Selección Vacía", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (mode == 0) _nav.SendItemsToQuote(selected);
        else if (mode == 1) _nav.SendItemsToNewOrder(selected);
        else _nav.SendItemsToModifyOrder(selected);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
    }
}
