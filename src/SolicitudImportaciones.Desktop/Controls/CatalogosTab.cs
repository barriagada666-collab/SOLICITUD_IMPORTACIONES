using System.Globalization;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Forms;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Módulo 5: Administración de maestro de repuestos, grupos, destinos y firmantes PE/TE.</summary>
public sealed class CatalogosTab : TabControlBase
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;

    private readonly TabControl _tabs;

    // Subtab 1: Repuestos
    private readonly ComboBox _cbCampoItem;
    private readonly TextBox _txtBuscarItem;
    private readonly DoubleBufferedDataGridView _gridItems;
    private readonly Button _btnBuscarItems;
    private readonly Button _btnNuevoItem;
    private readonly Button _btnEditarItem;
    private readonly Button _btnDestinosItem;
    private readonly Button _btnCostosItem;

    // Subtab 2: Grupos
    private readonly DoubleBufferedDataGridView _gridGrupos;
    private readonly TextBox _txtGrupoNombre;
    private readonly Button _btnNuevoGrupo;
    private readonly Button _btnGuardarGrupo;
    private readonly Button _btnEliminarGrupo;
    private int _selectedGrupoId;

    // Subtab 3: Destinos
    private readonly DoubleBufferedDataGridView _gridDestinos;
    private readonly TextBox _txtDestinoNombre;
    private readonly Button _btnNuevoDestino;
    private readonly Button _btnGuardarDestino;
    private int _selectedDestinoId;

    // Subtab 4: Plantas / Firmantes
    private readonly ComboBox _cbPlantaCfg;
    private readonly TextBox _txtPlantaNombre;
    private readonly TextBox _txtGerente;
    private readonly TextBox _txtCargoGerente;
    private readonly TextBox _txtSubGerente;
    private readonly TextBox _txtCargoSubGerente;
    private readonly TextBox _txtPara;
    private readonly TextBox _txtCc;
    private readonly Button _btnGuardarPlanta;
    private List<PlantaConfiguracion> _plantasCfg = [];

    public CatalogosTab(ImportacionesAppService app, AuthSessionService session)
    {
        _app = app;
        _session = session;

        _tabs = new TabControl { Dock = DockStyle.Fill, Font = AppTheme.FontBodyBold };

        // --- TAB 1: REPUESTOS ---
        TabPage tpItems = new("Maestro de Repuestos (ITEM)") { BackColor = AppTheme.CanvasLight, Padding = new Padding(8) };
        TableLayoutPanel itemsLayout = new() { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        itemsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        itemsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        FlowLayoutPanel barItems = new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 6) };
        _cbCampoItem = AppTheme.CreateComboBox(125);
        _cbCampoItem.DataSource = Enum.GetValues<CampoBusquedaItem>();
        _txtBuscarItem = AppTheme.CreateTextBox(220, "Buscar SAP, proveedor o descripción...");
        _txtBuscarItem.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                RunSafe(LoadItemsAsync);
            }
        };
        _btnBuscarItems = AppTheme.CreateButton("Buscar", IconKind.Search, ButtonVariant.Primary, (_, _) => RunSafe(LoadItemsAsync, _btnBuscarItems), "Busca en el maestro ITEM", ToolTipControl);
        _btnNuevoItem = AppTheme.CreateButton("Nuevo Repuesto", IconKind.Plus, ButtonVariant.Success, (_, _) => RunSafe(NewItemAsync, _btnNuevoItem), "Crea un nuevo repuesto maestro", ToolTipControl);
        _btnEditarItem = AppTheme.CreateButton("Editar", IconKind.Edit, ButtonVariant.Secondary, (_, _) => RunSafe(EditItemAsync, _btnEditarItem), "Edita los datos técnicos del repuesto", ToolTipControl);
        _btnDestinosItem = AppTheme.CreateButton("Destinos", IconKind.Tag, ButtonVariant.Secondary, (_, _) => RunSafe(OpenDestinosAsync, _btnDestinosItem), "Asigna o consulta máquinas destino del repuesto", ToolTipControl);
        _btnCostosItem = AppTheme.CreateButton("Costos", IconKind.Dollar, ButtonVariant.Secondary, (_, _) => RunSafe(OpenCostosAsync, _btnCostosItem), "Consulta o registra historial de costos", ToolTipControl);
        barItems.Controls.AddRange([_cbCampoItem, _txtBuscarItem, _btnBuscarItems, _btnNuevoItem, _btnEditarItem, _btnDestinosItem, _btnCostosItem]);

        Panel itemsCard = AppTheme.CreateCard(); itemsCard.Dock = DockStyle.Fill; itemsCard.Padding = new Padding(1);
        _gridItems = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_gridItems, readOnly: true);
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", Width = 65 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sap", HeaderText = "Cód. SAP", Width = 120 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "Prov", HeaderText = "Cód. Proveedor", Width = 140 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "Desc", HeaderText = "Descripción Repuesto", Width = 370 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "DiasU", HeaderText = "Días/Und", Width = 80 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "Entrega", HeaderText = "T. Entrega", Width = 85 });
        _gridItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "Prio", HeaderText = "Prioridad", Width = 75 });
        _gridItems.CellDoubleClick += (_, _) => RunSafe(EditItemAsync);
        itemsCard.Controls.Add(_gridItems);
        itemsLayout.Controls.Add(barItems, 0, 0);
        itemsLayout.Controls.Add(itemsCard, 0, 1);
        tpItems.Controls.Add(itemsLayout);

        // --- TAB 2: GRUPOS ---
        TabPage tpGrupos = new("Grupos Operativos") { BackColor = AppTheme.CanvasLight, Padding = new Padding(8) };
        TableLayoutPanel gLayout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        gLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        gLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));

        Panel gCard = AppTheme.CreateCard("GRUPOS REGISTRADOS"); gCard.Dock = DockStyle.Fill; gCard.Padding = new Padding(6);
        _gridGrupos = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_gridGrupos, readOnly: true);
        _gridGrupos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", Width = 65 });
        _gridGrupos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nombre", HeaderText = "Nombre del Grupo", Width = 230 });
        _gridGrupos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Cant", HeaderText = "Ítems", Width = 85 });
        _gridGrupos.SelectionChanged += (_, _) => OnGrupoSelected();
        gCard.Controls.Add(_gridGrupos);
        _gridGrupos.BringToFront();

        Panel gForm = AppTheme.CreateCard("EDITOR DE GRUPO"); gForm.Dock = DockStyle.Fill;
        FlowLayoutPanel gf = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(4, 10, 4, 4) };
        gf.Controls.Add(new Label { Text = "Nombre del Grupo :", Font = AppTheme.FontBodyBold, AutoSize = true });
        _txtGrupoNombre = AppTheme.CreateTextBox(280, "Ej. LEMO, IMA, EMBAPLAST...");
        _txtGrupoNombre.Margin = new Padding(0, 4, 0, 12);
        gf.Controls.Add(_txtGrupoNombre);

        FlowLayoutPanel gBtns = new() { AutoSize = true, WrapContents = true };
        _btnNuevoGrupo = AppTheme.CreateButton("Nuevo", IconKind.Plus, ButtonVariant.Secondary, (_, _) => { _selectedGrupoId = 0; _txtGrupoNombre.Clear(); _txtGrupoNombre.Focus(); }, "Prepara la creación de un nuevo grupo", ToolTipControl);
        _btnGuardarGrupo = AppTheme.CreateButton("Guardar Grupo", IconKind.Save, ButtonVariant.Success, (_, _) => RunSafe(SaveGrupoAsync, _btnGuardarGrupo), "Guarda el grupo en el catálogo", ToolTipControl);
        _btnEliminarGrupo = AppTheme.CreateButton("Eliminar", IconKind.Trash, ButtonVariant.Danger, (_, _) => RunSafe(DeleteGrupoAsync, _btnEliminarGrupo), "Elimina el grupo seleccionado", ToolTipControl);
        gBtns.Controls.AddRange([_btnNuevoGrupo, _btnGuardarGrupo, _btnEliminarGrupo]);
        gf.Controls.Add(gBtns);
        gForm.Controls.Add(gf);
        gf.BringToFront();
        gLayout.Controls.Add(gCard, 0, 0);
        gLayout.Controls.Add(gForm, 1, 0);
        tpGrupos.Controls.Add(gLayout);

        // --- TAB 3: DESTINOS ---
        TabPage tpDestinos = new("Destinos / Máquinas") { BackColor = AppTheme.CanvasLight, Padding = new Padding(8) };
        TableLayoutPanel dLayout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        dLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        dLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));

        Panel dCard = AppTheme.CreateCard("DESTINOS Y LÍNEAS PRODUCTIVAS"); dCard.Dock = DockStyle.Fill; dCard.Padding = new Padding(6);
        _gridDestinos = new DoubleBufferedDataGridView { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(_gridDestinos, readOnly: true);
        _gridDestinos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", Width = 65 });
        _gridDestinos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nombre", HeaderText = "Destino / Máquina", Width = 260 });
        _gridDestinos.Columns.Add(new DataGridViewTextBoxColumn { Name = "Cant", HeaderText = "Repuestos", Width = 90 });
        _gridDestinos.SelectionChanged += (_, _) => OnDestinoSelected();
        dCard.Controls.Add(_gridDestinos);
        _gridDestinos.BringToFront();

        Panel dForm = AppTheme.CreateCard("EDITOR DE DESTINO"); dForm.Dock = DockStyle.Fill;
        FlowLayoutPanel df = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(4, 10, 4, 4) };
        df.Controls.Add(new Label { Text = "Nombre de Máquina / Centro :", Font = AppTheme.FontBodyBold, AutoSize = true });
        _txtDestinoNombre = AppTheme.CreateTextBox(280, "Ej. ENVASADORA C2000...");
        _txtDestinoNombre.Margin = new Padding(0, 4, 0, 12);
        df.Controls.Add(_txtDestinoNombre);

        FlowLayoutPanel dBtns = new() { AutoSize = true, WrapContents = true };
        _btnNuevoDestino = AppTheme.CreateButton("Nuevo", IconKind.Plus, ButtonVariant.Secondary, (_, _) => { _selectedDestinoId = 0; _txtDestinoNombre.Clear(); _txtDestinoNombre.Focus(); }, "Prepara la creación de un nuevo destino", ToolTipControl);
        _btnGuardarDestino = AppTheme.CreateButton("Guardar Destino", IconKind.Save, ButtonVariant.Success, (_, _) => RunSafe(SaveDestinoAsync, _btnGuardarDestino), "Guarda el destino en el catálogo", ToolTipControl);
        dBtns.Controls.AddRange([_btnNuevoDestino, _btnGuardarDestino]);
        df.Controls.Add(dBtns);
        dForm.Controls.Add(df);
        df.BringToFront();
        dLayout.Controls.Add(dCard, 0, 0);
        dLayout.Controls.Add(dForm, 1, 0);
        tpDestinos.Controls.Add(dLayout);

        // --- TAB 4: PLANTAS Y FIRMANTES ---
        TabPage tpPlantas = new("Plantas y Firmantes (PE / TE)") { BackColor = AppTheme.CanvasLight, Padding = new Padding(8) };
        Panel pCard = AppTheme.CreateCard("PARÁMETROS DE IMPRESIÓN OFICIAL PARA EXCEL Y PDF");
        pCard.Dock = DockStyle.Fill;

        TableLayoutPanel pf = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(6, 10, 6, 6) };
        pf.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
        pf.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 380));

        _cbPlantaCfg = AppTheme.CreateComboBox(160);
        _cbPlantaCfg.DataSource = Enum.GetValues<PlantaCodigo>();
        _cbPlantaCfg.SelectedIndexChanged += (_, _) => PopulatePlantaFields();
        _txtPlantaNombre = AppTheme.CreateTextBox(360);
        _txtGerente = AppTheme.CreateTextBox(360);
        _txtCargoGerente = AppTheme.CreateTextBox(360);
        _txtSubGerente = AppTheme.CreateTextBox(360);
        _txtCargoSubGerente = AppTheme.CreateTextBox(360);
        _txtPara = AppTheme.CreateTextBox(360);
        _txtCc = AppTheme.CreateTextBox(360);
        _btnGuardarPlanta = AppTheme.CreateButton("Guardar Firmantes de Planta", IconKind.Save, ButtonVariant.Success, (_, _) => RunSafe(SavePlantaCfgAsync, _btnGuardarPlanta), "Guarda nombres y destinatarios usados en Excel/PDF oficiales", ToolTipControl);

        AddFormRow(pf, 0, "Planta :", _cbPlantaCfg);
        AddFormRow(pf, 1, "Nombre Descriptivo :", _txtPlantaNombre);
        AddFormRow(pf, 2, "Gerente de Planta :", _txtGerente);
        AddFormRow(pf, 3, "Cargo Gerente :", _txtCargoGerente);
        AddFormRow(pf, 4, "Sub-Gerente Mantención :", _txtSubGerente);
        AddFormRow(pf, 5, "Cargo Sub-Gerente :", _txtCargoSubGerente);
        AddFormRow(pf, 6, "Destinatario PARA :", _txtPara);
        AddFormRow(pf, 7, "Destinatario CC :", _txtCc);
        pf.Controls.Add(_btnGuardarPlanta, 1, 8);

        pCard.Controls.Add(pf);
        pf.BringToFront();
        tpPlantas.Controls.Add(pCard);

        _tabs.TabPages.AddRange([tpItems, tpGrupos, tpDestinos, tpPlantas]);
        Controls.Add(_tabs);
    }

    public override async Task ActivateAsync()
    {
        RefreshPermissions();
        await LoadItemsAsync();
        await LoadGruposAsync();
        await LoadDestinosAsync();
        await LoadPlantasCfgAsync();
    }

    public override void RefreshPermissions()
    {
        EnsureAdminOrWarn(_session, PermisoSistema.EditarMaestroItems, _btnNuevoItem, _btnEditarItem, _btnDestinosItem, _btnCostosItem);
        EnsureAdminOrWarn(_session, PermisoSistema.AdministrarCatalogos, _btnNuevoGrupo, _btnGuardarGrupo, _btnEliminarGrupo, _btnNuevoDestino, _btnGuardarDestino, _btnGuardarPlanta);
    }

    private static void AddFormRow(TableLayoutPanel tbl, int row, string caption, Control ctl)
    {
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        ctl.Margin = new Padding(0, 4, 0, 6);
        tbl.Controls.Add(new Label { Text = caption, Font = AppTheme.FontBodyBold, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 8, 6) }, 0, row);
        tbl.Controls.Add(ctl, 1, row);
    }

    private async Task LoadItemsAsync()
    {
        CampoBusquedaItem campo = _cbCampoItem.SelectedItem is CampoBusquedaItem c ? c : CampoBusquedaItem.CodSap;
        IReadOnlyList<RepuestoItem> items = await _app.SearchItemsAsync(campo, _txtBuscarItem.Text, maxRows: 500);
        _gridItems.Rows.Clear();
        foreach (RepuestoItem item in items)
        {
            int idx = _gridItems.Rows.Add(
                item.IdItem,
                item.CodSap,
                item.CodProveedor,
                item.Descripcion,
                item.DiasStockUnidad.ToString("0.##", CultureInfo.InvariantCulture),
                item.DiasEntrega.ToString("0.##", CultureInfo.InvariantCulture),
                item.Prioridad);
            _gridItems.Rows[idx].Tag = item;
        }

        SetStatus($"Catálogo de repuestos: {items.Count} filas cargadas.");
    }

    private RepuestoItem? SelectedItem() => _gridItems.SelectedRows.Count > 0 ? _gridItems.SelectedRows[0].Tag as RepuestoItem : null;

    private async Task NewItemAsync()
    {
        using ItemEditorDialog dlg = new(_app);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            await LoadItemsAsync();
        }
    }

    private async Task EditItemAsync()
    {
        RepuestoItem? item = SelectedItem();
        if (item is null)
        {
            return;
        }

        using ItemEditorDialog dlg = new(_app, item);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            await LoadItemsAsync();
        }
    }

    private Task OpenDestinosAsync()
    {
        RepuestoItem? item = SelectedItem();
        if (item is null)
        {
            return Task.CompletedTask;
        }

        using ItemDestinosDialog dlg = new(_app, item.IdItem, item.CodSap, item.Descripcion);
        dlg.ShowDialog(this);
        return Task.CompletedTask;
    }

    private Task OpenCostosAsync()
    {
        RepuestoItem? item = SelectedItem();
        if (item is null)
        {
            return Task.CompletedTask;
        }

        using ItemCostosDialog dlg = new(_app, item.IdItem, item.CodSap, item.Descripcion, MonedaCodigo.EURO);
        dlg.ShowDialog(this);
        return Task.CompletedTask;
    }

    private async Task LoadGruposAsync()
    {
        IReadOnlyList<GrupoItem> grupos = await _app.GetGruposAsync();
        _gridGrupos.Rows.Clear();
        foreach (GrupoItem g in grupos)
        {
            int idx = _gridGrupos.Rows.Add(g.IdGrupo, g.Nombre, g.CantidadItems);
            _gridGrupos.Rows[idx].Tag = g;
        }
    }

    private void OnGrupoSelected()
    {
        if (_gridGrupos.SelectedRows.Count == 0 || _gridGrupos.SelectedRows[0].Tag is not GrupoItem g)
        {
            return;
        }

        _selectedGrupoId = g.IdGrupo;
        _txtGrupoNombre.Text = g.Nombre;
    }

    private async Task SaveGrupoAsync()
    {
        GrupoItem saved = await _app.SaveGrupoAsync(new GrupoItem
        {
            IdGrupo = _selectedGrupoId,
            Nombre = _txtGrupoNombre.Text.Trim()
        });
        _selectedGrupoId = saved.IdGrupo;
        SetStatus($"Grupo '{saved.Nombre}' guardado.");
        await LoadGruposAsync();
    }

    private async Task DeleteGrupoAsync()
    {
        if (_selectedGrupoId <= 0)
        {
            return;
        }

        if (MessageBox.Show(this, $"¿Eliminar el grupo '{_txtGrupoNombre.Text}'?", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        await _app.DeleteGrupoAsync(_selectedGrupoId);
        _selectedGrupoId = 0;
        _txtGrupoNombre.Clear();
        await LoadGruposAsync();
    }

    private async Task LoadDestinosAsync()
    {
        IReadOnlyList<DestinoItem> destinos = await _app.GetDestinosCatalogoAsync();
        _gridDestinos.Rows.Clear();
        foreach (DestinoItem d in destinos)
        {
            int idx = _gridDestinos.Rows.Add(d.IdDestino, d.Nombre, d.CantidadItems);
            _gridDestinos.Rows[idx].Tag = d;
        }
    }

    private void OnDestinoSelected()
    {
        if (_gridDestinos.SelectedRows.Count == 0 || _gridDestinos.SelectedRows[0].Tag is not DestinoItem d)
        {
            return;
        }

        _selectedDestinoId = d.IdDestino;
        _txtDestinoNombre.Text = d.Nombre;
    }

    private async Task SaveDestinoAsync()
    {
        DestinoItem saved = await _app.SaveDestinoAsync(new DestinoItem
        {
            IdDestino = _selectedDestinoId,
            Nombre = _txtDestinoNombre.Text.Trim()
        });
        _selectedDestinoId = saved.IdDestino;
        SetStatus($"Destino '{saved.Nombre}' guardado.");
        await LoadDestinosAsync();
    }

    private async Task LoadPlantasCfgAsync()
    {
        _plantasCfg = [.. await _app.GetPlantasConfigAsync()];
        PopulatePlantaFields();
    }

    private void PopulatePlantaFields()
    {
        if (_cbPlantaCfg.SelectedItem is not PlantaCodigo planta)
        {
            return;
        }

        PlantaConfiguracion? cfg = _plantasCfg.FirstOrDefault(p => p.Planta == planta);
        if (cfg is null)
        {
            _txtPlantaNombre.Clear();
            _txtGerente.Clear();
            _txtCargoGerente.Text = "Gerente de Planta";
            _txtSubGerente.Text = "Arturo Romero";
            _txtCargoSubGerente.Text = "Sub-Gerente de Mantención";
            _txtPara.Text = "Catalina Nieto";
            _txtCc.Clear();
            return;
        }

        _txtPlantaNombre.Text = cfg.NombrePlanta;
        _txtGerente.Text = cfg.GerentePlanta;
        _txtCargoGerente.Text = cfg.CargoGerente;
        _txtSubGerente.Text = cfg.SubGerenteMantencion;
        _txtCargoSubGerente.Text = cfg.CargoSubGerente;
        _txtPara.Text = cfg.DestinatarioPara;
        _txtCc.Text = cfg.DestinatarioCc;
    }

    private async Task SavePlantaCfgAsync()
    {
        PlantaCodigo planta = _cbPlantaCfg.SelectedItem is PlantaCodigo p ? p : PlantaCodigo.PE;
        await _app.SavePlantaConfigAsync(new PlantaConfiguracion
        {
            Planta = planta,
            NombrePlanta = _txtPlantaNombre.Text.Trim(),
            GerentePlanta = _txtGerente.Text.Trim(),
            CargoGerente = _txtCargoGerente.Text.Trim(),
            SubGerenteMantencion = _txtSubGerente.Text.Trim(),
            CargoSubGerente = _txtCargoSubGerente.Text.Trim(),
            DestinatarioPara = _txtPara.Text.Trim(),
            DestinatarioCc = _txtCc.Text.Trim()
        });
        SetStatus($"Configuración de firmantes guardada para Planta {planta}.");
        await LoadPlantasCfgAsync();
    }
}
