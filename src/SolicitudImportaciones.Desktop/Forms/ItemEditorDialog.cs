using System.Globalization;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Services;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Editor modal de repuesto maestro (ITEM).</summary>
public sealed class ItemEditorDialog : Form
{
    private readonly ImportacionesAppService _app;
    private readonly RepuestoItem _item;
    private readonly ToolTip _tip = new();

    private readonly TextBox _txtSap;
    private readonly TextBox _txtProv;
    private readonly TextBox _txtDesc;
    private readonly TextBox _txtDiasStock;
    private readonly TextBox _txtDiasEntrega;
    private readonly NumericUpDown _nudPrioridad;
    private readonly Button _btnSave;
    private readonly Button _btnCancel;

    public RepuestoItem ResultItem { get; private set; }

    public ItemEditorDialog(ImportacionesAppService app, RepuestoItem? existing = null)
    {
        _app = app;
        _item = existing ?? new RepuestoItem();
        ResultItem = _item;

        Text = existing is null ? "Nuevo Repuesto" : $"Editar Repuesto #{existing.IdItem}";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(540, 355);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        Label l1 = new() { Text = "Código SAP :", Font = AppTheme.FontBodyBold, Location = new Point(20, 18), AutoSize = true };
        _txtSap = AppTheme.CreateTextBox(210); _txtSap.Location = new Point(20, 40); _txtSap.Text = _item.CodSap;

        Label l2 = new() { Text = "Código Proveedor :", Font = AppTheme.FontBodyBold, Location = new Point(250, 18), AutoSize = true };
        _txtProv = AppTheme.CreateTextBox(234); _txtProv.Location = new Point(250, 40); _txtProv.Text = _item.CodProveedor;

        Label l3 = new() { Text = "Descripción Técnica :", Font = AppTheme.FontBodyBold, Location = new Point(20, 76), AutoSize = true };
        _txtDesc = AppTheme.CreateTextBox(464); _txtDesc.Location = new Point(20, 98); _txtDesc.Text = _item.Descripcion;

        Label l4 = new() { Text = "Días Stock x Unidad :", Font = AppTheme.FontBodyBold, Location = new Point(20, 136), AutoSize = true };
        _txtDiasStock = AppTheme.CreateTextBox(140); _txtDiasStock.Location = new Point(20, 158);
        _txtDiasStock.Text = _item.DiasStockUnidad.ToString("0.##", CultureInfo.InvariantCulture);

        Label l5 = new() { Text = "Tiempo Entrega (días) :", Font = AppTheme.FontBodyBold, Location = new Point(180, 136), AutoSize = true };
        _txtDiasEntrega = AppTheme.CreateTextBox(140); _txtDiasEntrega.Location = new Point(180, 158);
        _txtDiasEntrega.Text = _item.DiasEntrega.ToString("0.##", CultureInfo.InvariantCulture);

        Label l6 = new() { Text = "Prioridad (0-99) :", Font = AppTheme.FontBodyBold, Location = new Point(340, 136), AutoSize = true };
        _nudPrioridad = new NumericUpDown
        {
            Location = new Point(340, 158),
            Width = 144,
            Minimum = 0,
            Maximum = 99,
            Value = Math.Clamp(_item.Prioridad, 0, 99),
            Font = AppTheme.FontBody
        };

        FlowLayoutPanel bar = new()
        {
            Location = new Point(20, 232),
            Size = new Size(464, 44),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        _btnSave = AppTheme.CreateButton("Guardar Repuesto", IconKind.Save, ButtonVariant.Success, OnSaveClick, "Guardar cambios en maestro ITEM", _tip);
        _btnCancel = AppTheme.CreateButton("Cancelar", IconKind.Close, ButtonVariant.Secondary, (_, _) => { DialogResult = DialogResult.Cancel; Close(); }, "Cancelar", _tip);
        bar.Controls.AddRange([_btnSave, _btnCancel]);

        Controls.AddRange([l1, _txtSap, l2, _txtProv, l3, _txtDesc, l4, _txtDiasStock, l5, _txtDiasEntrega, l6, _nudPrioridad, bar]);
        AcceptButton = _btnSave;
        CancelButton = _btnCancel;

        ContextMenuHelper.AttachContainerMenu(
            this,
            this,
            Text,
            () => _txtSap.Text.Trim(),
            () =>
            [
                ("ID Ítem", _item.IdItem.ToString(CultureInfo.InvariantCulture)),
                ("Código SAP", _txtSap.Text.Trim()),
                ("Código Proveedor", _txtProv.Text.Trim()),
                ("Descripción", _txtDesc.Text.Trim()),
                ("Días Stock / Unidad", _txtDiasStock.Text.Trim()),
                ("Tiempo Entrega (días)", _txtDiasEntrega.Text.Trim()),
                ("Prioridad", _nudPrioridad.Value.ToString(CultureInfo.InvariantCulture))
            ],
            null,
            new ContextMenuEntry("Guardar Repuesto", IconKind.Save, () => _ = SaveAsync()));
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        _ = SaveAsync();
    }

    private async Task SaveAsync()
    {
        if (!_btnSave.Enabled) return;
        string codSap = _txtSap.Text.Trim().ToUpperInvariant();
        string desc = _txtDesc.Text.Trim();
        if (string.IsNullOrWhiteSpace(codSap))
        {
            MessageBox.Show(this, "El Código SAP es obligatorio.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _txtSap.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(desc))
        {
            MessageBox.Show(this, "La Descripción Técnica es obligatoria.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _txtDesc.Focus();
            return;
        }

        if (!AppTheme.TryParseDecimalInput(_txtDiasStock.Text, out decimal diasStock) || diasStock < 0m)
        {
            MessageBox.Show(this, "Ingrese un número válido (>= 0) para 'Días Stock x Unidad'.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _txtDiasStock.Focus();
            return;
        }

        if (!AppTheme.TryParseDecimalInput(_txtDiasEntrega.Text, out decimal diasEntrega) || diasEntrega < 0m)
        {
            MessageBox.Show(this, "Ingrese un número válido (>= 0) para 'Tiempo Entrega (días)'.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _txtDiasEntrega.Focus();
            return;
        }

        _btnSave.Enabled = false;
        try
        {
            RepuestoItem candidate = new()
            {
                IdItem = _item.IdItem,
                CodSap = codSap,
                CodProveedor = _txtProv.Text.Trim(),
                Descripcion = desc,
                DiasStockUnidad = diasStock,
                DiasEntrega = diasEntrega,
                Prioridad = (int)_nudPrioridad.Value
            };

            ResultItem = await _app.SaveItemAsync(candidate);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            AppLogger.Warn($"Error al guardar repuesto '{codSap}': {ex.Message}");
            MessageBox.Show(this, ex.Message, "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!IsDisposed) _btnSave.Enabled = true;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
