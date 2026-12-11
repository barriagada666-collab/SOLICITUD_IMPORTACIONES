using System.Drawing.Printing;
using System.Globalization;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Desktop.Printing;

/// <summary>Motor nativo GDI+ de vista previa e impresión directa para Solicitudes PE/TE, Cotizaciones e Informes.</summary>
public static class DirectPrintService
{
    private static readonly Image? CachedWordmark = AppTheme.LoadEmbeddedImage("cambiaso_wordmark.png");
    private static readonly CultureInfo ClCulture = CultureInfo.GetCultureInfo("es-CL");

    public static void ShowPrintPreviewPedido(IWin32Window owner, PedidoImportacion pedido, PlantaConfiguracion cfg)
    {
        using PrintDocument doc = CreatePedidoPrintDocument(pedido, cfg);
        ShowPreviewDialog(owner, doc, $"Vista Previa de Impresión — {pedido.IdPedido}");
    }

    public static void PrintPedidoDirect(IWin32Window owner, PedidoImportacion pedido, PlantaConfiguracion cfg)
    {
        using PrintDocument doc = CreatePedidoPrintDocument(pedido, cfg);
        PrintWithDialog(owner, doc);
    }

    public static PrintDocument CreatePedidoPrintDocument(PedidoImportacion pedido, PlantaConfiguracion cfg)
    {
        int lineCursor = 0;
        bool headerDrawn = false;
        PrintDocument doc = new();
        doc.DocumentName = AppTheme.SanitizeFileName($"Solicitud_{pedido.IdPedido}", "Solicitud");
        doc.DefaultPageSettings.Landscape = pedido.Detalles.Count > 0;
        doc.DefaultPageSettings.Margins = new Margins(42, 42, 38, 42);
        doc.BeginPrint += (_, _) =>
        {
            lineCursor = 0;
            headerDrawn = false;
        };

        doc.PrintPage += (_, e) =>
        {
            Graphics g = e.Graphics!;
            RectangleF bounds = e.MarginBounds;
            float y = DrawHeader(g, bounds, $"SOLICITUD DE IMPORTACIÓN — PLANTA {pedido.Planta}", $"Documento Oficial N° {pedido.IdPedido} · Fecha: {pedido.FechaPedido:dd-MM-yyyy}");

            if (!headerDrawn)
            {
                headerDrawn = true;
                (string de, string para, string cc) = DomainNormalizer.ResolveOrderParties(pedido, cfg);
                using Font fLbl = new("Segoe UI", 8.5f, FontStyle.Bold);
                using Font fVal = new("Segoe UI", 8.5f, FontStyle.Regular);
                using SolidBrush bPetrol = new(AppTheme.SidebarDark);
                using SolidBrush bTxt = new(AppTheme.TextPrimary);
                using StringFormat sfTrim = new() { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

                float leftW = bounds.Width * 0.56f;
                float rightX = bounds.Left + bounds.Width * 0.58f;
                float rightW = bounds.Width * 0.42f;

                string sapTxt = string.IsNullOrWhiteSpace(pedido.NumeroPedidoSap) ? "Sin asignar" : pedido.NumeroPedidoSap;
                string fechaLarga = pedido.FechaPedido.ToDateTime(TimeOnly.MinValue).ToString("dddd, dd 'de' MMMM 'de' yyyy", ClCulture);
                g.DrawString($"Asunto: {DomainNormalizer.FormatAsuntoExport(pedido.AsuntoProveedor)}", fLbl, bPetrol, new RectangleF(bounds.Left, y, leftW, 17f), sfTrim);
                g.DrawString($"Trámite: Para {DomainNormalizer.ToDisplayText(pedido.Tramite)}", fVal, bTxt, new RectangleF(rightX, y, rightW, 17f), sfTrim);
                y += 17f;

                g.DrawString($"Enviado: {fechaLarga}", fVal, bTxt, new RectangleF(bounds.Left, y, leftW, 17f), sfTrim);
                g.DrawString($"Pedido SAP: {sapTxt}   |   Estado: {pedido.EstadoPedido}", fVal, bTxt, new RectangleF(rightX, y, rightW, 17f), sfTrim);
                y += 17f;

                string[] deLines = de.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                string deTexto = deLines.Length > 0 ? string.Join(" / ", deLines) : "—";
                g.DrawString($"De: {deTexto}", fVal, bTxt, new RectangleF(bounds.Left, y, bounds.Width, 17f), sfTrim);
                y += 17f;

                g.DrawString($"Para: {para}", fVal, bTxt, new RectangleF(bounds.Left, y, leftW, 17f), sfTrim);
                g.DrawString($"CC: {(string.IsNullOrWhiteSpace(cc) ? "—" : cc)}", fVal, bTxt, new RectangleF(rightX, y, rightW, 17f), sfTrim);
                y += 22f;
            }

            if (lineCursor < pedido.Detalles.Count)
            {
                float[] colWidths = [32f, 92f, 98f, 102f, 84f, 160f, 52f, 80f, 84f, 40f];
                float fixedW = colWidths[0] + colWidths[1] + colWidths[2] + colWidths[3] + colWidths[4] + colWidths[6] + colWidths[7] + colWidths[8] + colWidths[9];
                colWidths[5] = Math.Max(90f, bounds.Width - fixedW);
                string[] headers = ["N°", "Cod. SAP", "Cod. Prov.", "Destino", "Proforma", "Denominación", "Cant.", "Valor", "Total", "Mon."];
                y = DrawTableHeader(g, bounds.Left, y, colWidths, headers);

                using Font fRow = new("Segoe UI", 8f);
                using SolidBrush bCell = new(AppTheme.TextPrimary);
                using SolidBrush bAlt = new(AppTheme.GridAltRow);
                using Pen borderPen = new(AppTheme.CardBorder, 0.7f);

                float maxBodyBottom = bounds.Bottom - 110f;
                while (lineCursor < pedido.Detalles.Count)
                {
                    if (y + 20f > maxBodyBottom)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    DetallePedido d = pedido.Detalles[lineCursor];
                    if (lineCursor % 2 == 1)
                    {
                        g.FillRectangle(bAlt, bounds.Left, y, bounds.Width, 20f);
                    }

                    string[] vals =
                    [
                        (d.Posicion > 0 ? d.Posicion : lineCursor + 1).ToString(CultureInfo.InvariantCulture),
                        d.CodSap,
                        d.CodProveedor,
                        d.Destino,
                        d.Proforma,
                        d.Descripcion,
                        FormatQty(d.Cantidad),
                        d.CostoUnitario.ToString("N3", ClCulture),
                        d.TotalLinea.ToString("N3", ClCulture),
                        d.Moneda.ToString()
                    ];

                    DrawTableRow(g, bounds.Left, y, 20f, colWidths, vals, fRow, bCell, borderPen, rightAlignFromCol: 6);
                    y += 20f;
                    lineCursor++;
                }
            }

            // Verificar espacio para totales + anexos + firmas; saltar de página si queda apretado
            (string Desc, decimal Val)[] extras =
            [
                (pedido.DescCostoA1, pedido.ValorCostoA1),
                (pedido.DescCostoA2, pedido.ValorCostoA2),
                (pedido.DescCostoA3, pedido.ValorCostoA3),
                (pedido.DescCostoA4, pedido.ValorCostoA4)
            ];
            int extraCount = extras.Count(x => x.Val != 0m);
            float neededSummaryHeight = 110f + (extraCount * 16f);
            if (y + neededSummaryHeight > bounds.Bottom)
            {
                e.HasMorePages = true;
                return;
            }

            y += 10f;
            using Font fExtra = new("Segoe UI", 8.5f, FontStyle.Regular);
            using Font fTot = new("Segoe UI", 9.5f, FontStyle.Bold);
            using SolidBrush bGreen = new(AppTheme.AccentEmerald);
            using SolidBrush bNavy = new(AppTheme.SidebarDark);
            using SolidBrush bRed = new(Color.FromArgb(185, 28, 28));

            g.DrawString($"Sub-Total Detalle: {pedido.MonedaPrincipal} {pedido.Subtotal.ToString("N3", ClCulture)}", fTot, bNavy, bounds.Left, y);
            y += 17f;
            foreach ((string desc, decimal val) in extras)
            {
                if (val == 0m) continue;
                string lbl = string.IsNullOrWhiteSpace(desc) ? "Anexo / Descuento" : desc.TrimEnd(':');
                g.DrawString($"  • {lbl}: {pedido.MonedaPrincipal} {val.ToString("N3", ClCulture)}", fExtra, val < 0m ? bRed : bNavy, bounds.Left, y);
                y += 15f;
            }

            string fxInfo = pedido.TasaClp > 0m ? $"Tasa CLP: {pedido.TasaClp.ToString("N3", ClCulture)}" : string.Empty;
            if (pedido.TasaDkkLibraUsd > 0m) fxInfo = $"FX Libra/DKK->USD: {pedido.TasaDkkLibraUsd.ToString("N3", ClCulture)}   |   {fxInfo}".TrimEnd(' ', '|');
            if (pedido.TasaUsdEuro > 0m) fxInfo = $"FX USD->EUR: {pedido.TasaUsdEuro.ToString("N3", ClCulture)}   |   {fxInfo}".TrimEnd(' ', '|');
            string fxSuffix = string.IsNullOrWhiteSpace(fxInfo) ? string.Empty : $"   ({fxInfo})";

            g.DrawString($"Sub-Total Pedido: {pedido.MonedaPrincipal} {pedido.Total.ToString("N3", ClCulture)}   |   TOTAL EN PESOS (CLP): $ {pedido.TotalPesos.ToString("N3", ClCulture)}{fxSuffix}", fTot, bGreen, bounds.Left, y);

            float signY = Math.Min(bounds.Bottom - 28f, y + 44f);
            using Pen signPen = new(AppTheme.SidebarDark, 1f);
            using Font fSign = new("Segoe UI", 8f);
            float wHalf = bounds.Width * 0.34f;
            g.DrawLine(signPen, bounds.Left + 24f, signY, bounds.Left + 24f + wHalf, signY);
            g.DrawString($"{cfg.CargoGerente} — {cfg.GerentePlanta}", fSign, bNavy, bounds.Left + 24f, signY + 4f);

            float x2 = bounds.Right - 24f - wHalf;
            g.DrawLine(signPen, x2, signY, x2 + wHalf, signY);
            g.DrawString($"{cfg.CargoSubGerente} — {cfg.SubGerenteMantencion}", fSign, bNavy, x2, signY + 4f);

            e.HasMorePages = false;
        };

        return doc;
    }

    public static void ShowPrintPreviewInformePedidos(IWin32Window owner, IReadOnlyList<PedidoImportacion> pedidos, string tituloFiltro)
    {
        using PrintDocument doc = CreateInformePrintDocument(pedidos, tituloFiltro);
        ShowPreviewDialog(owner, doc, "Vista Previa — Informe Consolidado PE / TE");
    }

    public static void PrintInformePedidosDirect(IWin32Window owner, IReadOnlyList<PedidoImportacion> pedidos, string tituloFiltro)
    {
        using PrintDocument doc = CreateInformePrintDocument(pedidos, tituloFiltro);
        PrintWithDialog(owner, doc);
    }

    public static void ShowPrintPreviewCotizacion(IWin32Window owner, Cotizacion cotizacion)
    {
        using PrintDocument doc = CreateCotizacionPrintDocument(cotizacion);
        ShowPreviewDialog(owner, doc, $"Vista Previa — Cotización N° {cotizacion.IdCotizacion}");
    }

    public static void PrintCotizacionDirect(IWin32Window owner, Cotizacion cotizacion)
    {
        using PrintDocument doc = CreateCotizacionPrintDocument(cotizacion);
        PrintWithDialog(owner, doc);
    }

    public static PrintDocument CreateCotizacionPrintDocument(Cotizacion cotizacion)
    {
        int cursor = 0;
        bool headerDrawn = false;
        PrintDocument doc = new();
        doc.DocumentName = AppTheme.SanitizeFileName($"Cotizacion_{cotizacion.IdCotizacion}", "Cotizacion");
        doc.DefaultPageSettings.Landscape = true;
        doc.DefaultPageSettings.Margins = new Margins(40, 40, 38, 42);
        doc.BeginPrint += (_, _) =>
        {
            cursor = 0;
            headerDrawn = false;
        };

        doc.PrintPage += (_, e) =>
        {
            Graphics g = e.Graphics!;
            RectangleF bounds = e.MarginBounds;
            float y = DrawHeader(g, bounds, $"SOLICITUD DE COTIZACIÓN N° {cotizacion.IdCotizacion}", $"Fecha: {cotizacion.FechaCotizacion:dd-MM-yyyy}");

            if (!headerDrawn)
            {
                headerDrawn = true;
                using Font fLbl = new("Segoe UI", 8.5f, FontStyle.Bold);
                using Font fVal = new("Segoe UI", 8.5f, FontStyle.Regular);
                using SolidBrush bNavy = new(AppTheme.SidebarDark);
                using SolidBrush bTxt = new(AppTheme.TextPrimary);

                g.DrawString($"Proveedor: {cotizacion.Proveedor}", fLbl, bNavy, bounds.Left, y);
                string contactoTxt = string.Join(" · ", new[] { cotizacion.Contacto, cotizacion.CorreoContacto }.Where(s => !string.IsNullOrWhiteSpace(s)));
                g.DrawString(string.IsNullOrWhiteSpace(contactoTxt) ? "Contacto: —" : $"Contacto: {contactoTxt}", fVal, bTxt, bounds.Left + bounds.Width * 0.48f, y);
                y += 18f;
                g.DrawString($"Dirección: {cotizacion.Direccion}   |   Fono: {cotizacion.FonoFaxContacto}", fVal, bTxt, bounds.Left, y);
                g.DrawString($"Obs.: {cotizacion.Observacion}", fVal, bTxt, bounds.Left + bounds.Width * 0.48f, y);
                y += 22f;
            }

            if (cotizacion.Detalles.Count == 0)
            {
                using Font fEmpty = new("Segoe UI", 8.5f, FontStyle.Italic);
                using SolidBrush bGray = new(AppTheme.TextSecondary);
                g.DrawString("Sin repuestos registrados en esta cotización.", fEmpty, bGray, bounds.Left, y + 6f);
                e.HasMorePages = false;
                return;
            }

            float[] cols = [36f, 108f, 122f, 200f, 70f, 165f];
            float fixedW = cols[0] + cols[1] + cols[2] + cols[4] + cols[5];
            cols[3] = Math.Max(130f, bounds.Width - fixedW);
            y = DrawTableHeader(g, bounds.Left, y, cols, ["N°", "Cód. SAP", "Cód. Prov.", "Descripción Repuesto", "Cant.", "Archivo / Anexo"]);

            using Font fRow = new("Segoe UI", 8f);
            using SolidBrush bCell = new(AppTheme.TextPrimary);
            using SolidBrush bAlt = new(AppTheme.GridAltRow);
            using Pen borderPen = new(AppTheme.CardBorder, 0.7f);

            while (cursor < cotizacion.Detalles.Count)
            {
                if (y + 20f > bounds.Bottom - 26f)
                {
                    e.HasMorePages = true;
                    return;
                }

                DetalleCotizacion d = cotizacion.Detalles[cursor];
                if (cursor % 2 == 1)
                {
                    g.FillRectangle(bAlt, bounds.Left, y, bounds.Width, 20f);
                }

                string anexo = string.IsNullOrWhiteSpace(d.NombreAnexo) ? d.RutaAnexo : d.NombreAnexo;
                string[] vals =
                [
                    d.Posicion.ToString(CultureInfo.InvariantCulture),
                    d.CodSap,
                    d.CodProveedor,
                    d.Descripcion,
                    d.Cantidad.ToString("0.##", ClCulture),
                    anexo
                ];
                DrawTableRow(g, bounds.Left, y, 20f, cols, vals, fRow, bCell, borderPen, rightAlignFromCol: 4);
                y += 20f;
                cursor++;
            }

            e.HasMorePages = false;
        };

        return doc;
    }

    public static void ShowPrintPreviewGrid(IWin32Window owner, DataGridView grid, string titulo, string subtitulo = "")
    {
        using PrintDocument doc = CreateGridPrintDocument(grid, titulo, subtitulo);
        ShowPreviewDialog(owner, doc, $"Vista Previa — {titulo}");
    }

    public static void PrintGridDirect(IWin32Window owner, DataGridView grid, string titulo, string subtitulo = "")
    {
        using PrintDocument doc = CreateGridPrintDocument(grid, titulo, subtitulo);
        PrintWithDialog(owner, doc);
    }

    public static PrintDocument CreateGridPrintDocument(DataGridView grid, string titulo, string subtitulo = "", bool landscape = true)
    {
        List<DataGridViewColumn> visCols = [];
        foreach (DataGridViewColumn c in grid.Columns)
        {
            if (c.Visible) visCols.Add(c);
        }

        List<DataGridViewRow> dataRows = [];
        foreach (DataGridViewRow r in grid.Rows)
        {
            if (!r.IsNewRow) dataRows.Add(r);
        }

        int cursor = 0;
        int pageNum = 0;
        PrintDocument doc = new();
        doc.DocumentName = AppTheme.SanitizeFileName(titulo, "Listado");
        doc.DefaultPageSettings.Landscape = landscape;
        doc.DefaultPageSettings.Margins = new Margins(36, 36, 36, 38);
        doc.BeginPrint += (_, _) =>
        {
            cursor = 0;
            pageNum = 0;
        };

        doc.PrintPage += (_, e) =>
        {
            Graphics g = e.Graphics!;
            RectangleF bounds = e.MarginBounds;
            pageNum++;
            string sub = string.IsNullOrWhiteSpace(subtitulo)
                ? $"Registros: {dataRows.Count} · Página {pageNum}"
                : $"{subtitulo} ({dataRows.Count} reg.) · Pág. {pageNum}";
            float y = DrawHeader(g, bounds, titulo.ToUpperInvariant(), sub);

            if (visCols.Count == 0)
            {
                e.HasMorePages = false;
                return;
            }

            float[] widths = ComputeScaledWidths(visCols, bounds.Width);
            string[] headers = [.. visCols.Select(c => c.HeaderText)];
            y = DrawTableHeader(g, bounds.Left, y, widths, headers);

            using Font fRow = new("Segoe UI", 7.8f);
            using SolidBrush bCell = new(AppTheme.TextPrimary);
            using SolidBrush bAlt = new(AppTheme.GridAltRow);
            using Pen borderPen = new(AppTheme.CardBorder, 0.7f);

            if (dataRows.Count == 0)
            {
                g.DrawString("Sin registros para mostrar.", fRow, bCell, bounds.Left, y + 8f);
                e.HasMorePages = false;
                return;
            }

            while (cursor < dataRows.Count)
            {
                if (y + 19f > bounds.Bottom - 26f)
                {
                    e.HasMorePages = true;
                    return;
                }

                DataGridViewRow row = dataRows[cursor];
                if (cursor % 2 == 1)
                {
                    g.FillRectangle(bAlt, bounds.Left, y, bounds.Width, 19f);
                }

                string[] vals = new string[visCols.Count];
                for (int c = 0; c < visCols.Count; c++)
                {
                    object? formatted = row.Cells[visCols[c].Index].FormattedValue ?? row.Cells[visCols[c].Index].Value;
                    vals[c] = Convert.ToString(formatted, ClCulture) ?? string.Empty;
                }

                DrawTableRow(g, bounds.Left, y, 19f, widths, vals, fRow, bCell, borderPen, rightAlignFromCol: int.MaxValue);
                y += 19f;
                cursor++;
            }

            using Font fFoot = new("Segoe UI", 7.5f, FontStyle.Italic);
            using SolidBrush bGray = new(AppTheme.TextSecondary);
            g.DrawString($"Cambiaso Hnos. S.A.C. · Impreso el {DateTime.Now:dd-MM-yyyy HH:mm}", fFoot, bGray, bounds.Left, bounds.Bottom - 16f);
            e.HasMorePages = false;
        };

        return doc;
    }

    public static void ShowPrintPreviewFicha(
        IWin32Window owner,
        string titulo,
        string subtitulo,
        IReadOnlyList<(string Campo, string Valor)> campos,
        DataGridView? tablaOpcional = null)
    {
        using PrintDocument doc = CreateFichaPrintDocument(titulo, subtitulo, campos, tablaOpcional);
        ShowPreviewDialog(owner, doc, $"Vista Previa — {titulo}");
    }

    public static void PrintFichaDirect(
        IWin32Window owner,
        string titulo,
        string subtitulo,
        IReadOnlyList<(string Campo, string Valor)> campos,
        DataGridView? tablaOpcional = null)
    {
        using PrintDocument doc = CreateFichaPrintDocument(titulo, subtitulo, campos, tablaOpcional);
        PrintWithDialog(owner, doc);
    }

    public static PrintDocument CreateFichaPrintDocument(
        string titulo,
        string subtitulo,
        IReadOnlyList<(string Campo, string Valor)> campos,
        DataGridView? tablaOpcional = null)
    {
        int fieldIdx = 0;
        int rowIdx = 0;
        bool fieldsDone = false;

        List<DataGridViewColumn> visCols = [];
        List<DataGridViewRow> dataRows = [];
        if (tablaOpcional is not null)
        {
            foreach (DataGridViewColumn c in tablaOpcional.Columns)
            {
                if (c.Visible) visCols.Add(c);
            }

            foreach (DataGridViewRow r in tablaOpcional.Rows)
            {
                if (!r.IsNewRow) dataRows.Add(r);
            }
        }

        PrintDocument doc = new();
        doc.DocumentName = AppTheme.SanitizeFileName(titulo, "Ficha");
        doc.DefaultPageSettings.Landscape = visCols.Count > 5;
        doc.DefaultPageSettings.Margins = new Margins(42, 42, 38, 42);
        doc.BeginPrint += (_, _) =>
        {
            fieldIdx = 0;
            rowIdx = 0;
            fieldsDone = false;
        };

        doc.PrintPage += (_, e) =>
        {
            Graphics g = e.Graphics!;
            RectangleF bounds = e.MarginBounds;
            float y = DrawHeader(g, bounds, titulo.ToUpperInvariant(), subtitulo);

            using Font fKey = new("Segoe UI", 8.5f, FontStyle.Bold);
            using Font fVal = new("Segoe UI", 8.5f, FontStyle.Regular);
            using SolidBrush bNavy = new(AppTheme.SidebarDark);
            using SolidBrush bTxt = new(AppTheme.TextPrimary);
            using SolidBrush bAlt = new(AppTheme.GridAltRow);
            using Pen borderPen = new(AppTheme.CardBorder, 0.7f);

            if (!fieldsDone)
            {
                float wKey = Math.Min(210f, bounds.Width * 0.34f);
                float wVal = bounds.Width - wKey;
                while (fieldIdx < campos.Count)
                {
                    if (y + 22f > bounds.Bottom - 36f)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    if (fieldIdx % 2 == 0)
                    {
                        g.FillRectangle(bAlt, bounds.Left, y, bounds.Width, 21f);
                    }

                    (string campo, string valor) = campos[fieldIdx];
                    g.DrawString(campo, fKey, bNavy, new RectangleF(bounds.Left + 4f, y + 3f, wKey - 8f, 16f));
                    g.DrawString(valor, fVal, bTxt, new RectangleF(bounds.Left + wKey + 4f, y + 3f, wVal - 8f, 16f));
                    g.DrawLine(borderPen, bounds.Left, y + 21f, bounds.Right, y + 21f);
                    y += 21f;
                    fieldIdx++;
                }

                fieldsDone = true;
                y += 14f;
            }

            if (visCols.Count > 0 && dataRows.Count > 0 && rowIdx < dataRows.Count)
            {
                if (y + 42f > bounds.Bottom - 28f)
                {
                    e.HasMorePages = true;
                    return;
                }

                float[] widths = ComputeScaledWidths(visCols, bounds.Width);
                y = DrawTableHeader(g, bounds.Left, y, widths, [.. visCols.Select(c => c.HeaderText)]);

                using Font fRow = new("Segoe UI", 7.8f);
                while (rowIdx < dataRows.Count)
                {
                    if (y + 19f > bounds.Bottom - 28f)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    DataGridViewRow row = dataRows[rowIdx];
                    if (rowIdx % 2 == 1) g.FillRectangle(bAlt, bounds.Left, y, bounds.Width, 19f);

                    string[] vals = new string[visCols.Count];
                    for (int c = 0; c < visCols.Count; c++)
                    {
                        object? v = row.Cells[visCols[c].Index].FormattedValue ?? row.Cells[visCols[c].Index].Value;
                        vals[c] = Convert.ToString(v, ClCulture) ?? string.Empty;
                    }

                    DrawTableRow(g, bounds.Left, y, 19f, widths, vals, fRow, bTxt, borderPen, rightAlignFromCol: int.MaxValue);
                    y += 19f;
                    rowIdx++;
                }
            }

            using Font fFoot = new("Segoe UI", 7.5f, FontStyle.Italic);
            using SolidBrush bGray = new(AppTheme.TextSecondary);
            g.DrawString($"Cambiaso Hnos. S.A.C. · Impreso el {DateTime.Now:dd-MM-yyyy HH:mm}", fFoot, bGray, bounds.Left, bounds.Bottom - 16f);
            e.HasMorePages = false;
        };

        return doc;
    }

    public static PrintDocument CreateInformePrintDocument(IReadOnlyList<PedidoImportacion> pedidos, string tituloFiltro)
    {
        int rowCursor = 0;
        decimal totalActivo = pedidos.Where(p => p.EstadoPedido != EstadoPedido.Anulado).Sum(p => p.TotalPesos);

        PrintDocument doc = new();
        doc.DocumentName = "Informe_Solicitudes_PE_TE";
        doc.DefaultPageSettings.Landscape = true;
        doc.DefaultPageSettings.Margins = new Margins(36, 36, 36, 38);
        doc.BeginPrint += (_, _) => rowCursor = 0;

        doc.PrintPage += (_, e) =>
        {
            Graphics g = e.Graphics!;
            RectangleF bounds = e.MarginBounds;
            float y = DrawHeader(g, bounds, "INFORME DE SOLICITUDES DE IMPORTACIÓN (PE / TE)", string.IsNullOrWhiteSpace(tituloFiltro) ? $"Total registros: {pedidos.Count}" : $"{tituloFiltro} ({pedidos.Count} registros)");

            if (rowCursor < pedidos.Count)
            {
                float[] cols = [88f, 44f, 76f, bounds.Width - 650f, 130f, 78f, 52f, 76f, 88f, 68f];
                // Nota: ajustar columna proveedor si el ancho difiere por impresora predeterminada
                cols[3] = Math.Max(140f, bounds.Width - (cols[0] + cols[1] + cols[2] + cols[4] + cols[5] + cols[6] + cols[7] + cols[8] + cols[9]));
                string[] hdrs = ["N° Pedido", "Pl.", "Fecha", "Proveedor / Asunto", "Trámite", "SAP PO", "Mon.", "Total Orig.", "Total CLP", "Estado"];
                y = DrawTableHeader(g, bounds.Left, y, cols, hdrs);

                using Font fRow = new("Segoe UI", 7.8f);
                using SolidBrush bCell = new(AppTheme.TextPrimary);
                using SolidBrush bAlt = new(AppTheme.GridAltRow);
                using Pen borderPen = new(AppTheme.CardBorder, 0.7f);

                while (rowCursor < pedidos.Count)
                {
                    if (y + 19f > bounds.Bottom - 34f)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    PedidoImportacion p = pedidos[rowCursor];
                    if (rowCursor % 2 == 1)
                    {
                        g.FillRectangle(bAlt, bounds.Left, y, bounds.Width, 19f);
                    }

                    string[] vals =
                    [
                        p.IdPedido,
                        p.Planta.ToString(),
                        p.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture),
                        p.AsuntoProveedor,
                        DomainNormalizer.ToDisplayText(p.Tramite),
                        p.NumeroPedidoSap,
                        p.MonedaPrincipal.ToString(),
                        p.Total.ToString("N3", ClCulture),
                        $"$ {p.TotalPesos.ToString("N3", ClCulture)}",
                        p.EstadoPedido.ToString()
                    ];
                    DrawTableRow(g, bounds.Left, y, 19f, cols, vals, fRow, bCell, borderPen, rightAlignFromCol: 7);
                    y += 19f;
                    rowCursor++;
                }
            }

            if (y + 28f > bounds.Bottom)
            {
                e.HasMorePages = true;
                return;
            }

            using Font fFoot = new("Segoe UI", 9f, FontStyle.Bold);
            using SolidBrush bNavy = new(AppTheme.SidebarDark);
            g.DrawString($"TOTAL MONTO ACTIVO FILTRADO: $ {totalActivo.ToString("N3", ClCulture)} CLP", fFoot, bNavy, bounds.Left, y + 10f);
            e.HasMorePages = false;
        };

        return doc;
    }

    private static float DrawHeader(Graphics g, RectangleF bounds, string title, string subtitle)
    {
        const float bannerH = 56f;
        using SolidBrush bBanner = new(Color.FromArgb(11, 37, 58));
        using SolidBrush bWhite = new(Color.White);
        using SolidBrush bSubBlue = new(Color.FromArgb(125, 211, 252));
        using Font fTitle = new("Segoe UI", 13f, FontStyle.Bold);
        using Font fSub = new("Segoe UI", 8.8f, FontStyle.Regular);
        using Pen goldPen = new(AppTheme.AccentGold, 2.4f);
        using StringFormat sfRight = new() { Alignment = StringAlignment.Far };

        g.FillRectangle(bBanner, bounds.Left, bounds.Top, bounds.Width, bannerH);

        if (CachedWordmark is not null)
        {
            float logoH = 44f;
            float logoW = CachedWordmark.Width / (float)Math.Max(1, CachedWordmark.Height) * logoH;
            g.DrawImage(CachedWordmark, bounds.Left + 10f, bounds.Top + ((bannerH - logoH) / 2f), logoW, logoH);
        }

        g.DrawString(title, fTitle, bWhite, bounds.Right - 10f, bounds.Top + 8f, sfRight);
        g.DrawString(subtitle, fSub, bSubBlue, bounds.Right - 10f, bounds.Top + 33f, sfRight);
        float lineY = bounds.Top + bannerH;
        g.DrawLine(goldPen, bounds.Left, lineY, bounds.Right, lineY);
        return lineY + 10f;
    }

    private static string FormatQty(decimal value) => value == decimal.Truncate(value) ? value.ToString("N0", ClCulture) : value.ToString("N3", ClCulture);

    private static float DrawTableHeader(Graphics g, float startX, float y, float[] widths, string[] headers)
    {
        using SolidBrush bg = new(AppTheme.SidebarDark);
        using SolidBrush fg = new(Color.White);
        using Font f = new("Segoe UI", 8f, FontStyle.Bold);
        float totalW = widths.Sum();
        g.FillRectangle(bg, startX, y, totalW, 22f);
        float x = startX;
        for (int i = 0; i < headers.Length; i++)
        {
            g.DrawString(headers[i], f, fg, new RectangleF(x + 3f, y + 4f, Math.Max(10f, widths[i] - 6f), 16f));
            x += widths[i];
        }

        return y + 22f;
    }

    private static void DrawTableRow(
        Graphics g,
        float startX,
        float y,
        float h,
        float[] widths,
        string[] values,
        Font font,
        Brush brush,
        Pen borderPen,
        int rightAlignFromCol)
    {
        using StringFormat sfRight = new() { Alignment = StringAlignment.Far, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        using StringFormat sfLeft = new() { Alignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        float x = startX;
        for (int i = 0; i < values.Length; i++)
        {
            RectangleF rect = new(x + 2f, y + 3f, Math.Max(8f, widths[i] - 4f), h - 4f);
            g.DrawString(values[i], font, brush, rect, i >= rightAlignFromCol ? sfRight : sfLeft);
            x += widths[i];
        }

        g.DrawLine(borderPen, startX, y + h, x, y + h);
    }

    private static float[] ComputeScaledWidths(IReadOnlyList<DataGridViewColumn> visCols, float targetWidth)
    {
        float rawSum = visCols.Sum(c => Math.Max(40f, (float)c.Width));
        float scale = targetWidth / Math.Max(1f, rawSum);
        float[] widths = [.. visCols.Select(c => Math.Max(34f, c.Width * scale))];
        widths[^1] = Math.Max(34f, widths[^1] + (targetWidth - widths.Sum()));
        return widths;
    }

    public static void ShowPreviewDialog(IWin32Window owner, PrintDocument doc, string caption)
    {
        try
        {
            using PrintPreviewDialog dlg = new()
            {
                Document = doc,
                Text = caption,
                Icon = AppTheme.LoadAppIcon(),
                WindowState = FormWindowState.Maximized,
                UseAntiAlias = true
            };
            dlg.ShowDialog(owner);
        }
        catch (InvalidPrinterException ex)
        {
            AppLogger.Warn($"Impresora no disponible en vista previa '{doc.DocumentName}': {ex.Message}");
            MessageBox.Show(owner, $"No se detectó una impresora configurada en Windows para generar la vista previa.\nExporte el documento a PDF.\n\nDetalle: {ex.Message}", "Impresora No Disponible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Error en vista previa '{doc.DocumentName}'", ex);
            MessageBox.Show(owner, $"No se pudo mostrar la vista previa:\n{ex.Message}", "Error de Vista Previa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public static void PrintWithDialog(IWin32Window owner, PrintDocument doc)
    {
        try
        {
            using PrintDialog pd = new()
            {
                Document = doc,
                UseEXDialog = true,
                AllowSomePages = false
            };
            if (pd.ShowDialog(owner) == DialogResult.OK)
            {
                doc.Print();
            }
        }
        catch (InvalidPrinterException ex)
        {
            AppLogger.Warn($"Impresora no disponible al imprimir '{doc.DocumentName}': {ex.Message}");
            MessageBox.Show(owner, $"No se detectó una impresora configurada en Windows.\nUse 'Previsualizar Impresión' o exporte a PDF.\n\nDetalle: {ex.Message}", "Impresora No Disponible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Error al imprimir documento '{doc.DocumentName}'", ex);
            MessageBox.Show(owner, $"No se pudo enviar el documento a imprimir:\n{ex.Message}", "Error de Impresión", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
