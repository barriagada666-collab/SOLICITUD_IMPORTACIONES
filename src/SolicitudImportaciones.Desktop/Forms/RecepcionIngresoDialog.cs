using System.Globalization;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Controls;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Services;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Registro de ingresos parciales o totales en bodega por ítem de pedido (equivalente moderno de fringreso).</summary>
public sealed class RecepcionIngresoDialog : Form
{
    private readonly ImportacionesAppService _app;
    private readonly string _idPedido;
    private readonly int _idItem;
    private readonly decimal _solicitado;
    private readonly ToolTip _tip = new();

    private readonly Label _lblResumen;
    private readonly TextBox _txtCantidad;
    private readonly DateTimePicker _dtpFecha;
    private readonly TextBox _txtObs;
    private readonly DoubleBufferedDataGridView _grid;
    private readonly Button _btnAdd;
    private readonly Button _btnDel;
    private readonly Button _btnClose;

    public RecepcionIngresoDialog(
        ImportacionesAppService app,
        string idPedido,
        string numeroPedidoSap,
        int idItem,
        string codSap,
        string descripcion,
        decimal solicitado)
    {
        _app = app;
        _idPedido = idPedido;
        _idItem = idItem;
        _solicitado = solicitado;

        Text = $"Recepción en Bodega — {idPedido} / {codSap}";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(700, 470);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        Label lblTop = new()
        {
            Text = $"Solicitud: {idPedido}   |   Pedido SAP: {(string.IsNullOrWhiteSpace(numeroPedidoSap) ? "Sin asignar" : numeroPedidoSap)}\nRepuesto: {codSap} — {descripcion}",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.SidebarDark,
            Location = new Point(16, 12),
            Size = new Size(652, 40)
        };

        _lblResumen = new Label
        {
            Font = AppTheme.FontSection,
            ForeColor = AppTheme.AccentBlue,
            Location = new Point(16, 56),
            Size = new Size(652, 24)
        };

        Label lCant = new() { Text = "Cantidad a Ingresar :", Font = AppTheme.FontSmallBold, Location = new Point(16, 88), AutoSize = true };
        _txtCantidad = AppTheme.CreateTextBox(120, "0"); _txtCantidad.Location = new Point(16, 108);

        Label lFec = new() { Text = "Fecha Ingreso :", Font = AppTheme.FontSmallBold, Location = new Point(150, 88), AutoSize = true };
        _dtpFecha = new DateTimePicker { Location = new Point(150, 108), Width = 130, Format = DateTimePickerFormat.Short, Font = AppTheme.FontBody };

        Label lObs = new() { Text = "Observación / Guía :", Font = AppTheme.FontSmallBold, Location = new Point(292, 88), AutoSize = true };
        _txtObs = AppTheme.CreateTextBox(220, "Guía o nota interna"); _txtObs.Location = new Point(292, 108);

        _btnAdd = AppTheme.CreateButton("Ingresar", IconKind.Plus, ButtonVariant.Success, (_, _) => _ = AddAsync(), "Registrar entrega en bodega", _tip, height: 29);
        _btnAdd.Location = new Point(526, 106);

        _grid = new DoubleBufferedDataGridView { Location = new Point(16, 150), Size = new Size(652, 220) };
        AppTheme.StyleGrid(_grid);
        _grid.MultiSelect = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "NumeroIngreso", HeaderText = "N° Ingreso", Width = 95 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FechaIngreso", HeaderText = "Fecha Ingreso", Width = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Cantidad", HeaderText = "Cantidad", Width = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Usuario", HeaderText = "Usuario", Width = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Observacion", HeaderText = "Observación", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });

        FlowLayoutPanel bar = new()
        {
            Location = new Point(16, 384),
            Size = new Size(652, 42),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        _btnClose = AppTheme.CreateButton("Cerrar", IconKind.Close, ButtonVariant.Primary, (_, _) => { DialogResult = DialogResult.OK; Close(); }, "Cerrar y actualizar vista", _tip);
        _btnDel = AppTheme.CreateButton("Eliminar Ingreso", IconKind.Trash, ButtonVariant.Danger, (_, _) => _ = DeleteAsync(), "Anular ingreso seleccionado", _tip);
        bar.Controls.AddRange([_btnClose, _btnDel]);

        Controls.AddRange([lblTop, _lblResumen, lCant, _txtCantidad, lFec, _dtpFecha, lObs, _txtObs, _btnAdd, _grid, bar]);
        Load += (_, _) => _ = RefreshAsync();

        ContextMenuHelper.AttachGridMenu(
            _grid,
            this,
            () => $"Ingresos Bodega — {idPedido} / {codSap}",
            () => _lblResumen.Text,
            onRefresh: () => _ = RefreshAsync(),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Registrar Ingreso...", IconKind.Plus, () => _ = AddAsync()),
                new ContextMenuEntry("Eliminar Ingreso Seleccionado...", IconKind.Trash, () => _ = DeleteAsync(), () => _grid.CurrentRow?.DataBoundItem is RecepcionItem)
            ]);
    }

    private async Task RefreshAsync()
    {
        IReadOnlyList<RecepcionItem> rows = await _app.GetRecepcionesItemAsync(_idPedido, _idItem);
        _grid.DataSource = rows.ToList();
        decimal recibido = rows.Sum(r => r.Cantidad);
        decimal pendiente = Math.Max(0m, _solicitado - recibido);
        _lblResumen.Text = $"Solicitado: {_solicitado:0.##}   |   Recibido: {recibido:0.##}   |   Pendiente: {pendiente:0.##}";
        _txtCantidad.Text = pendiente > 0m ? pendiente.ToString("0.##", CultureInfo.InvariantCulture) : "0";
    }

    private async Task AddAsync()
    {
        decimal cant = DomainNormalizer.ParseFlexibleDecimal(_txtCantidad.Text);
        if (cant <= 0m)
        {
            MessageBox.Show(this, "Ingrese una cantidad válida mayor a cero.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            await _app.RegisterRecepcionAsync(new RecepcionItem
            {
                IdPedido = _idPedido,
                IdItem = _idItem,
                FechaIngreso = DateOnly.FromDateTime(_dtpFecha.Value),
                Cantidad = cant,
                Observacion = _txtObs.Text.Trim()
            });
            _txtObs.Clear();
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Validación Bodega", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task DeleteAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not RecepcionItem sel) return;
        DialogResult confirm = MessageBox.Show(this, $"¿Eliminar el ingreso N° {sel.NumeroIngreso}?", "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;
        await _app.DeleteRecepcionAsync(_idPedido, _idItem, sel.NumeroIngreso);
        await RefreshAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
