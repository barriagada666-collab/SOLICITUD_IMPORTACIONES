using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Controls;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Detalle de solicitudes de importación con saldo pendiente para un repuesto (equivalente de frPedidos).</summary>
public sealed class ItemPendientesDialog : Form
{
    private readonly ImportacionesAppService _app;
    private readonly int _idItem;
    private readonly ToolTip _tip = new();
    private readonly DoubleBufferedDataGridView _grid;

    public ItemPendientesDialog(ImportacionesAppService app, int idItem, string codSap, string descripcion)
    {
        _app = app;
        _idItem = idItem;

        Text = $"Pedidos Pendientes — {codSap}";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(760, 425);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        Label lblHead = new()
        {
            Text = $"Repuesto: {codSap} — {descripcion}",
            Font = AppTheme.FontSection,
            ForeColor = AppTheme.SidebarDark,
            Location = new Point(16, 14),
            Size = new Size(712, 26)
        };

        _grid = new DoubleBufferedDataGridView { Location = new Point(16, 48), Size = new Size(712, 272) };
        AppTheme.StyleGrid(_grid);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IdPedido", HeaderText = "ID Pedido", Width = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "NumeroPedidoSap", HeaderText = "N° Pedido SAP", Width = 120 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FechaPedido", HeaderText = "Fecha", Width = 105 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CantidadSolicitada", HeaderText = "Solicitado", Width = 110 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CantidadRecibida", HeaderText = "Recibido", Width = 110 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CantidadPendiente", HeaderText = "Pendiente", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });

        Button btnClose = AppTheme.CreateButton("Cerrar", IconKind.Close, ButtonVariant.Primary, (_, _) => Close(), "Cerrar ventana", _tip);
        btnClose.Location = new Point(628, 332);

        Controls.AddRange([lblHead, _grid, btnClose]);
        Load += (_, _) => _ = AppTheme.RunDialogSafeAsync(this, nameof(ItemPendientesDialog), LoadRowsAsync);

        ContextMenuHelper.AttachGridMenu(
            _grid,
            this,
            () => $"Pedidos Pendientes — {codSap}",
            () => $"{codSap} — {descripcion}",
            onRefresh: () => _ = AppTheme.RunDialogSafeAsync(this, nameof(ItemPendientesDialog), LoadRowsAsync));
    }

    private async Task LoadRowsAsync()
    {
        IReadOnlyList<ItemPendienteDetalle> rows = await _app.GetPedidosPendientesPorItemAsync(_idItem);
        if (!IsDisposed)
        {
            _grid.DataSource = rows.ToList();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
