using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Controls;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Selector rápido de repuestos del catálogo maestro para agregar a cotizaciones o solicitudes.</summary>
public sealed class ItemPickerDialog : Form
{
    private readonly ImportacionesAppService _app;
    private readonly bool _canCreateItem;
    private readonly ToolTip _tip = new();
    private readonly System.Windows.Forms.Timer _searchDebounce;
    private readonly ComboBox _cbCampo;
    private readonly TextBox _txtBuscar;
    private readonly DoubleBufferedDataGridView _grid;
    private readonly Button _btnBuscar;
    private readonly Button _btnNuevo;
    private readonly Button _btnAgregar;
    private readonly Button _btnCerrar;

    public IReadOnlyList<RepuestoItem> SelectedItems { get; private set; } = [];

    public ItemPickerDialog(ImportacionesAppService app, AuthSessionService? session = null)
    {
        _app = app;
        _canCreateItem = session is null || session.HasPermission(PermisoSistema.EditarMaestroItems);
        _searchDebounce = new System.Windows.Forms.Timer { Interval = 220 };
        _searchDebounce.Tick += (_, _) =>
        {
            _searchDebounce.Stop();
            RunSafePicker(SearchAsync);
        };

        Text = "Seleccionar Repuestos del Catálogo";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(880, 535);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        _cbCampo = AppTheme.CreateComboBox(140);
        _cbCampo.Location = new Point(16, 16);
        _cbCampo.DataSource = Enum.GetValues<CampoBusquedaItem>();
        _cbCampo.SelectedIndexChanged += (_, _) => { _searchDebounce.Stop(); RunSafePicker(SearchAsync); };

        _txtBuscar = AppTheme.CreateTextBox(360, "Buscar por código SAP, proveedor o descripción...");
        _txtBuscar.Location = new Point(166, 16);
        _txtBuscar.TextChanged += (_, _) =>
        {
            _searchDebounce.Stop();
            _searchDebounce.Start();
        };
        _txtBuscar.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                _searchDebounce.Stop();
                RunSafePicker(SearchAsync);
            }
        };

        _btnBuscar = AppTheme.CreateButton("Buscar", IconKind.Search, ButtonVariant.Primary, (_, _) => { _searchDebounce.Stop(); RunSafePicker(SearchAsync, _btnBuscar); }, "Buscar en catálogo ITEM", _tip, height: 30);
        _btnBuscar.Location = new Point(536, 14);

        _btnNuevo = AppTheme.CreateButton("Nuevo Ítem", IconKind.Plus, ButtonVariant.Success, (_, _) => CreateNewItem(), "Crear un nuevo repuesto en maestro", _tip, height: 30);
        _btnNuevo.Location = new Point(656, 14);
        _btnNuevo.Enabled = _canCreateItem;

        _grid = new DoubleBufferedDataGridView { Location = new Point(16, 56), Size = new Size(832, 370) };
        AppTheme.StyleGrid(_grid);
        _grid.MultiSelect = true;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IdItem", HeaderText = "ID", Width = 65 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CodSap", HeaderText = "Cod. SAP", Width = 130 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CodProveedor", HeaderText = "Cod. Proveedor", Width = 140 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Descripcion", HeaderText = "Descripción Repuesto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _grid.CellDoubleClick += (_, _) => ConfirmSelection();

        FlowLayoutPanel bar = new()
        {
            Location = new Point(16, 438),
            Size = new Size(832, 44),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        _btnCerrar = AppTheme.CreateButton("Cancelar", IconKind.Close, ButtonVariant.Secondary, (_, _) => { DialogResult = DialogResult.Cancel; Close(); }, "Cerrar", _tip);
        _btnAgregar = AppTheme.CreateButton("Agregar Seleccionados", IconKind.Check, ButtonVariant.Primary, (_, _) => ConfirmSelection(), "Agregar ítems marcados", _tip);
        bar.Controls.AddRange([_btnCerrar, _btnAgregar]);

        Controls.AddRange([_cbCampo, _txtBuscar, _btnBuscar, _btnNuevo, _grid, bar]);
        Load += (_, _) => RunSafePicker(SearchAsync);

        ContextMenuHelper.AttachGridMenu(
            _grid,
            this,
            () => "Selector de Repuestos del Catálogo",
            () => $"Filtro: {_cbCampo.SelectedItem} '{_txtBuscar.Text.Trim()}'",
            onRefresh: () => RunSafePicker(SearchAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Agregar Seleccionado(s)", IconKind.Check, ConfirmSelection, () => _grid.SelectedRows.Count > 0 || _grid.CurrentRow is not null),
                new ContextMenuEntry("Crear Nuevo Repuesto...", IconKind.Plus, CreateNewItem, () => _canCreateItem)
            ]);
    }

    private void RunSafePicker(Func<Task> action, params Control?[] lockedControls)
    {
        _ = AppTheme.RunDialogSafeAsync(this, nameof(ItemPickerDialog), action, lockedControls);
    }

    private async Task SearchAsync()
    {
        CampoBusquedaItem campo = _cbCampo.SelectedItem is CampoBusquedaItem c ? c : CampoBusquedaItem.CodSap;
        IReadOnlyList<RepuestoItem> rows = await _app.SearchItemsAsync(campo, _txtBuscar.Text, 300);
        if (!IsDisposed)
        {
            _grid.DataSource = rows.ToList();
        }
    }

    private void CreateNewItem()
    {
        if (!_canCreateItem)
        {
            MessageBox.Show(this, "Su perfil no permite crear nuevos repuestos en el catálogo.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using ItemEditorDialog dlg = new(_app);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            SelectedItems = [dlg.ResultItem];
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    private void ConfirmSelection()
    {
        List<RepuestoItem> list = [];
        foreach (DataGridViewRow row in _grid.SelectedRows)
        {
            if (row.DataBoundItem is RepuestoItem it)
            {
                list.Add(it);
            }
        }

        if (list.Count == 0 && _grid.CurrentRow?.DataBoundItem is RepuestoItem cur)
        {
            list.Add(cur);
        }

        if (list.Count == 0) return;
        SelectedItems = list;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _searchDebounce.Dispose();
            _tip.Dispose();
        }

        base.Dispose(disposing);
    }
}
