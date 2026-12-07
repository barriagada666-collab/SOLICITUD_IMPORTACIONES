using System.Globalization;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Controls;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Registro de ingresos parciales o totales en bodega por ítem de pedido (equivalente moderno de fringreso).</summary>
public sealed class RecepcionIngresoDialog : Form
{
    private readonly ImportacionesAppService _app;
    private readonly string _idPedido;
    private readonly int _idItem;
    private readonly decimal _solicitado;
    private readonly bool _canManageRecepciones;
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
        decimal solicitado,
        AuthSessionService? session = null)
    {
        _app = app;
        _idPedido = idPedido;
        _idItem = idItem;
        _solicitado = solicitado;
        _canManageRecepciones = session is null || session.HasPermission(PermisoSistema.GestionarRecepciones);

        Text = $"Recepción en Bodega — {idPedido} / {codSap}";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(720, 485);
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

        _btnAdd = AppTheme.CreateButton("Ingresar", IconKind.Plus, ButtonVariant.Success, (_, _) => RunSafeIngreso(AddAsync, _btnAdd), "Registrar entrega en bodega", _tip, height: 29);
        _btnAdd.Location = new Point(546, 106);

        _grid = new DoubleBufferedDataGridView { Location = new Point(16, 150), Size = new Size(672, 228) };
        AppTheme.StyleGrid(_grid);
        _grid.MultiSelect = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "NumeroIngreso", HeaderText = "N° Ingreso", Width = 95 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FechaIngreso", HeaderText = "Fecha Ingreso", Width = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Cantidad", HeaderText = "Cantidad", Width = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Usuario", HeaderText = "Usuario", Width = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Observacion", HeaderText = "Observación", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });

        FlowLayoutPanel bar = new()
        {
            Location = new Point(16, 392),
            Size = new Size(672, 44),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        _btnClose = AppTheme.CreateButton("Cerrar", IconKind.Close, ButtonVariant.Primary, (_, _) => { DialogResult = DialogResult.OK; Close(); }, "Cerrar y actualizar vista", _tip);
        _btnDel = AppTheme.CreateButton("Eliminar Ingreso", IconKind.Trash, ButtonVariant.Danger, (_, _) => RunSafeIngreso(DeleteAsync, _btnDel), "Anular ingreso seleccionado", _tip);
        bar.Controls.AddRange([_btnClose, _btnDel]);
        _grid.SelectionChanged += (_, _) => _btnDel.Enabled = _canManageRecepciones && _grid.CurrentRow?.DataBoundItem is RecepcionItem;

        _txtCantidad.ReadOnly = !_canManageRecepciones;
        _dtpFecha.Enabled = _canManageRecepciones;
        _txtObs.ReadOnly = !_canManageRecepciones;
        _btnAdd.Enabled = _canManageRecepciones;
        _btnDel.Enabled = false;

        Controls.AddRange([lblTop, _lblResumen, lCant, _txtCantidad, lFec, _dtpFecha, lObs, _txtObs, _btnAdd, _grid, bar]);
        Load += (_, _) => RunSafeIngreso(RefreshAsync);

        ContextMenuHelper.AttachGridMenu(
            _grid,
            this,
            () => $"Ingresos Bodega — {idPedido} / {codSap}",
            () => _lblResumen.Text,
            onRefresh: () => RunSafeIngreso(RefreshAsync),
            crudAndExtraActions:
            [
                new ContextMenuEntry("Registrar Ingreso...", IconKind.Plus, () => RunSafeIngreso(AddAsync, _btnAdd), () => _canManageRecepciones),
                new ContextMenuEntry("Eliminar Ingreso Seleccionado...", IconKind.Trash, () => RunSafeIngreso(DeleteAsync, _btnDel), () => _canManageRecepciones && _grid.CurrentRow?.DataBoundItem is RecepcionItem)
            ]);
    }

    private void RunSafeIngreso(Func<Task> action, params Control?[] lockedControls)
    {
        _ = AppTheme.RunDialogSafeAsync(this, nameof(RecepcionIngresoDialog), action, lockedControls);
    }

    private async Task RefreshAsync()
    {
        IReadOnlyList<RecepcionItem> rows = await _app.GetRecepcionesItemAsync(_idPedido, _idItem);
        if (IsDisposed) return;

        _grid.DataSource = rows.ToList();
        decimal recibido = rows.Sum(r => r.Cantidad);
        decimal pendiente = Math.Max(0m, _solicitado - recibido);
        _lblResumen.Text = $"Solicitado: {_solicitado:0.##}   |   Recibido: {recibido:0.##}   |   Pendiente: {pendiente:0.##}";
        _txtCantidad.Text = pendiente > 0m ? pendiente.ToString("0.##", CultureInfo.InvariantCulture) : "0";
        _btnDel.Enabled = _canManageRecepciones && _grid.CurrentRow?.DataBoundItem is RecepcionItem;
    }

    private async Task AddAsync()
    {
        if (!_canManageRecepciones)
        {
            throw new UnauthorizedAccessException("Su perfil no permite registrar ingresos en bodega.");
        }

        if (!AppTheme.TryParseDecimalInput(_txtCantidad.Text, out decimal cant) || cant <= 0m)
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
            AppLogger.Warn($"Validación ingreso bodega ({_idPedido}/{_idItem}): {ex.Message}");
            MessageBox.Show(this, ex.Message, "Validación Bodega", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task DeleteAsync()
    {
        if (!_canManageRecepciones)
        {
            throw new UnauthorizedAccessException("Su perfil no permite eliminar ingresos en bodega.");
        }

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
