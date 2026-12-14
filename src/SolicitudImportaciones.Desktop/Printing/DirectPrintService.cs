using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Drawing.Text;
using System.Globalization;
using SolicitudImportaciones.Desktop.Forms;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;
using SolicitudImportaciones.Domain.ValueObjects;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Desktop.Printing;

/// <summary>Documento de impresión corporativo que conserva orientación/márgenes y permite renderizado en memoria sin bloquear UI.</summary>
public sealed class CorporatePrintDocument : PrintDocument
{
    /// <summary>Indica si la orientación preferida del documento es horizontal.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool PreferredLandscape { get; init; }

    /// <summary>Márgenes predeterminados configurados en centésimas de pulgada.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Margins PreferredMargins { get; init; } = new(36, 36, 36, 38);

    internal void InvokeBeginPrint(PrintEventArgs e) => OnBeginPrint(e);
    internal void InvokePrintPage(PrintPageEventArgs e) => OnPrintPage(e);
    internal void InvokeEndPrint(PrintEventArgs e) => OnEndPrint(e);
}

/// <summary>Motor nativo GDI+ de vista previa e impresión directa para Solicitudes PE/TE, Cotizaciones e Informes.</summary>
public static class DirectPrintService
{
    private static readonly Image? CachedWordmark = AppTheme.LoadEmbeddedImage("cambiaso_wordmark.png");
    private static readonly CultureInfo ClCulture = CultureInfo.GetCultureInfo("es-CL");
    private static readonly Lock PrinterLock = new();
    private static string? _cachedSafePrinter;
    private static string? _lastSelectedPrinter;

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
        int pageNumber = 0;
        bool headerDrawn = false;
        CorporatePrintDocument doc = CreateConfiguredDocument(
            AppTheme.SanitizeFileName($"Solicitud_{pedido.IdPedido}", "Solicitud"),
            landscape: pedido.Detalles.Count > 0,
            margins: new Margins(38, 38, 34, 38));
        doc.BeginPrint += (_, _) =>
        {
            lineCursor = 0;
            pageNumber = 0;
            headerDrawn = false;
        };

        doc.PrintPage += (_, e) =>
        {
            pageNumber++;
            Graphics g = e.Graphics!;
            RectangleF bounds = e.MarginBounds;
            string plantaNombre = pedido.Planta == PlantaCodigo.TE ? "Té" : "PE";
            float y = DrawHeader(g, bounds, $"SOLICITUD DE IMPORTACIÓN — PLANTA {pedido.Planta}", $"Planta {plantaNombre} · Documento N° {pedido.IdPedido}");
            (string de, string para, string cc) = DomainNormalizer.ResolveOrderParties(pedido, cfg);

            void DrawPedidoFooter()
            {
                float fy = bounds.Bottom - 16f;
                using Pen fPen = new(Color.FromArgb(203, 213, 225), 0.7f);
                using Font fFoot = new("Segoe UI", 7.5f, FontStyle.Italic);
                using SolidBrush bGray = new(AppTheme.TextSecondary);
                using StringFormat sfR = new() { Alignment = StringAlignment.Far };
                g.DrawLine(fPen, bounds.Left, fy - 3f, bounds.Right, fy - 3f);
                g.DrawString("Cambiaso Hnos. S.A.C. — Sistema de Solicitud de Importaciones", fFoot, bGray, bounds.Left, fy);
                g.DrawString($"Generado {DateTime.Now:dd-MM-yyyy HH:mm} · Pág. {pageNumber}", fFoot, bGray, bounds.Right, fy, sfR);
            }

            if (!headerDrawn)
            {
                headerDrawn = true;
                using Font fLbl = new("Segoe UI", 8.2f, FontStyle.Bold);
                using Font fVal = new("Segoe UI", 8.2f, FontStyle.Regular);
                using Font fValBold = new("Segoe UI", 8.2f, FontStyle.Bold);
                using SolidBrush bLblBg = new(Color.FromArgb(241, 245, 249));
                using SolidBrush bValBg = new(Color.White);
                using SolidBrush bNavy = new(AppTheme.SidebarDark);
                using SolidBrush bTxt = new(AppTheme.TextPrimary);
                using Pen boxPen = new(Color.FromArgb(203, 213, 225), 0.8f);
                using StringFormat sfLbl = new() { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
                using StringFormat sfVal = new() { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };

                float lblW1 = 88f;
                float leftSectionW = bounds.Width * 0.58f;
                float valW1 = Math.Max(140f, leftSectionW - lblW1);
                float lblW2 = 86f;
                float valW2 = Math.Max(120f, bounds.Width - leftSectionW - lblW2);

                string sapTxt = string.IsNullOrWhiteSpace(pedido.NumeroPedidoSap) ? "Sin asignar" : pedido.NumeroPedidoSap;
                string fechaLarga = pedido.FechaPedido.ToDateTime(TimeOnly.MinValue).ToString("dddd, dd 'de' MMMM 'de' yyyy", ClCulture);
                string deTexto = string.IsNullOrWhiteSpace(de) ? "—" : de;
                string paraTexto = string.IsNullOrWhiteSpace(para) ? "—" : para;
                string ccTexto = string.IsNullOrWhiteSpace(cc) ? "—" : cc;
                string asuntoTexto = DomainNormalizer.FormatAsuntoExport(pedido.AsuntoProveedor);
                string tramiteTexto = $"Para {DomainNormalizer.ToDisplayText(pedido.Tramite).ToUpper(ClCulture)}";

                float deH = Math.Max(20f, g.MeasureString(deTexto, fVal, new SizeF(valW1 - 10f, 140f)).Height + 8f);
                float asuntoH = Math.Max(20f, g.MeasureString(asuntoTexto, fValBold, new SizeF(valW1 - 10f, 80f)).Height + 8f);

                void DrawMetaPair(float rowY, float rowH, string l1, string v1, bool boldV1, string l2, string v2, bool boldV2)
                {
                    float x0 = bounds.Left;
                    float x1 = x0 + lblW1;
                    float x2 = x1 + valW1;
                    float x3 = x2 + lblW2;
                    g.FillRectangle(bLblBg, x0, rowY, lblW1, rowH);
                    g.FillRectangle(bValBg, x1, rowY, valW1, rowH);
                    g.FillRectangle(bLblBg, x2, rowY, lblW2, rowH);
                    g.FillRectangle(bValBg, x3, rowY, valW2, rowH);

                    g.DrawRectangle(boxPen, x0, rowY, lblW1, rowH);
                    g.DrawRectangle(boxPen, x1, rowY, valW1, rowH);
                    g.DrawRectangle(boxPen, x2, rowY, lblW2, rowH);
                    g.DrawRectangle(boxPen, x3, rowY, valW2, rowH);

                    g.DrawString(l1, fLbl, bNavy, new RectangleF(x0 + 4f, rowY + 2f, lblW1 - 8f, rowH - 4f), sfLbl);
                    g.DrawString(v1, boldV1 ? fValBold : fVal, bTxt, new RectangleF(x1 + 6f, rowY + 2f, valW1 - 10f, rowH - 4f), sfVal);
                    g.DrawString(l2, fLbl, bNavy, new RectangleF(x2 + 4f, rowY + 2f, lblW2 - 8f, rowH - 4f), sfLbl);
                    g.DrawString(v2, boldV2 ? fValBold : fVal, bTxt, new RectangleF(x3 + 6f, rowY + 2f, valW2 - 10f, rowH - 4f), sfVal);
                }

                DrawMetaPair(y, 20f, "N° Solicitud:", pedido.IdPedido, true, "Pedido SAP:", sapTxt, true);
                y += 20f;
                DrawMetaPair(y, 20f, "Enviado:", fechaLarga, false, "Estado:", pedido.EstadoPedido.ToString(), false);
                y += 20f;
                DrawMetaPair(y, deH, "De:", deTexto, false, "Para:", paraTexto, true);
                y += deH;
                DrawMetaPair(y, asuntoH, "Asunto:", asuntoTexto, true, "CC:", ccTexto, false);
                y += asuntoH;

                float spanW = valW1 + lblW2 + valW2;
                g.FillRectangle(bLblBg, bounds.Left, y, lblW1, 20f);
                g.FillRectangle(bValBg, bounds.Left + lblW1, y, spanW, 20f);
                g.DrawRectangle(boxPen, bounds.Left, y, lblW1, 20f);
                g.DrawRectangle(boxPen, bounds.Left + lblW1, y, spanW, 20f);
                g.DrawString("Trámite:", fLbl, bNavy, new RectangleF(bounds.Left + 4f, y + 2f, lblW1 - 8f, 16f), sfLbl);
                g.DrawString(tramiteTexto, fValBold, bTxt, new RectangleF(bounds.Left + lblW1 + 6f, y + 2f, spanW - 10f, 16f), sfVal);
                y += 26f;
            }

            if (lineCursor < pedido.Detalles.Count)
            {
                float[] colWidths = [28f, 88f, 94f, 76f, 80f, 180f, 44f, 76f, 80f, 42f];
                float fixedW = colWidths[0] + colWidths[1] + colWidths[2] + colWidths[3] + colWidths[4] + colWidths[6] + colWidths[7] + colWidths[8] + colWidths[9];
                colWidths[5] = Math.Max(110f, bounds.Width - fixedW);
                string[] headers = ["N°", "Cod. SAP", "Cod. Proveedor", "Destino", "Proforma", "Denominación", "Cant.", "Valor", "Total", "Mon."];
                y = DrawTableHeader(g, bounds.Left, y, colWidths, headers);

                using Font fRow = new("Segoe UI", 8f);
                using SolidBrush bCell = new(AppTheme.TextPrimary);
                using SolidBrush bAlt = new(AppTheme.GridAltRow);
                using Pen borderPen = new(Color.FromArgb(203, 213, 225), 0.7f);
                using StringFormat sfLeftWrap = new() { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
                using StringFormat sfCenter = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                using StringFormat sfRight = new() { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

                float maxBodyBottom = bounds.Bottom - 36f;
                while (lineCursor < pedido.Detalles.Count)
                {
                    DetallePedido d = pedido.Detalles[lineCursor];
                    float descH = g.MeasureString(d.Descripcion, fRow, new SizeF(Math.Max(40f, colWidths[5] - 8f), 140f)).Height;
                    float rowH = Math.Max(20f, descH + 8f);
                    if (y + rowH > maxBodyBottom)
                    {
                        DrawPedidoFooter();
                        e.HasMorePages = true;
                        return;
                    }

                    if (lineCursor % 2 == 1)
                    {
                        g.FillRectangle(bAlt, bounds.Left, y, bounds.Width, rowH);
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

                    float x = bounds.Left;
                    for (int c = 0; c < vals.Length; c++)
                    {
                        RectangleF cellRect = new(x, y, colWidths[c], rowH);
                        g.DrawRectangle(borderPen, cellRect.X, cellRect.Y, cellRect.Width, cellRect.Height);
                        RectangleF textRect = new(x + 3f, y + 2f, Math.Max(6f, colWidths[c] - 6f), rowH - 4f);
                        StringFormat fmt = c is 0 or 9 ? sfCenter : c is 6 or 7 or 8 ? sfRight : sfLeftWrap;
                        g.DrawString(vals[c], fRow, bCell, textRect, fmt);
                        x += colWidths[c];
                    }

                    y += rowH;
                    lineCursor++;
                }
            }

            PedidoTotalesCalculo calc = ImportacionCalculator.CalcularTotales(
                pedido.Detalles,
                pedido.ValorCostoA1,
                pedido.ValorCostoA2,
                pedido.ValorCostoA3,
                pedido.ValorCostoA4,
                pedido.TasaDkkLibraUsd,
                pedido.TasaUsdEuro,
                pedido.TasaClp);

            List<(string Label, string RateOrUnit, string Amount, bool Bold, bool Highlight)> summaryRows =
            [
                ($"Sub-Total ({pedido.MonedaPrincipal}):", pedido.MonedaPrincipal.ToString(), calc.SubtotalDetalle.ToString("N3", ClCulture), true, false)
            ];

            (string Desc, decimal Val)[] extras =
            [
                (pedido.DescCostoA1, pedido.ValorCostoA1),
                (pedido.DescCostoA2, pedido.ValorCostoA2),
                (pedido.DescCostoA3, pedido.ValorCostoA3),
                (pedido.DescCostoA4, pedido.ValorCostoA4)
            ];
            foreach ((string desc, decimal val) in extras)
            {
                if (val == 0m) continue;
                string lbl = string.IsNullOrWhiteSpace(desc) ? "Anexo / Descuento" : desc.TrimEnd(':');
                summaryRows.Add(($"{lbl}:", pedido.MonedaPrincipal.ToString(), val.ToString("N3", ClCulture), false, false));
            }

            summaryRows.Add(($"Sub-Total Pedido ({pedido.MonedaPrincipal}):", pedido.MonedaPrincipal.ToString(), calc.TotalMonedaOrigen.ToString("N3", ClCulture), true, false));
            if (pedido.TasaDkkLibraUsd > 0m)
            {
                summaryRows.Add(("(LIBRA o DKK) a DÓLAR:", pedido.TasaDkkLibraUsd.ToString("N4", ClCulture), calc.PasoIntermedioDkkLibra.ToString("N3", ClCulture), false, false));
            }

            if (pedido.TasaUsdEuro > 0m)
            {
                summaryRows.Add(("(DÓLAR) a EURO:", pedido.TasaUsdEuro.ToString("N4", ClCulture), calc.PasoIntermedioEuro.ToString("N3", ClCulture), false, false));
            }

            if (pedido.TasaClp > 0m)
            {
                summaryRows.Add(("(DÓLAR o EURO) a PESO:", pedido.TasaClp.ToString("N4", ClCulture), calc.TotalPesos.ToString("N3", ClCulture), false, false));
            }

            summaryRows.Add(("TOTAL EN PESOS (CLP):", "CLP", $"$ {calc.TotalPesos.ToString("N3", ClCulture)}", true, true));

            float sumTableH = summaryRows.Count * 20f;
            float neededHeight = 14f + sumTableH + 74f;
            if (y + neededHeight > bounds.Bottom - 22f)
            {
                DrawPedidoFooter();
                e.HasMorePages = true;
                return;
            }

            y += 12f;
            float sumW = Math.Min(bounds.Width * 0.54f, 540f);
            float sumX = bounds.Right - sumW;
            float c0W = sumW * 0.55f;
            float c1W = sumW * 0.17f;
            float c2W = sumW - c0W - c1W;

            using Font fSumReg = new("Segoe UI", 8.2f, FontStyle.Regular);
            using Font fSumBold = new("Segoe UI", 8.4f, FontStyle.Bold);
            using SolidBrush bNavyText = new(AppTheme.SidebarDark);
            using SolidBrush bAltRow = new(AppTheme.GridAltRow);
            using SolidBrush bGoldTint = new(Color.FromArgb(254, 243, 199));
            using SolidBrush bWhiteBg = new(Color.White);
            using Pen sumPen = new(Color.FromArgb(203, 213, 225), 0.8f);
            using Pen goldBorderPen = new(AppTheme.AccentGold, 1.1f);
            using StringFormat sfRightSum = new() { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            using StringFormat sfCenterSum = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

            for (int r = 0; r < summaryRows.Count; r++)
            {
                (string lbl, string rateOrUnit, string amount, bool bold, bool highlight) = summaryRows[r];
                Brush bg = highlight ? bGoldTint : (r % 2 == 0 ? bAltRow : bWhiteBg);
                Font f = bold ? fSumBold : fSumReg;
                Pen pen = highlight ? goldBorderPen : sumPen;

                g.FillRectangle(bg, sumX, y, sumW, 20f);
                g.DrawRectangle(pen, sumX, y, c0W, 20f);
                g.DrawRectangle(pen, sumX + c0W, y, c1W, 20f);
                g.DrawRectangle(pen, sumX + c0W + c1W, y, c2W, 20f);

                g.DrawString(lbl, f, bNavyText, new RectangleF(sumX + 4f, y + 1f, c0W - 10f, 18f), sfRightSum);
                g.DrawString(rateOrUnit, f, bNavyText, new RectangleF(sumX + c0W + 2f, y + 1f, c1W - 4f, 18f), sfCenterSum);
                g.DrawString(amount, f, bNavyText, new RectangleF(sumX + c0W + c1W + 2f, y + 1f, c2W - 8f, 18f), sfRightSum);
                y += 20f;
            }

            float signY = Math.Min(bounds.Bottom - 54f, y + 36f);
            using Pen signPen = new(AppTheme.SidebarDark, 1f);
            using Font fSign = new("Segoe UI", 8.2f);
            using StringFormat sfSign = new() { Alignment = StringAlignment.Center };
            float sigW = bounds.Width * 0.34f;
            float leftSigX = bounds.Left + (bounds.Width * 0.25f) - (sigW / 2f);
            float rightSigX = bounds.Left + (bounds.Width * 0.75f) - (sigW / 2f);

            g.DrawLine(signPen, leftSigX, signY, leftSigX + sigW, signY);
            g.DrawString($"{cfg.CargoGerente}\n{cfg.GerentePlanta}", fSign, bNavyText, new RectangleF(leftSigX, signY + 4f, sigW, 32f), sfSign);

            g.DrawLine(signPen, rightSigX, signY, rightSigX + sigW, signY);
            g.DrawString($"{cfg.CargoSubGerente}\n{cfg.SubGerenteMantencion}", fSign, bNavyText, new RectangleF(rightSigX, signY + 4f, sigW, 32f), sfSign);

            DrawPedidoFooter();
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

    public static void ShowPrintPreviewInformeProformas(IWin32Window owner, IReadOnlyList<ProformaAnalisisItem> proformas, string tituloFiltro)
    {
        using PrintDocument doc = CreateInformeProformasPrintDocument(proformas, tituloFiltro);
        ShowPreviewDialog(owner, doc, "Vista Previa — Informe y Análisis de Proformas");
    }

    public static void PrintInformeProformasDirect(IWin32Window owner, IReadOnlyList<ProformaAnalisisItem> proformas, string tituloFiltro)
    {
        using PrintDocument doc = CreateInformeProformasPrintDocument(proformas, tituloFiltro);
        PrintWithDialog(owner, doc);
    }

    public static PrintDocument CreateInformeProformasPrintDocument(IReadOnlyList<ProformaAnalisisItem> proformas, string tituloFiltro)
    {
        int rowCursor = 0;
        decimal totalActivo = proformas.Where(p => p.EstadoPedido != EstadoPedido.Anulado).Sum(p => p.MontoClpEstimado);

        CorporatePrintDocument doc = CreateConfiguredDocument(
            "Informe_Analisis_Proformas",
            landscape: true,
            margins: new Margins(36, 36, 36, 38));
        doc.BeginPrint += (_, _) => rowCursor = 0;

        doc.PrintPage += (_, e) =>
        {
            Graphics g = e.Graphics!;
            RectangleF bounds = e.MarginBounds;
            string sub = string.IsNullOrWhiteSpace(tituloFiltro)
                ? $"Total proformas: {proformas.Count}"
                : $"{tituloFiltro} ({proformas.Count} proformas)";
            float y = DrawHeader(g, bounds, "INFORME Y ANÁLISIS DE PROFORMAS (PE / TE)", sub);

            if (rowCursor < proformas.Count)
            {
                float[] cols = [108f, 82f, 40f, 74f, 64f, 180f, 44f, 46f, 82f, 92f];
                cols[5] = Math.Max(130f, bounds.Width - (cols[0] + cols[1] + cols[2] + cols[3] + cols[4] + cols[6] + cols[7] + cols[8] + cols[9]));
                string[] hdrs = ["N° Proforma", "Solicitud", "Pl.", "Fecha", "Estado", "Proveedor / Asunto", "Lín.", "Mon.", "Monto Orig.", "Monto CLP"];
                y = DrawTableHeader(g, bounds.Left, y, cols, hdrs);

                using Font fRow = new("Segoe UI", 7.8f);
                using SolidBrush bCell = new(AppTheme.TextPrimary);
                using SolidBrush bAlt = new(AppTheme.GridAltRow);
                using Pen borderPen = new(AppTheme.CardBorder, 0.7f);

                while (rowCursor < proformas.Count)
                {
                    if (y + 19f > bounds.Bottom - 34f)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    ProformaAnalisisItem p = proformas[rowCursor];
                    if (rowCursor % 2 == 1)
                    {
                        g.FillRectangle(bAlt, bounds.Left, y, bounds.Width, 19f);
                    }

                    string[] vals =
                    [
                        p.Proforma,
                        p.IdPedido,
                        p.Planta.ToString(),
                        p.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture),
                        p.EstadoPedido.ToString(),
                        p.AsuntoProveedor,
                        p.LineasAsociadas.ToString(CultureInfo.InvariantCulture),
                        p.MonedaPrincipal.ToString(),
                        p.MontoProforma.ToString("N3", ClCulture),
                        $"$ {p.MontoClpEstimado.ToString("N3", ClCulture)}"
                    ];
                    DrawTableRow(g, bounds.Left, y, 19f, cols, vals, fRow, bCell, borderPen, rightAlignFromCol: 8);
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
            g.DrawString($"TOTAL PROFORMADO ACTIVO FILTRADO: $ {totalActivo.ToString("N3", ClCulture)} CLP", fFoot, bNavy, bounds.Left, y + 10f);
            e.HasMorePages = false;
        };

        return doc;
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
        CorporatePrintDocument doc = CreateConfiguredDocument(
            AppTheme.SanitizeFileName($"Cotizacion_{cotizacion.IdCotizacion}", "Cotizacion"),
            landscape: true,
            margins: new Margins(40, 40, 38, 42));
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
        CorporatePrintDocument doc = CreateConfiguredDocument(
            AppTheme.SanitizeFileName(titulo, "Listado"),
            landscape: landscape,
            margins: new Margins(36, 36, 36, 38));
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

        CorporatePrintDocument doc = CreateConfiguredDocument(
            AppTheme.SanitizeFileName(titulo, "Ficha"),
            landscape: visCols.Count > 5,
            margins: new Margins(42, 42, 38, 42));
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

        CorporatePrintDocument doc = CreateConfiguredDocument(
            "Informe_Solicitudes_PE_TE",
            landscape: true,
            margins: new Margins(36, 36, 36, 38));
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

    public static IReadOnlyList<string> GetOrderedInstalledPrinters()
    {
        List<string> printers = [];
        try
        {
            foreach (string printer in PrinterSettings.InstalledPrinters)
            {
                if (!string.IsNullOrWhiteSpace(printer))
                {
                    printers.Add(printer);
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn($"No se pudo enumerar impresoras instaladas: {ex.Message}");
        }

        return printers
            .OrderByDescending(GetPrinterPriorityScore)
            .ToList();
    }

    public static string? GetPreferredOrLastPrinterName()
    {
        IReadOnlyList<string> all = GetOrderedInstalledPrinters();
        if (all.Count == 0)
        {
            return null;
        }

        lock (PrinterLock)
        {
            if (!string.IsNullOrWhiteSpace(_lastSelectedPrinter) &&
                all.Any(p => p.Equals(_lastSelectedPrinter, StringComparison.OrdinalIgnoreCase)))
            {
                return all.First(p => p.Equals(_lastSelectedPrinter, StringComparison.OrdinalIgnoreCase));
            }
        }

        return ResolveSafePreviewPrinterName(all);
    }

    private static int GetPrinterPriorityScore(string printerName)
    {
        if (printerName.Equals("Microsoft Print to PDF", StringComparison.OrdinalIgnoreCase)) return 40;
        if (printerName.Contains("Microsoft XPS", StringComparison.OrdinalIgnoreCase)) return 30;
        if (!printerName.StartsWith(@"\\", StringComparison.Ordinal) &&
            printerName.Contains("PDF", StringComparison.OrdinalIgnoreCase)) return 20;
        if (!printerName.StartsWith(@"\\", StringComparison.Ordinal) &&
            !printerName.Contains("OneNote", StringComparison.OrdinalIgnoreCase)) return 10;
        if (!printerName.StartsWith(@"\\", StringComparison.Ordinal)) return 5;
        return 1;
    }

    private static string? ResolveSafePreviewPrinterName(IReadOnlyList<string>? preloaded = null)
    {
        lock (PrinterLock)
        {
            if (!string.IsNullOrWhiteSpace(_cachedSafePrinter))
            {
                return _cachedSafePrinter;
            }
        }

        IReadOnlyList<string> ordered = preloaded ?? GetOrderedInstalledPrinters();
        string? candidate = ordered.FirstOrDefault(p =>
            !p.StartsWith(@"\\", StringComparison.Ordinal) &&
            new PrinterSettings { PrinterName = p }.IsValid);

        candidate ??= ordered.FirstOrDefault(p => !p.StartsWith(@"\\", StringComparison.Ordinal));

        lock (PrinterLock)
        {
            _cachedSafePrinter = candidate;
            return _cachedSafePrinter;
        }
    }

    private static CorporatePrintDocument CreateConfiguredDocument(string documentName, bool landscape, Margins margins)
    {
        CorporatePrintDocument doc = new()
        {
            DocumentName = documentName,
            PreferredLandscape = landscape,
            PreferredMargins = margins
        };

        ApplySafePrinterAndLayout(doc, preferredPrinter: ResolveSafePreviewPrinterName(), landscape, margins);
        return doc;
    }

    private static void ApplySafePrinterAndLayout(PrintDocument doc, string? preferredPrinter, bool landscape, Margins margins)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(preferredPrinter))
            {
                doc.PrinterSettings.PrinterName = preferredPrinter;
            }

            doc.DefaultPageSettings.Landscape = landscape;
            doc.DefaultPageSettings.Margins = margins;
        }
        catch (InvalidPrinterException)
        {
            // Sin impresora física disponible: el renderizado en memoria funciona igualmente
        }
        catch (Exception ex)
        {
            AppLogger.Warn($"Aviso configurando impresora '{preferredPrinter}' para '{doc.DocumentName}': {ex.Message}");
        }
    }

    internal static List<Bitmap> RenderPagesInMemory(PrintDocument doc)
    {
        if (doc is CorporatePrintDocument corp)
        {
            return RenderCorporatePagesInMemory(corp);
        }

        // Respaldo para PrintDocument externos mediante PreviewPrintController en impresora local segura
        List<Bitmap> fallbackPages = [];
        string? safe = ResolveSafePreviewPrinterName();
        if (!string.IsNullOrWhiteSpace(safe))
        {
            doc.PrinterSettings.PrinterName = safe;
        }

        PrintController prevController = doc.PrintController;
        PreviewPrintController preview = new();
        doc.PrintController = preview;
        try
        {
            doc.Print();
            foreach (PreviewPageInfo ppi in preview.GetPreviewPageInfo())
            {
                if (ppi.Image is not null)
                {
                    fallbackPages.Add(new Bitmap(ppi.Image));
                }
            }
        }
        finally
        {
            doc.PrintController = prevController;
        }

        return fallbackPages;
    }

    private static List<Bitmap> RenderCorporatePagesInMemory(CorporatePrintDocument corp)
    {
        List<Bitmap> rendered = [];
        bool landscape = corp.PreferredLandscape;
        Margins m = corp.PreferredMargins;

        const float scale = 2.0f;
        int pageW = landscape ? 1100 : 850;
        int pageH = landscape ? 850 : 1100;
        Rectangle pageBounds = new(0, 0, pageW, pageH);
        Rectangle marginBounds = new(
            m.Left,
            m.Top,
            Math.Max(100, pageW - m.Left - m.Right),
            Math.Max(100, pageH - m.Top - m.Bottom));

        PageSettings? pageSettings = null;
        try
        {
            pageSettings = (PageSettings)corp.DefaultPageSettings.Clone();
            pageSettings.Landscape = landscape;
            pageSettings.Margins = m;
        }
        catch
        {
            pageSettings = null;
        }

        corp.InvokeBeginPrint(new PrintEventArgs());
        try
        {
            const int maxPages = 500;
            for (int page = 0; page < maxPages; page++)
            {
                Bitmap bmp = new((int)(pageW * scale), (int)(pageH * scale), PixelFormat.Format32bppPArgb);
                bmp.SetResolution(100f, 100f);

                bool hasMore;
                try
                {
                    using Graphics g = Graphics.FromImage(bmp);
                    g.Clear(Color.White);
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.ScaleTransform(scale, scale);

                    PrintPageEventArgs ev = new(g, marginBounds, pageBounds, pageSettings!);
                    corp.InvokePrintPage(ev);
                    hasMore = ev.HasMorePages;
                }
                catch
                {
                    bmp.Dispose();
                    throw;
                }

                rendered.Add(bmp);
                if (!hasMore)
                {
                    break;
                }
            }
        }
        finally
        {
            corp.InvokeEndPrint(new PrintEventArgs());
        }

        return rendered;
    }

    public static void ShowPreviewDialog(IWin32Window owner, PrintDocument doc, string caption)
    {
        try
        {
            using CorporatePrintPreviewDialog dlg = new(doc, caption);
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

    public static void PrintToNamedPrinter(IWin32Window owner, PrintDocument doc, string printerName)
    {
        try
        {
            if (doc is CorporatePrintDocument corp)
            {
                ApplySafePrinterAndLayout(corp, printerName, corp.PreferredLandscape, corp.PreferredMargins);
            }
            else
            {
                doc.PrinterSettings.PrinterName = printerName;
            }

            lock (PrinterLock)
            {
                _lastSelectedPrinter = printerName;
            }

            doc.Print();
        }
        catch (InvalidPrinterException ex)
        {
            AppLogger.Warn($"Impresora '{printerName}' no disponible al imprimir '{doc.DocumentName}': {ex.Message}");
            MessageBox.Show(owner, $"La impresora '{printerName}' no está disponible en este equipo.\nElija otra impresora (ej. Microsoft Print to PDF) o exporte a PDF.\n\nDetalle: {ex.Message}", "Impresora No Disponible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Error al imprimir documento '{doc.DocumentName}' en '{printerName}'", ex);
            MessageBox.Show(owner, $"No se pudo enviar el documento a imprimir:\n{ex.Message}", "Error de Impresión", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public static void PrintWithDialog(IWin32Window owner, PrintDocument doc, string? preferredPrinter = null)
    {
        try
        {
            string? targetPrinter = string.IsNullOrWhiteSpace(preferredPrinter)
                ? GetPreferredOrLastPrinterName()
                : preferredPrinter;

            if (doc is CorporatePrintDocument corp)
            {
                ApplySafePrinterAndLayout(corp, targetPrinter, corp.PreferredLandscape, corp.PreferredMargins);
            }
            else if (!string.IsNullOrWhiteSpace(targetPrinter))
            {
                doc.PrinterSettings.PrinterName = targetPrinter;
            }

            using PrintDialog pd = new()
            {
                Document = doc,
                UseEXDialog = true,
                AllowSomePages = false
            };
            if (pd.ShowDialog(owner) == DialogResult.OK)
            {
                string chosen = doc.PrinterSettings.PrinterName;
                if (!string.IsNullOrWhiteSpace(chosen))
                {
                    lock (PrinterLock)
                    {
                        _lastSelectedPrinter = chosen;
                    }
                }

                if (doc is CorporatePrintDocument corpAfter)
                {
                    ApplySafePrinterAndLayout(corpAfter, chosen, corpAfter.PreferredLandscape, corpAfter.PreferredMargins);
                }

                doc.Print();
            }
        }
        catch (InvalidPrinterException ex)
        {
            AppLogger.Warn($"Impresora no disponible al imprimir '{doc.DocumentName}': {ex.Message}");
            MessageBox.Show(owner, $"No se detectó una impresora configurada en Windows.\nElija Microsoft Print to PDF o exporte a PDF.\n\nDetalle: {ex.Message}", "Impresora No Disponible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Error al imprimir documento '{doc.DocumentName}'", ex);
            MessageBox.Show(owner, $"No se pudo enviar el documento a imprimir:\n{ex.Message}", "Error de Impresión", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
