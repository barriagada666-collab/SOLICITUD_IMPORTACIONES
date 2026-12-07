using System.Globalization;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Controls;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Historial y selector de costos históricos por ítem y moneda (equivalente moderno de frlista).</summary>
public sealed class ItemCostosDialog : Form
{
    private readonly ImportacionesAppService _app;
    private readonly int _idItem;
    private readonly string _codSap;
    private readonly bool _canEdit;
    private readonly ToolTip _tip = new();

    private readonly ComboBox _cbMoneda;
    private readonly DateTimePicker _dtpFecha;
    private readonly TextBox _txtCosto;
    private readonly DoubleBufferedDataGridView _grid;
    private readonly Button _btnAdd;
    private readonly Button _btnDel;
    private readonly Button _btnUse;
    private readonly Button _btnClose;

    public decimal SelectedCosto { get; private set; }
    public MonedaCodigo SelectedMoneda { get; private set; } = MonedaCodigo.EURO;

    public ItemCostosDialog(ImportacionesAppService app, int idItem, string codSap, string descripcion, MonedaCodigo monedaDefault, AuthSessionService? session = null)
    {
        _app = app;
        _idItem = idItem;
        _codSap = codSap;
        _canEdit = session is null || session.HasPermission(PermisoSistema.EditarMaestroItems);
        SelectedMoneda = monedaDefault;

        Text = $"Historial de Costos — {codSap}";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(740, 480);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        Label lblHead = new()
        {
            Text = $"{codSap} — {descripcion}",
            Font = AppTheme.FontSection,
            ForeColor = AppTheme.SidebarDark,
            Location = new Point(16, 12),
            Size = new Size(672, 26)
        };

        Label lMon = new() { Text = "Moneda :", Font = AppTheme.FontSmallBold, Location = new Point(16, 48), AutoSize = true };
        _cbMoneda = AppTheme.CreateComboBox(120);
        _cbMoneda.Location = new Point(16, 68);
        _cbMoneda.DataSource = Enum.GetValues<MonedaCodigo>();
        _cbMoneda.SelectedItem = monedaDefault;

        Label lFec = new() { Text = "Fecha :", Font = AppTheme.FontSmallBold, Location = new Point(150, 48), AutoSize = true };
        _dtpFecha = new DateTimePicker { Location = new Point(150, 68), Width = 140, Format = DateTimePickerFormat.Short, Font = AppTheme.FontBody };

        Label lVal = new() { Text = "Valor Costo Unitario :", Font = AppTheme.FontSmallBold, Location = new Point(304, 48), AutoSize = true };
        _txtCosto = AppTheme.CreateTextBox(150, "0.0000");
        _txtCosto.Location = new Point(304, 68);

        _btnAdd = AppTheme.CreateButton("Agregar Precio", IconKind.Plus, ButtonVariant.Success, (_, _) => RunSafeCostos(AddAsync, _btnAdd), "Registrar nuevo costo histórico", _tip, height: 29);
        _btnAdd.Location = new Point(468, 66);

        _grid = new DoubleBufferedDataGridView { Location = new Point(16, 112), Size = new Size(692, 268) };
        AppTheme.StyleGrid(_grid);
        _grid.MultiSelect = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IdCosto", HeaderText = "ID", Width = 60 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CodSap", HeaderText = "Cod SAP", Width = 130 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Fecha", HeaderText = "Fecha", Width = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Moneda", HeaderText = "Moneda", Width = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = "CostoUnitario",
            HeaderText = "Costo Unitario",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            DefaultCellStyle = new DataGridViewCellStyle { Format = "N4", Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        _grid.CellDoubleClick += (_, _) => UseAndClose();
        _grid.SelectionChanged += (_, _) => UpdateActionButtons();

        FlowLayoutPanel bar = new()
        {
            Location = new Point(16, 390),
            Size = new Size(692, 44),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        _btnClose = AppTheme.CreateButton("Cerrar", IconKind.Close, ButtonVariant.Secondary, (_, _) => { DialogResult = DialogResult.Cancel; Close(); }, "Cerrar", _tip);
        _btnUse = AppTheme.CreateButton("Usar Seleccionado", IconKind.Check, ButtonVariant.Primary, (_, _) => UseAndClose(), "Aplicar precio y moneda seleccionados a la línea", _tip);
        _btnDel = AppTheme.CreateButton("Eliminar Costo", IconKind.Trash, ButtonVariant.Danger, (_, _) => RunSafeCostos(DeleteAsync, _btnDel), "Eliminar costo seleccionado", _tip);
        bar.Controls.AddRange([_btnClose, _btnUse, _btnDel]);

        _cbMoneda.Enabled = _canEdit;
        _dtpFecha.Enabled = _canEdit;
        _txtCosto.ReadOnly = !_canEdit;
        _btnAdd.Enabled = _canEdit;
        UpdateActionButtons();

        Controls.AddRange([lblHead, lMon, _cbMoneda, lFec, _dtpFecha, lVal, _txtCosto, _btnAdd, _grid, bar]);
        Load += (_, _) => RunSafeCostos(RefreshAsync);

        ContextMenuHelper.AttachGridMenu(
            _grid,
            this,
            () => $"Historial de Costos — {_codSap}",
            () => lblHead.Text,
            onRefresh: () => RunSafeCostos(RefreshAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Agregar Precio Ingresado", IconKind.Plus, () => RunSafeCostos(AddAsync, _btnAdd), () => _canEdit),
                new ContextMenuEntry("Usar Precio Seleccionado", IconKind.Check, UseAndClose, () => _grid.CurrentRow?.DataBoundItem is CostoItem),
                new ContextMenuEntry("Eliminar Costo Seleccionado...", IconKind.Trash, () => RunSafeCostos(DeleteAsync, _btnDel), () => _canEdit && _grid.CurrentRow?.DataBoundItem is CostoItem)
            ]);
    }

    private void RunSafeCostos(Func<Task> action, params Control?[] lockedControls)
    {
        _ = AppTheme.RunDialogSafeAsync(this, nameof(ItemCostosDialog), action, lockedControls);
    }

    private void UpdateActionButtons()
    {
        bool hasRow = _grid.CurrentRow?.DataBoundItem is CostoItem;
        _btnDel.Enabled = _canEdit && hasRow;
        _btnUse.Enabled = hasRow || !string.IsNullOrWhiteSpace(_txtCosto.Text);
    }

    private async Task RefreshAsync()
    {
        IReadOnlyList<CostoItem> rows = await _app.GetCostosPorItemAsync(_idItem);
        if (!IsDisposed)
        {
            _grid.DataSource = rows.ToList();
            UpdateActionButtons();
        }
    }

    private async Task AddAsync()
    {
        if (!_canEdit)
        {
            throw new UnauthorizedAccessException("Su perfil no permite agregar costos históricos.");
        }

        if (!AppTheme.TryParseDecimalInput(_txtCosto.Text, out decimal val) || val <= 0m)
        {
            MessageBox.Show(this, "Ingrese un valor de costo válido mayor a cero.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        MonedaCodigo mon = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;
        await _app.AddCostoItemAsync(new CostoItem
        {
            IdItem = _idItem,
            CodSap = _codSap,
            Fecha = DateOnly.FromDateTime(_dtpFecha.Value),
            Moneda = mon,
            CostoUnitario = val
        });
        _txtCosto.Clear();
        await RefreshAsync();
    }

    private async Task DeleteAsync()
    {
        if (!_canEdit)
        {
            throw new UnauthorizedAccessException("Su perfil no permite eliminar costos históricos.");
        }

        if (_grid.CurrentRow?.DataBoundItem is not CostoItem sel) return;
        DialogResult confirm = MessageBox.Show(this, $"¿Eliminar el registro de costo {sel.Moneda} {sel.CostoUnitario:N4}?", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        await _app.DeleteCostoItemAsync(_idItem, sel.IdCosto);
        await RefreshAsync();
    }

    private void UseAndClose()
    {
        if (_grid.CurrentRow?.DataBoundItem is CostoItem sel)
        {
            SelectedCosto = sel.CostoUnitario;
            SelectedMoneda = sel.Moneda;
            DialogResult = DialogResult.OK;
            Close();
        }
        else
        {
            if (AppTheme.TryParseDecimalInput(_txtCosto.Text, out decimal typed) && typed > 0m)
            {
                SelectedCosto = typed;
                SelectedMoneda = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                MessageBox.Show(this, "Seleccione un costo de la tabla o ingrese un valor numérico positivo.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
