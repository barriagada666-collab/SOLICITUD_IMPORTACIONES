using System.Drawing.Printing;
using System.Globalization;
using System.Text;
using SolicitudImportaciones.Desktop.Controls;
using SolicitudImportaciones.Desktop.Printing;
using SolicitudImportaciones.Desktop.Theme;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Visualizador modal corporativo de fichas/registros con vista previa e impresión directa.</summary>
public sealed class EntityPreviewDialog : Form
{
    private readonly ToolTip _tip = new();
    private readonly string _titulo;
    private readonly string _subtitulo;
    private readonly IReadOnlyList<(string Campo, string Valor)> _campos;
    private readonly DataGridView? _sourceGrid;
    private readonly Func<PrintDocument>? _customPrintDocFactory;

    private readonly Button _btnPreview;
    private readonly Button? _btnPreviewDoc;
    private readonly Button _btnPrint;
    private readonly Button _btnCopy;
    private readonly Button _btnClose;

    public EntityPreviewDialog(
        string titulo,
        string subtitulo,
        IReadOnlyList<(string Campo, string Valor)> campos,
        DataGridView? tablaOpcional = null,
        Func<PrintDocument>? customPrintDocFactory = null)
    {
        _titulo = titulo;
        _subtitulo = subtitulo;
        _campos = campos;
        _sourceGrid = tablaOpcional;
        _customPrintDocFactory = customPrintDocFactory;

        Text = $"Visualizar — {titulo}";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(640, 440);
        Size = new Size(760, 560);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        Panel top = new() { Dock = DockStyle.Top, Height = 64, BackColor = AppTheme.HeaderDark, Padding = new Padding(16, 10, 16, 8) };
        Label lblT = new() { Text = titulo, Font = AppTheme.FontTitle, ForeColor = Color.White, Dock = DockStyle.Top, Height = 26 };
        Label lblS = new() { Text = subtitulo, Font = AppTheme.FontSmallBold, ForeColor = AppTheme.AccentGold, Dock = DockStyle.Fill };
        top.Controls.Add(lblS);
        top.Controls.Add(lblT);

        DoubleBufferedDataGridView propGrid = new() { Dock = DockStyle.Fill, MultiSelect = false };
        AppTheme.StyleGrid(propGrid, readOnly: true);
        propGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Campo", HeaderText = "Campo / Atributo", Width = 220 });
        propGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Valor", HeaderText = "Valor Registrado", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });

        DataGridViewRow[] propRows = new DataGridViewRow[campos.Count];
        for (int i = 0; i < campos.Count; i++)
        {
            propRows[i] = AppTheme.CreateStyledRow(propGrid, campos[i], campos[i].Campo, campos[i].Valor);
        }

        AppTheme.PopulateGridFast(propGrid, propRows);

        Panel host = new() { Dock = DockStyle.Fill, Padding = new Padding(14) };
        Panel card = AppTheme.CreateCard("DETALLE COMPLETO DEL REGISTRO");
        card.Dock = DockStyle.Fill;
        card.Controls.Add(propGrid);
        propGrid.BringToFront();
        host.Controls.Add(card);

        Panel barPanel = new() { Dock = DockStyle.Bottom, Height = 56, BackColor = AppTheme.CardSurface, Padding = new Padding(14, 10, 14, 8) };
        FlowLayoutPanel bar = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        _btnClose = AppTheme.CreateButton("Cerrar", IconKind.Close, ButtonVariant.Secondary, (_, _) => Close(), "Cerrar visor", _tip);
        _btnCopy = AppTheme.CreateButton("Copiar Texto", IconKind.Copy, ButtonVariant.Secondary, (_, _) => CopySummary(), "Copiar todos los campos al portapapeles", _tip);
        _btnPrint = AppTheme.CreateButton("Imprimir Ficha", IconKind.Print, ButtonVariant.Gold, (_, _) => PrintNow(), "Enviar ficha directamente a impresora", _tip);
        _btnPreview = AppTheme.CreateButton("Previsualizar Ficha", IconKind.Report, ButtonVariant.Primary, (_, _) => PreviewPrint(), "Abrir vista previa de la ficha", _tip);
        if (_customPrintDocFactory is not null)
        {
            _btnPreviewDoc = AppTheme.CreateButton("Previsualizar Documento", IconKind.Order, ButtonVariant.Primary, (_, _) => PreviewCustomDoc(), "Abrir vista previa del documento oficial", _tip);
            bar.Controls.AddRange([_btnClose, _btnCopy, _btnPrint, _btnPreview, _btnPreviewDoc]);
        }
        else
        {
            bar.Controls.AddRange([_btnClose, _btnCopy, _btnPrint, _btnPreview]);
        }
        barPanel.Controls.Add(bar);

        Controls.Add(host);
        Controls.Add(barPanel);
        Controls.Add(top);
        CancelButton = _btnClose;
    }

    public static IReadOnlyList<(string Campo, string Valor)> ExtractFieldsFromRow(DataGridViewRow row)
    {
        List<(string, string)> list = [];
        DataGridView? g = row.DataGridView;
        if (g is null) return list;

        foreach (DataGridViewColumn col in g.Columns)
        {
            if (!col.Visible || col is DataGridViewCheckBoxColumn) continue;
            object? val = row.Cells[col.Index].FormattedValue ?? row.Cells[col.Index].Value;
            string txt = Convert.ToString(val, CultureInfo.CurrentCulture) ?? string.Empty;
            list.Add((col.HeaderText, string.IsNullOrWhiteSpace(txt) ? "—" : txt));
        }

        return list;
    }

    public static void ShowRowPreview(
        IWin32Window owner,
        DataGridViewRow row,
        string titulo,
        string subtitulo = "",
        Func<PrintDocument>? customPrintDocFactory = null)
    {
        IReadOnlyList<(string Campo, string Valor)> fields = ExtractFieldsFromRow(row);
        using EntityPreviewDialog dlg = new(titulo, string.IsNullOrWhiteSpace(subtitulo) ? "Visualización de registro" : subtitulo, fields, row.DataGridView, customPrintDocFactory);
        dlg.ShowDialog(owner);
    }

    private void PreviewPrint()
    {
        using PrintDocument doc = DirectPrintService.CreateFichaPrintDocument(_titulo, _subtitulo, _campos, _sourceGrid);
        DirectPrintService.ShowPreviewDialog(this, doc, $"Vista Previa Ficha — {_titulo}");
    }

    private void PreviewCustomDoc()
    {
        if (_customPrintDocFactory is null) return;
        using PrintDocument doc = _customPrintDocFactory();
        DirectPrintService.ShowPreviewDialog(this, doc, $"Vista Previa Documento — {_titulo}");
    }

    private void PrintNow()
    {
        using PrintDocument doc = DirectPrintService.CreateFichaPrintDocument(_titulo, _subtitulo, _campos, _sourceGrid);
        DirectPrintService.PrintWithDialog(this, doc);
    }

    private void CopySummary()
    {
        StringBuilder sb = new();
        sb.AppendLine(_titulo);
        if (!string.IsNullOrWhiteSpace(_subtitulo)) sb.AppendLine(_subtitulo);
        sb.AppendLine(new string('-', 48));
        foreach ((string campo, string valor) in _campos)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"{campo}: {valor}");
        }

        if (AppTheme.CopyTextToClipboard(sb.ToString(), this))
        {
            MessageBox.Show(this, "Ficha copiada al portapapeles.", "Copiar", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
