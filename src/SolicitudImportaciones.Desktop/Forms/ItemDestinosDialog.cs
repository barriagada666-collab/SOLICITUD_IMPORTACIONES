using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Controls;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Selector y gestor de destinos asociados a un repuesto (equivalente moderno de frdestinos).</summary>
public sealed class ItemDestinosDialog : Form
{
    private readonly ImportacionesAppService _app;
    private readonly int _idItem;
    private readonly bool _canAssign;
    private readonly bool _canCreateCatalog;
    private readonly ToolTip _tip = new();

    private readonly ComboBox _cbCatalogo;
    private readonly TextBox _txtNuevoDestino;
    private readonly DoubleBufferedDataGridView _grid;
    private readonly Button _btnAsignar;
    private readonly Button _btnCrear;
    private readonly Button _btnQuitar;
    private readonly Button _btnSeleccionar;
    private readonly Button _btnCerrar;

    public string SelectedDestino { get; private set; } = string.Empty;

    public ItemDestinosDialog(ImportacionesAppService app, int idItem, string codSap, string descripcion, AuthSessionService? session = null)
    {
        _app = app;
        _idItem = idItem;
        _canAssign = session is null || session.HasPermission(PermisoSistema.EditarMaestroItems);
        _canCreateCatalog = _canAssign && (session is null || session.HasPermission(PermisoSistema.AdministrarCatalogos));

        Text = $"Destinos del Repuesto — {codSap}";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(740, 495);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        Label lblHead = new()
        {
            Text = $"{codSap} — {descripcion}",
            Font = AppTheme.FontSection,
            ForeColor = AppTheme.SidebarDark,
            Location = new Point(16, 12),
            Size = new Size(670, 26)
        };

        Label lCat = new() { Text = "Destino existente :", Font = AppTheme.FontSmallBold, Location = new Point(16, 46), AutoSize = true };
        _cbCatalogo = AppTheme.CreateComboBox(360);
        _cbCatalogo.Location = new Point(16, 66);
        _btnAsignar = AppTheme.CreateButton("Asignar", IconKind.Link, ButtonVariant.Primary, (_, _) => RunSafeDestinos(AssignAsync, _btnAsignar), "Vincular destino existente al repuesto", _tip, height: 29);
        _btnAsignar.Location = new Point(386, 64);

        Label lNew = new() { Text = "Nuevo destino / máquina :", Font = AppTheme.FontSmallBold, Location = new Point(16, 102), AutoSize = true };
        _txtNuevoDestino = AppTheme.CreateTextBox(360, "Ej: LEMO 117 / IMA C24");
        _txtNuevoDestino.Location = new Point(16, 122);
        _btnCrear = AppTheme.CreateButton("Crear y Asignar", IconKind.Plus, ButtonVariant.Success, (_, _) => RunSafeDestinos(CreateAndAssignAsync, _btnCrear), "Crear nuevo destino y asociarlo", _tip, height: 29);
        _btnCrear.Location = new Point(386, 120);

        _grid = new DoubleBufferedDataGridView { Location = new Point(16, 162), Size = new Size(692, 230) };
        AppTheme.StyleGrid(_grid);
        _grid.MultiSelect = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IdDestino", HeaderText = "ID", Width = 80 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Nombre", HeaderText = "Destino / Máquina Asociada", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _grid.CellDoubleClick += (_, _) => SelectAndClose();
        _grid.SelectionChanged += (_, _) => UpdateButtons();

        FlowLayoutPanel bar = new()
        {
            Location = new Point(16, 404),
            Size = new Size(692, 44),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        _btnCerrar = AppTheme.CreateButton("Cerrar", IconKind.Close, ButtonVariant.Secondary, (_, _) => { DialogResult = DialogResult.Cancel; Close(); }, "Cerrar sin seleccionar", _tip);
        _btnSeleccionar = AppTheme.CreateButton("Usar Destino", IconKind.Check, ButtonVariant.Primary, (_, _) => SelectAndClose(), "Aplicar destino seleccionado a la línea", _tip);
        _btnQuitar = AppTheme.CreateButton("Quitar Vínculo", IconKind.Trash, ButtonVariant.Danger, (_, _) => RunSafeDestinos(RemoveAsync, _btnQuitar), "Desvincular destino seleccionado", _tip);
        bar.Controls.AddRange([_btnCerrar, _btnSeleccionar, _btnQuitar]);

        _cbCatalogo.Enabled = _canAssign;
        _btnAsignar.Enabled = _canAssign;
        _txtNuevoDestino.ReadOnly = !_canCreateCatalog;
        _btnCrear.Enabled = _canCreateCatalog;
        UpdateButtons();

        Controls.AddRange([lblHead, lCat, _cbCatalogo, _btnAsignar, lNew, _txtNuevoDestino, _btnCrear, _grid, bar]);
        Load += (_, _) => RunSafeDestinos(RefreshAsync);

        ContextMenuHelper.AttachGridMenu(
            _grid,
            this,
            () => $"Destinos / Máquinas — {codSap}",
            () => $"{codSap} — {descripcion}",
            onRefresh: () => RunSafeDestinos(RefreshAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Asignar Destino Seleccionado", IconKind.Link, () => RunSafeDestinos(AssignAsync, _btnAsignar), () => _canAssign && _cbCatalogo.SelectedItem is DestinoItem),
                new ContextMenuEntry("Crear y Asignar Destino...", IconKind.Plus, () => RunSafeDestinos(CreateAndAssignAsync, _btnCrear), () => _canCreateCatalog && !string.IsNullOrWhiteSpace(_txtNuevoDestino.Text)),
                new ContextMenuEntry("Usar Destino en Línea", IconKind.Check, SelectAndClose, () => _grid.CurrentRow?.DataBoundItem is DestinoItem || _cbCatalogo.SelectedItem is DestinoItem),
                new ContextMenuEntry("Quitar Vínculo Seleccionado", IconKind.Trash, () => RunSafeDestinos(RemoveAsync, _btnQuitar), () => _canAssign && _grid.CurrentRow?.DataBoundItem is DestinoItem)
            ]);
    }

    private void RunSafeDestinos(Func<Task> action, params Control?[] lockedControls)
    {
        _ = AppTheme.RunDialogSafeAsync(this, nameof(ItemDestinosDialog), action, lockedControls);
    }

    private void UpdateButtons()
    {
        bool hasAssigned = _grid.CurrentRow?.DataBoundItem is DestinoItem;
        _btnQuitar.Enabled = _canAssign && hasAssigned;
        _btnSeleccionar.Enabled = hasAssigned || _cbCatalogo.SelectedItem is DestinoItem;
    }

    private async Task RefreshAsync()
    {
        IReadOnlyList<DestinoItem> cat = await _app.GetDestinosCatalogoAsync();
        IReadOnlyList<DestinoItem> assigned = await _app.GetDestinosPorItemAsync(_idItem);
        if (!IsDisposed)
        {
            _cbCatalogo.DataSource = cat.ToList();
            _cbCatalogo.DisplayMember = "Nombre";
            _cbCatalogo.ValueMember = "IdDestino";
            _grid.DataSource = assigned.ToList();
            UpdateButtons();
        }
    }

    private async Task AssignAsync()
    {
        if (_cbCatalogo.SelectedItem is not DestinoItem sel) return;
        await _app.AssignDestinoToItemAsync(_idItem, sel.IdDestino);
        await RefreshAsync();
    }

    private async Task CreateAndAssignAsync()
    {
        if (string.IsNullOrWhiteSpace(_txtNuevoDestino.Text)) return;
        DestinoItem created = await _app.SaveDestinoAsync(new DestinoItem { Nombre = _txtNuevoDestino.Text.Trim() });
        await _app.AssignDestinoToItemAsync(_idItem, created.IdDestino);
        _txtNuevoDestino.Clear();
        await RefreshAsync();
    }

    private async Task RemoveAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DestinoItem sel) return;
        await _app.RemoveDestinoFromItemAsync(_idItem, sel.IdDestino);
        await RefreshAsync();
    }

    private void SelectAndClose()
    {
        if (_grid.CurrentRow?.DataBoundItem is DestinoItem rowDest)
        {
            SelectedDestino = rowDest.Nombre;
            DialogResult = DialogResult.OK;
            Close();
        }
        else if (_cbCatalogo.SelectedItem is DestinoItem catDest)
        {
            SelectedDestino = catDest.Nombre;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
