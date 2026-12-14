using System.Drawing.Printing;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Printing;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>
/// Vista previa corporativa instantánea en memoria (cero bloqueos de Spooler/red) con
/// selector de impresora integrado, prioridad Microsoft Print to PDF y zoom adaptable.
/// </summary>
public sealed class CorporatePrintPreviewDialog : Form
{
    private readonly PrintDocument _document;
    private readonly List<Bitmap> _pages;
    private readonly ToolTip _tip = new();

    private readonly Button _btnPrev;
    private readonly Button _btnNext;
    private readonly Label _lblPageInfo;
    private readonly ComboBox _cbZoom;
    private readonly ComboBox _cbPrinters;
    private readonly Button _btnPrintSelected;
    private readonly Button _btnPrintDialog;
    private readonly Button _btnClose;
    private readonly Panel _viewport;
    private readonly PictureBox _picPage;

    private int _currentPageIndex;

    /// <summary>Inicializa la vista previa corporativa en memoria para un documento de impresión.</summary>
    public CorporatePrintPreviewDialog(PrintDocument document, string caption)
    {
        _document = document ?? throw new ArgumentNullException(nameof(document));
        _pages = DirectPrintService.RenderPagesInMemory(document);

        Text = caption;
        AutoScaleMode = AutoScaleMode.Dpi;
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(880, 580);
        Size = new Size(1180, 780);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(226, 232, 240);
        Icon = AppTheme.LoadAppIcon();
        KeyPreview = true;

        Panel topBar = new()
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = AppTheme.HeaderDark,
            Padding = new Padding(10, 7, 10, 7)
        };

        FlowLayoutPanel bar = new()
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight
        };

        _btnPrev = AppTheme.CreateButton("Anterior", IconKind.ArrowUp, ButtonVariant.Secondary, (_, _) => ShowPage(_currentPageIndex - 1), "Página anterior (Re Pág)", _tip, height: 30);
        _btnPrev.Margin = new Padding(0, 2, 4, 2);
        _lblPageInfo = new Label
        {
            Text = "Pág. 1 / 1",
            Font = AppTheme.FontSmallBold,
            ForeColor = Color.White,
            AutoSize = true,
            Margin = new Padding(4, 9, 4, 2)
        };
        _btnNext = AppTheme.CreateButton("Siguiente", IconKind.ArrowDown, ButtonVariant.Secondary, (_, _) => ShowPage(_currentPageIndex + 1), "Página siguiente (Av Pág)", _tip, height: 30);
        _btnNext.Margin = new Padding(0, 2, 6, 2);

        Label lblZoom = new()
        {
            Text = "Zoom:",
            Font = AppTheme.FontSmallBold,
            ForeColor = Color.FromArgb(203, 213, 225),
            AutoSize = true,
            Margin = new Padding(6, 9, 3, 2)
        };
        _cbZoom = AppTheme.CreateComboBox(112);
        _cbZoom.Items.AddRange(["Ajustar Página", "Ancho Completo", "75%", "100%", "125%", "150%"]);
        _cbZoom.SelectedIndex = 0;
        _cbZoom.Margin = new Padding(0, 4, 6, 2);
        _cbZoom.SelectedIndexChanged += (_, _) => LayoutCurrentPage();

        Label lblPrinter = new()
        {
            Text = "Impresora:",
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.AccentGold,
            AutoSize = true,
            Margin = new Padding(6, 9, 3, 2)
        };
        _cbPrinters = AppTheme.CreateComboBox(198);
        _cbPrinters.Margin = new Padding(0, 4, 6, 2);
        PopulatePrinters();

        _btnPrintSelected = AppTheme.CreateButton("Imprimir", IconKind.Print, ButtonVariant.Success, (_, _) => PrintUsingSelectedCombo(), "Imprimir directamente en la impresora seleccionada (Ctrl+P)", _tip, height: 30);
        _btnPrintSelected.Margin = new Padding(0, 2, 4, 2);
        _btnPrintDialog = AppTheme.CreateButton("Elegir Impresora...", IconKind.Order, ButtonVariant.Gold, (_, _) => PrintChoosingDialog(), "Abrir cuadro de diálogo de Windows para elegir impresora, copias o propiedades", _tip, height: 30);
        _btnPrintDialog.Margin = new Padding(0, 2, 4, 2);
        _btnClose = AppTheme.CreateButton("Cerrar", IconKind.Close, ButtonVariant.Secondary, (_, _) => Close(), "Cerrar vista previa (Esc)", _tip, height: 30);
        _btnClose.Margin = new Padding(0, 2, 0, 2);

        bar.Controls.AddRange([_btnPrev, _lblPageInfo, _btnNext, lblZoom, _cbZoom, lblPrinter, _cbPrinters, _btnPrintSelected, _btnPrintDialog, _btnClose]);
        topBar.Controls.Add(bar);

        _viewport = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.FromArgb(203, 213, 225),
            Padding = new Padding(20)
        };
        _viewport.Resize += (_, _) => LayoutCurrentPage();

        _picPage = new PictureBox
        {
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(20, 20)
        };
        _viewport.Controls.Add(_picPage);

        Controls.Add(_viewport);
        Controls.Add(topBar);
        CancelButton = _btnClose;

        ContextMenuHelper.AttachContainerMenu(
            this,
            this,
            caption,
            () => "Vista previa corporativa — Cambiaso Hnos. S.A.C.",
            () =>
            [
                ("Documento", caption),
                ("Páginas", _pages.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                ("Impresora Seleccionada", SelectedPrinterName ?? "Ninguna")
            ],
            null,
            new ContextMenuEntry("Página Anterior", IconKind.ArrowUp, () => ShowPage(_currentPageIndex - 1), () => _currentPageIndex > 0),
            new ContextMenuEntry("Página Siguiente", IconKind.ArrowDown, () => ShowPage(_currentPageIndex + 1), () => _currentPageIndex + 1 < _pages.Count),
            new ContextMenuEntry("Imprimir en Seleccionada", IconKind.Print, PrintUsingSelectedCombo, () => _cbPrinters.Items.Count > 0, SeparatorBefore: true),
            new ContextMenuEntry("Elegir Impresora (Diálogo Windows)...", IconKind.Order, PrintChoosingDialog));

        KeyDown += OnPreviewKeyDown;
        ShowPage(0);
    }

    /// <summary>Total de páginas renderizadas en la vista previa.</summary>
    public int PageCount => _pages.Count;

    /// <summary>Nombre de la impresora actualmente seleccionada en el combo superior.</summary>
    public string? SelectedPrinterName => _cbPrinters.SelectedItem as string;

    /// <summary>Lista ordenada de impresoras disponibles en el selector de la vista previa.</summary>
    public IReadOnlyList<string> AvailablePrinters => _cbPrinters.Items.Cast<string>().ToList();

    private void PopulatePrinters()
    {
        IReadOnlyList<string> ordered = DirectPrintService.GetOrderedInstalledPrinters();
        foreach (string p in ordered)
        {
            _cbPrinters.Items.Add(p);
        }

        if (_cbPrinters.Items.Count > 0)
        {
            string? remembered = DirectPrintService.GetPreferredOrLastPrinterName();
            int idx = string.IsNullOrEmpty(remembered) ? 0 : _cbPrinters.Items.IndexOf(remembered);
            _cbPrinters.SelectedIndex = idx >= 0 ? idx : 0;
        }
        else
        {
            _btnPrintSelected.Enabled = false;
        }
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode is Keys.PageUp or Keys.Left)
        {
            ShowPage(_currentPageIndex - 1);
            e.Handled = true;
        }
        else if (e.KeyCode is Keys.PageDown or Keys.Right)
        {
            ShowPage(_currentPageIndex + 1);
            e.Handled = true;
        }
        else if (e.Control && e.KeyCode == Keys.P)
        {
            PrintChoosingDialog();
            e.Handled = true;
        }
    }

    private void ShowPage(int index)
    {
        if (_pages.Count == 0)
        {
            _lblPageInfo.Text = "Pág. 0 / 0";
            _btnPrev.Enabled = false;
            _btnNext.Enabled = false;
            _picPage.Image = null;
            return;
        }

        _currentPageIndex = Math.Clamp(index, 0, _pages.Count - 1);
        _lblPageInfo.Text = $"Pág. {_currentPageIndex + 1} / {_pages.Count}";
        _btnPrev.Enabled = _currentPageIndex > 0;
        _btnNext.Enabled = _currentPageIndex + 1 < _pages.Count;
        _picPage.Image = _pages[_currentPageIndex];
        LayoutCurrentPage();
    }

    private void LayoutCurrentPage()
    {
        if (_picPage.Image is null)
        {
            return;
        }

        int imgW = Math.Max(1, _picPage.Image.Width);
        int imgH = Math.Max(1, _picPage.Image.Height);
        int availW = Math.Max(200, _viewport.ClientSize.Width - 44);
        int availH = Math.Max(200, _viewport.ClientSize.Height - 44);

        double zoomFactor = _cbZoom.SelectedIndex switch
        {
            1 => availW / (double)imgW,
            2 => 0.375, // 75% de 100 DPI (imagen capturada a 2x)
            3 => 0.50,  // 100% lógico (1:1 sobre 200 px por pulgada -> 1100x850)
            4 => 0.625, // 125%
            5 => 0.75,  // 150%
            _ => Math.Min(availW / (double)imgW, availH / (double)imgH)
        };

        int w = Math.Max(120, (int)Math.Round(imgW * zoomFactor));
        int h = Math.Max(120, (int)Math.Round(imgH * zoomFactor));

        _viewport.SuspendLayout();
        try
        {
            _picPage.Size = new Size(w, h);
            int x = Math.Max(20, (_viewport.ClientSize.Width - w) / 2);
            int y = Math.Max(20, (_viewport.ClientSize.Height - h) / 2);
            _picPage.Location = new Point(x, y);
        }
        finally
        {
            _viewport.ResumeLayout(performLayout: true);
        }
    }

    private void PrintUsingSelectedCombo()
    {
        string? printer = SelectedPrinterName;
        if (string.IsNullOrWhiteSpace(printer))
        {
            PrintChoosingDialog();
            return;
        }

        Cursor prev = Cursor;
        Cursor = Cursors.WaitCursor;
        try
        {
            DirectPrintService.PrintToNamedPrinter(this, _document, printer);
        }
        finally
        {
            Cursor = prev;
        }
    }

    private void PrintChoosingDialog()
    {
        string? preselected = SelectedPrinterName;
        Cursor prev = Cursor;
        Cursor = Cursors.WaitCursor;
        try
        {
            DirectPrintService.PrintWithDialog(this, _document, preselected);
            string after = _document.PrinterSettings.PrinterName;
            if (!string.IsNullOrWhiteSpace(after))
            {
                int idx = _cbPrinters.Items.IndexOf(after);
                if (idx >= 0)
                {
                    _cbPrinters.SelectedIndex = idx;
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Error abriendo diálogo de impresión '{_document.DocumentName}'", ex);
            MessageBox.Show(this, $"No se pudo abrir el selector de impresora:\n{ex.Message}", "Error de Impresión", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            Cursor = prev;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _picPage.Image = null;
            foreach (Bitmap bmp in _pages)
            {
                bmp.Dispose();
            }

            _pages.Clear();
            _tip.Dispose();
        }

        base.Dispose(disposing);
    }
}
