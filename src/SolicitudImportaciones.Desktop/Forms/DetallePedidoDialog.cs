using System.Globalization;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Editor modal CRUD completo de una línea de detalle de Solicitud PE / TE.</summary>
public sealed class DetallePedidoDialog : Form
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly DetallePedido _source;
    private readonly ToolTip _tip = new();

    private readonly NumericUpDown _nudPosicion;
    private readonly TextBox _txtCodSap;
    private readonly TextBox _txtCodProv;
    private readonly ComboBox _cbMoneda;
    private readonly TextBox _txtDescripcion;
    private readonly ComboBox _cbDestino;
    private readonly Button _btnDestinoCat;
    private readonly TextBox _txtProforma;
    private readonly TextBox _txtPathProforma;
    private readonly Button _btnBrowseProforma;
    private readonly TextBox _txtCantidad;
    private readonly TextBox _txtValor;
    private readonly Button _btnCostoHist;
    private readonly Label _lblTotalPreview;
    private readonly Button _btnSave;
    private readonly Button _btnCancel;

    public int ResultPosicion { get; private set; }
    public string ResultCodSap { get; private set; } = string.Empty;
    public string ResultCodProveedor { get; private set; } = string.Empty;
    public string ResultDescripcion { get; private set; } = string.Empty;
    public string ResultDestino { get; private set; } = string.Empty;
    public string ResultProforma { get; private set; } = string.Empty;
    public string ResultPathProforma { get; private set; } = string.Empty;
    public decimal ResultCantidad { get; private set; }
    public decimal ResultCostoUnitario { get; private set; }
    public MonedaCodigo ResultMoneda { get; private set; }

    public DetallePedidoDialog(
        ImportacionesAppService app,
        AuthSessionService session,
        DetallePedido line,
        int maxPosicion)
    {
        ArgumentNullException.ThrowIfNull(line);
        _app = app;
        _session = session;
        _source = line;

        Text = $"Modificar Línea N° {Math.Max(1, line.Posicion)} — {line.CodSap}";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(760, 472);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 7
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Fila 1: Orden, Cod. SAP, Cod. Prov., Moneda
        TableLayoutPanel row1 = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4, RowCount = 2 };
        row1.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 102));
        row1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        row1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        row1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));

        row1.Controls.Add(MakeLbl("N° / Orden :"), 0, 0);
        row1.Controls.Add(MakeLbl("Cod. SAP (*) :"), 1, 0);
        row1.Controls.Add(MakeLbl("Cod. Proveedor :"), 2, 0);
        row1.Controls.Add(MakeLbl("Moneda :"), 3, 0);

        int maxPos = Math.Max(1, maxPosicion);
        _nudPosicion = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Minimum = 1,
            Maximum = maxPos,
            Value = Math.Clamp(line.Posicion <= 0 ? 1 : line.Posicion, 1, maxPos),
            Font = AppTheme.FontBody,
            Margin = new Padding(0, 2, 10, 6)
        };
        _txtCodSap = AppTheme.CreateTextBox(180); _txtCodSap.Dock = DockStyle.Fill; _txtCodSap.Margin = new Padding(0, 2, 10, 6); _txtCodSap.Text = line.CodSap;
        _txtCodProv = AppTheme.CreateTextBox(180); _txtCodProv.Dock = DockStyle.Fill; _txtCodProv.Margin = new Padding(0, 2, 10, 6); _txtCodProv.Text = line.CodProveedor;
        _cbMoneda = AppTheme.CreateComboBox(140); _cbMoneda.Dock = DockStyle.Fill; _cbMoneda.Margin = new Padding(0, 2, 0, 6);
        _cbMoneda.DataSource = Enum.GetValues<MonedaCodigo>();
        _cbMoneda.SelectedItem = line.Moneda;

        row1.Controls.Add(_nudPosicion, 0, 1);
        row1.Controls.Add(_txtCodSap, 1, 1);
        row1.Controls.Add(_txtCodProv, 2, 1);
        row1.Controls.Add(_cbMoneda, 3, 1);

        // Fila 2: Denominación
        Panel row2 = new() { Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 2, 0, 6) };
        Label lblDesc = MakeLbl("Denominación (*) :");
        lblDesc.Dock = DockStyle.Top;
        _txtDescripcion = new TextBox
        {
            Dock = DockStyle.Top,
            Multiline = true,
            Height = 56,
            ScrollBars = ScrollBars.Vertical,
            Font = AppTheme.FontBody,
            BorderStyle = BorderStyle.FixedSingle,
            Text = line.Descripcion
        };
        row2.Controls.Add(_txtDescripcion);
        row2.Controls.Add(lblDesc);

        // Fila 3: Destino + Catálogo Destinos
        TableLayoutPanel row3 = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 2 };
        row3.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row3.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row3.Controls.Add(MakeLbl("Destino / Máquina :"), 0, 0);

        _cbDestino = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDown,
            Font = AppTheme.FontBody,
            Text = line.Destino,
            Margin = new Padding(0, 2, 10, 6)
        };
        _btnDestinoCat = AppTheme.CreateButton("Catálogo Destinos", IconKind.Tag, ButtonVariant.Secondary, (_, _) => ChooseCatalogDestino(), "Seleccionar desde catálogo de destinos", _tip, height: 30);
        _btnDestinoCat.Margin = new Padding(0, 1, 0, 6);
        row3.Controls.Add(_cbDestino, 0, 1);
        row3.Controls.Add(_btnDestinoCat, 1, 1);

        // Fila 4: Proforma + Ruta Proforma
        TableLayoutPanel row4 = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, RowCount = 2 };
        row4.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        row4.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row4.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row4.Controls.Add(MakeLbl("Proforma :"), 0, 0);
        row4.Controls.Add(MakeLbl("Archivo Proforma (opcional) :"), 1, 0);

        _txtProforma = AppTheme.CreateTextBox(180); _txtProforma.Dock = DockStyle.Fill; _txtProforma.Margin = new Padding(0, 2, 10, 6); _txtProforma.Text = line.Proforma;
        _txtPathProforma = AppTheme.CreateTextBox(260); _txtPathProforma.Dock = DockStyle.Fill; _txtPathProforma.Margin = new Padding(0, 2, 10, 6); _txtPathProforma.Text = line.PathProforma;
        _btnBrowseProforma = AppTheme.CreateButton("Examinar...", IconKind.Folder, ButtonVariant.Secondary, (_, _) => BrowseProforma(), "Seleccionar archivo de proforma", _tip, height: 30);
        _btnBrowseProforma.Margin = new Padding(0, 1, 0, 6);
        row4.Controls.Add(_txtProforma, 0, 1);
        row4.Controls.Add(_txtPathProforma, 1, 1);
        row4.Controls.Add(_btnBrowseProforma, 2, 1);

        // Fila 5: Cantidad, Valor (3 decimales), Histórico, Vista previa Total
        CultureInfo esCl = CultureInfo.GetCultureInfo("es-CL");
        TableLayoutPanel row5 = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4, RowCount = 2 };
        row5.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        row5.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175));
        row5.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row5.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row5.Controls.Add(MakeLbl("Cantidad (*) :"), 0, 0);
        row5.Controls.Add(MakeLbl("Valor Unitario (3 dec.) (*) :"), 1, 0);
        row5.Controls.Add(MakeLbl("Total Línea (3 dec.) :"), 3, 0);

        _txtCantidad = AppTheme.CreateTextBox(140, "1");
        _txtCantidad.Dock = DockStyle.Fill;
        _txtCantidad.TextAlign = HorizontalAlignment.Right;
        _txtCantidad.Margin = new Padding(0, 2, 10, 6);
        _txtCantidad.Text = line.Cantidad.ToString("0.###", esCl);
        _txtCantidad.TextChanged += (_, _) => UpdateLineTotalPreview();

        _txtValor = AppTheme.CreateTextBox(160, "0,000");
        _txtValor.Dock = DockStyle.Fill;
        _txtValor.TextAlign = HorizontalAlignment.Right;
        _txtValor.Margin = new Padding(0, 2, 10, 6);
        _txtValor.Text = line.CostoUnitario.ToString("0.000", esCl);
        _txtValor.TextChanged += (_, _) => UpdateLineTotalPreview();

        _btnCostoHist = AppTheme.CreateButton("Histórico...", IconKind.Dollar, ButtonVariant.Secondary, (_, _) => ChooseHistoricCost(), "Consultar historial de costos del ítem", _tip, height: 30);
        _btnCostoHist.Margin = new Padding(0, 1, 12, 6);

        _lblTotalPreview = new Label
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.FontSection,
            ForeColor = AppTheme.AccentEmerald,
            TextAlign = ContentAlignment.MiddleRight,
            Text = "0,000"
        };

        row5.Controls.Add(_txtCantidad, 0, 1);
        row5.Controls.Add(_txtValor, 1, 1);
        row5.Controls.Add(_btnCostoHist, 2, 1);
        row5.Controls.Add(_lblTotalPreview, 3, 1);

        Label lblInfoSync = new()
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Padding = new Padding(0, 4, 0, 4),
            Text = "Al guardar la solicitud, Cod. SAP, Cod. Proveedor y Denominación también se sincronizan en el catálogo maestro ITEM."
        };

        FlowLayoutPanel bar = new()
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0, 8, 0, 0)
        };
        _btnSave = AppTheme.CreateButton("Aplicar Cambios", IconKind.Save, ButtonVariant.Success, (_, _) => ConfirmSave(), "Guardar edición en la línea actual", _tip);
        _btnCancel = AppTheme.CreateButton("Cancelar", IconKind.Close, ButtonVariant.Secondary, (_, _) => { DialogResult = DialogResult.Cancel; Close(); }, "Descartar edición", _tip);
        bar.Controls.AddRange([_btnSave, _btnCancel]);

        layout.Controls.Add(row1, 0, 0);
        layout.Controls.Add(row2, 0, 1);
        layout.Controls.Add(row3, 0, 2);
        layout.Controls.Add(row4, 0, 3);
        layout.Controls.Add(row5, 0, 4);
        layout.Controls.Add(lblInfoSync, 0, 5);
        layout.Controls.Add(bar, 0, 6);
        Controls.Add(layout);

        AcceptButton = _btnSave;
        CancelButton = _btnCancel;
        UpdateLineTotalPreview();
        Load += (_, _) => _ = LoadDestinosAsync();

        ContextMenuHelper.AttachContainerMenu(
            this,
            this,
            Text,
            () => $"Posición {_nudPosicion.Value} · {_txtCodSap.Text.Trim()}",
            () =>
            [
                ("N° / Posición", _nudPosicion.Value.ToString(CultureInfo.InvariantCulture)),
                ("Cod. SAP", _txtCodSap.Text.Trim()),
                ("Cod. Proveedor", _txtCodProv.Text.Trim()),
                ("Denominación", _txtDescripcion.Text.Trim()),
                ("Destino", _cbDestino.Text.Trim()),
                ("Proforma", _txtProforma.Text.Trim()),
                ("Cantidad", _txtCantidad.Text.Trim()),
                ("Valor Unitario", _txtValor.Text.Trim()),
                ("Total Línea", _lblTotalPreview.Text)
            ],
            null,
            new ContextMenuEntry("Aplicar Cambios", IconKind.Save, ConfirmSave),
            new ContextMenuEntry("Seleccionar Destino del Catálogo...", IconKind.Tag, ChooseCatalogDestino),
            new ContextMenuEntry("Consultar Costo Histórico...", IconKind.Dollar, ChooseHistoricCost));
    }

    private static Label MakeLbl(string text) => new()
    {
        Text = text,
        Font = AppTheme.FontSmallBold,
        ForeColor = AppTheme.SidebarDark,
        AutoSize = true,
        Margin = new Padding(0, 2, 6, 2)
    };

    private async Task LoadDestinosAsync()
    {
        try
        {
            string current = _cbDestino.Text;
            IReadOnlyList<DestinoItem> catalog = await _app.GetDestinosCatalogoAsync();
            if (IsDisposed) return;

            _cbDestino.Items.Clear();
            foreach (DestinoItem d in catalog)
            {
                _cbDestino.Items.Add(d.Nombre);
            }

            _cbDestino.Text = current;
        }
        catch (Exception)
        {
            // El catálogo es sugerencia visual; el usuario siempre puede escribir o elegir con ItemDestinosDialog
        }
    }

    private void ChooseCatalogDestino()
    {
        if (_source.IdItem <= 0) return;
        using ItemDestinosDialog dlg = new(_app, _source.IdItem, _txtCodSap.Text.Trim(), _txtDescripcion.Text.Trim(), _session);
        if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedDestino))
        {
            _cbDestino.Text = dlg.SelectedDestino;
        }
    }

    private void BrowseProforma()
    {
        using OpenFileDialog ofd = new()
        {
            Title = "Seleccionar Archivo Proforma",
            Filter = "Documentos e Imágenes (*.pdf;*.png;*.jpg;*.bmp;*.doc;*.docx;*.xls;*.xlsx)|*.pdf;*.png;*.jpg;*.bmp;*.doc;*.docx;*.xls;*.xlsx|Todos (*.*)|*.*"
        };
        if (ofd.ShowDialog(this) == DialogResult.OK)
        {
            _txtPathProforma.Text = ofd.FileName;
        }
    }

    private void ChooseHistoricCost()
    {
        if (_source.IdItem <= 0) return;
        MonedaCodigo mon = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;
        using ItemCostosDialog dlg = new(_app, _source.IdItem, _txtCodSap.Text.Trim(), _txtDescripcion.Text.Trim(), mon, _session);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            CultureInfo esCl = CultureInfo.GetCultureInfo("es-CL");
            _txtValor.Text = Math.Round(dlg.SelectedCosto, 3, MidpointRounding.AwayFromZero).ToString("0.000", esCl);
            _cbMoneda.SelectedItem = dlg.SelectedMoneda;
            UpdateLineTotalPreview();
        }
    }

    private void UpdateLineTotalPreview()
    {
        CultureInfo esCl = CultureInfo.GetCultureInfo("es-CL");
        decimal qty = AppTheme.TryParseDecimalInput(_txtCantidad.Text, out decimal q) ? q : 0m;
        decimal val = AppTheme.TryParseDecimalInput(_txtValor.Text, out decimal v) ? v : 0m;
        decimal tot = (qty < 0m && val < 0m)
            ? 0m
            : Math.Round(qty * val, 3, MidpointRounding.AwayFromZero);
        MonedaCodigo mon = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;
        _lblTotalPreview.Text = $"{tot.ToString("N3", esCl)} {mon}";
    }

    private void ConfirmSave()
    {
        string codSap = _txtCodSap.Text.Trim();
        string desc = _txtDescripcion.Text.Trim();
        if (string.IsNullOrWhiteSpace(codSap))
        {
            MessageBox.Show(this, "El Código SAP es obligatorio.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _txtCodSap.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(desc))
        {
            MessageBox.Show(this, "La Denominación es obligatoria.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _txtDescripcion.Focus();
            return;
        }

        if (!AppTheme.TryParseDecimalInput(_txtCantidad.Text, out decimal qty))
        {
            MessageBox.Show(this, "La Cantidad debe ser un número válido.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _txtCantidad.Focus();
            return;
        }

        if (!AppTheme.TryParseDecimalInput(_txtValor.Text, out decimal val))
        {
            MessageBox.Show(this, "El Valor unitario debe ser un número válido.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _txtValor.Focus();
            return;
        }

        if (qty < 0m && val < 0m)
        {
            MessageBox.Show(this, "No puede ingresar cantidad y valor unitario negativos al mismo tiempo.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _txtValor.Focus();
            return;
        }

        if (qty == 0m && val != 0m)
        {
            MessageBox.Show(this, "La Cantidad debe ser distinta de cero cuando existe un valor unitario.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _txtCantidad.Focus();
            return;
        }

        ResultPosicion = (int)_nudPosicion.Value;
        ResultCodSap = codSap;
        ResultCodProveedor = _txtCodProv.Text.Trim();
        ResultDescripcion = desc;
        ResultDestino = _cbDestino.Text.Trim();
        ResultProforma = _txtProforma.Text.Trim();
        ResultPathProforma = _txtPathProforma.Text.Trim();
        ResultCantidad = Math.Round(qty, 3, MidpointRounding.AwayFromZero);
        ResultCostoUnitario = Math.Round(val, 3, MidpointRounding.AwayFromZero);
        ResultMoneda = _cbMoneda.SelectedItem is MonedaCodigo m ? m : MonedaCodigo.EURO;

        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tip.Dispose();
        }

        base.Dispose(disposing);
    }
}
