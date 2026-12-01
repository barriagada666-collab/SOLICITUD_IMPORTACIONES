using System.Drawing.Printing;
using System.Globalization;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;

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

    public static PrintDocument CreatePedidoPrintDocument(PedidoImportacion pedido, PlantaConfiguracion cfg)
    {
        int lineCursor = 0;
        PrintDocument doc = new();
        doc.DocumentName = $"Solicitud_{pedido.IdPedido}";
        doc.DefaultPageSettings.Landscape = pedido.Detalles.Count > 0;
        doc.DefaultPageSettings.Margins = new Margins(42, 42, 38, 42);

        doc.PrintPage += (_, e) =>
        {
            Graphics g = e.Graphics!;
            RectangleF bounds = e.MarginBounds;
            float y = DrawHeader(g, bounds, $"SOLICITUD DE IMPORTACIÓN — PLANTA {pedido.Planta}", $"Documento Oficial N° {pedido.IdPedido} · Fecha: {pedido.FechaPedido:dd-MM-yyyy}");

            if (lineCursor == 0)
            {
                using Font fLbl = new("Segoe UI", 8.5f, FontStyle.Bold);
                using Font fVal = new("Segoe UI", 8.5f, FontStyle.Regular);
                using SolidBrush bPetrol = new(AppTheme.SidebarDark);
                using SolidBrush bTxt = new(AppTheme.TextPrimary);

                g.DrawString($"Proveedor / Asunto: {pedido.AsuntoProveedor}", fLbl, bPetrol, bounds.Left, y);
                g.DrawString($"Trámite: {DomainNormalizer.ToDisplayText(pedido.Tramite)}", fVal, bTxt, bounds.Left + bounds.Width * 0.56f, y);
                y += 18f;

                string sapTxt = string.IsNullOrWhiteSpace(pedido.NumeroPedidoSap) ? "Sin asignar" : pedido.NumeroPedidoSap;
                g.DrawString($"De: {cfg.GerentePlanta} / {cfg.SubGerenteMantencion}   |   Para: {cfg.DestinatarioPara}", fVal, bTxt, bounds.Left, y);
                g.DrawString($"Pedido SAP: {sapTxt}   |   Estado: {pedido.EstadoPedido}", fVal, bTxt, bounds.Left + bounds.Width * 0.56f, y);
                y += 22f;
            }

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
                    d.Posicion.ToString(CultureInfo.InvariantCulture),
                    d.CodSap,
                    d.CodProveedor,
                    d.Destino,
                    d.Proforma,
                    d.Descripcion,
                    d.Cantidad.ToString("0.##", CultureInfo.InvariantCulture),
                    d.CostoUnitario.ToString("N4", ClCulture),
                    d.TotalLinea.ToString("N2", ClCulture),
                    d.Moneda.ToString()
                ];

                DrawTableRow(g, bounds.Left, y, 20f, colWidths, vals, fRow, bCell, borderPen, rightAlignFromCol: 6);
                y += 20f;
                lineCursor++;
            }

            // Bloque final de totales y firmas
            y += 10f;
            using Font fTot = new("Segoe UI", 9.5f, FontStyle.Bold);
            using SolidBrush bGreen = new(AppTheme.AccentEmerald);
            using SolidBrush bNavy = new(AppTheme.SidebarDark);
            g.DrawString($"Sub-Total Detalle: {pedido.MonedaPrincipal} {pedido.Subtotal.ToString("N2", ClCulture)}   |   Sub-Total Pedido: {pedido.MonedaPrincipal} {pedido.Total.ToString("N2", ClCulture)}", fTot, bNavy, bounds.Left, y);
            y += 18f;
            g.DrawString($"TOTAL EN PESOS (CLP): $ {pedido.TotalPesos.ToString("N0", ClCulture)} (Tasa CLP: {pedido.TasaClp.ToString("N2", ClCulture)})", fTot, bGreen, bounds.Left, y);

            float signY = Math.Min(bounds.Bottom - 28f, y + 48f);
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

    public static PrintDocument CreateInformePrintDocument(IReadOnlyList<PedidoImportacion> pedidos, string tituloFiltro)
    {
        int rowCursor = 0;
        decimal totalActivo = pedidos.Where(p => p.EstadoPedido != EstadoPedido.Anulado).Sum(p => p.TotalPesos);

        PrintDocument doc = new();
        doc.DocumentName = "Informe_Solicitudes_PE_TE";
        doc.DefaultPageSettings.Landscape = true;
        doc.DefaultPageSettings.Margins = new Margins(36, 36, 36, 38);

        doc.PrintPage += (_, e) =>
        {
            Graphics g = e.Graphics!;
            RectangleF bounds = e.MarginBounds;
            float y = DrawHeader(g, bounds, "INFORME DE SOLICITUDES DE IMPORTACIÓN (PE / TE)", string.IsNullOrWhiteSpace(tituloFiltro) ? $"Total registros: {pedidos.Count}" : $"{tituloFiltro} ({pedidos.Count} registros)");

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
                    p.Total.ToString("N2", ClCulture),
                    $"$ {p.TotalPesos.ToString("N0", ClCulture)}",
                    p.EstadoPedido.ToString()
                ];
                DrawTableRow(g, bounds.Left, y, 19f, cols, vals, fRow, bCell, borderPen, rightAlignFromCol: 7);
                y += 19f;
                rowCursor++;
            }

            using Font fFoot = new("Segoe UI", 9f, FontStyle.Bold);
            using SolidBrush bNavy = new(AppTheme.SidebarDark);
            g.DrawString($"TOTAL MONTO ACTIVO FILTRADO: $ {totalActivo.ToString("N0", ClCulture)} CLP", fFoot, bNavy, bounds.Left, y + 10f);
            e.HasMorePages = false;
        };

        return doc;
    }

    private static float DrawHeader(Graphics g, RectangleF bounds, string title, string subtitle)
    {
        if (CachedWordmark is not null)
        {
            g.DrawImage(CachedWordmark, bounds.Left, bounds.Top, 130f, 44f);
        }

        using Font fTitle = new("Segoe UI", 13f, FontStyle.Bold);
        using Font fSub = new("Segoe UI", 8.8f, FontStyle.Regular);
        using SolidBrush bPetrol = new(AppTheme.SidebarDark);
        using SolidBrush bTeal = new(AppTheme.AccentCyan);
        using Pen goldPen = new(AppTheme.AccentGold, 2.2f);
        using StringFormat sfRight = new() { Alignment = StringAlignment.Far };

        g.DrawString(title, fTitle, bPetrol, bounds.Right, bounds.Top + 2f, sfRight);
        g.DrawString(subtitle, fSub, bTeal, bounds.Right, bounds.Top + 26f, sfRight);
        float lineY = bounds.Top + 50f;
        g.DrawLine(goldPen, bounds.Left, lineY, bounds.Right, lineY);
        return lineY + 10f;
    }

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

    private static void ShowPreviewDialog(IWin32Window owner, PrintDocument doc, string caption)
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
}
