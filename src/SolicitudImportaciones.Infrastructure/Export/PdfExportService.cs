using System.Globalization;
using iTextSharp.text;
using iTextSharp.text.pdf;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Services;

namespace SolicitudImportaciones.Infrastructure.Export;

/// <summary>Exportador nativo PDF corporativo (Cambiaso Hnos. S.A.C.) sin impresoras virtuales externas.</summary>
public sealed partial class ClosedXmlExportService
{
    private static readonly BaseColor PdfWhite = new(255, 255, 255);
    private static readonly BaseColor PdfBlack = new(15, 23, 42);
    private static readonly BaseColor PdfPetrol = new(11, 60, 93);
    private static readonly BaseColor PdfTeal = new(8, 145, 178);
    private static readonly BaseColor PdfGold = new(201, 164, 110);
    private static readonly BaseColor PdfZebra = new(248, 250, 252);
    private static readonly BaseColor PdfBorder = new(203, 213, 225);
    private static readonly Font PdfFontTitle = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 15f, PdfPetrol);
    private static readonly Font PdfFontSub = FontFactory.GetFont(FontFactory.HELVETICA, 9f, PdfTeal);
    private static readonly Font PdfFontLbl = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8.5f, PdfPetrol);
    private static readonly Font PdfFontVal = FontFactory.GetFont(FontFactory.HELVETICA, 8.5f, PdfBlack);
    private static readonly Font PdfFontHdr = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8f, PdfWhite);
    private static readonly Font PdfFontCell = FontFactory.GetFont(FontFactory.HELVETICA, 7.8f, PdfBlack);
    private static readonly Font PdfFontSummary = FontFactory.GetFont(FontFactory.HELVETICA, 8.5f, PdfBlack);
    private static readonly Font PdfFontSummaryHi = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8.5f, PdfWhite);
    private static readonly CultureInfo ClCulture = CultureInfo.GetCultureInfo("es-CL");

    public string ExportSolicitudImportacionPdf(string filePath, PedidoImportacion pedido, PlantaConfiguracion plantaConfig)
    {
        EnsureDirectory(filePath);
        using FileStream fs = File.Create(filePath);
        using Document doc = new(PageSize.Letter.Rotate(), 26, 26, 24, 28);
        PdfWriter.GetInstance(doc, fs);
        doc.Open();

        AddPdfHeader(doc, "SOLICITUD DE IMPORTACIÓN", $"Documento Oficial Planta {pedido.Planta} — N° {pedido.IdPedido}");

        Font fLbl = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8.5f, PdfPetrol);
        Font fVal = FontFactory.GetFont(FontFactory.HELVETICA, 8.5f, PdfBlack);

        PdfPTable meta = new(4) { WidthPercentage = 100 };
        meta.SetWidths([12f, 44f, 14f, 30f]);
        AddMetaCell(meta, "N° :", fLbl); AddMetaCell(meta, pedido.IdPedido, fLbl);
        AddMetaCell(meta, "ENVIADO :", fLbl); AddMetaCell(meta, pedido.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture), fVal);
        AddMetaCell(meta, "DE :", fLbl); AddMetaCell(meta, $"{plantaConfig.GerentePlanta} ({plantaConfig.CargoGerente})\n{plantaConfig.SubGerenteMantencion} ({plantaConfig.CargoSubGerente})", fVal);
        AddMetaCell(meta, "PARA :", fLbl); AddMetaCell(meta, plantaConfig.DestinatarioPara, fVal);
        AddMetaCell(meta, "ASUNTO :", fLbl); AddMetaCell(meta, $"Solicitud de importación repuestos {pedido.AsuntoProveedor}", fVal);
        AddMetaCell(meta, "TRÁMITE :", fLbl); AddMetaCell(meta, DomainNormalizer.ToDisplayText(pedido.Tramite), fVal);
        if (!string.IsNullOrWhiteSpace(pedido.NumeroPedidoSap))
        {
            AddMetaCell(meta, "PEDIDO SAP :", fLbl); AddMetaCell(meta, pedido.NumeroPedidoSap, fLbl);
            AddMetaCell(meta, "ESTADO :", fLbl); AddMetaCell(meta, pedido.EstadoPedido.ToString().ToUpperInvariant(), fVal);
        }

        meta.SpacingAfter = 10f;
        doc.Add(meta);

        PdfPTable tbl = new(10) { WidthPercentage = 100 };
        tbl.SetWidths([4f, 10f, 11f, 12f, 10f, 26f, 7f, 8f, 8f, 6f]);
        AddPdfTableHeaders(tbl, ["N°", "Cod SAP", "Cod Prov.", "Destino", "Proforma", "Denominación", "Cant.", "Valor", "Total", "Moneda"]);

        for (int i = 0; i < pedido.Detalles.Count; i++)
        {
            DetallePedido d = pedido.Detalles[i];
            BaseColor bg = i % 2 == 1 ? PdfZebra : PdfWhite;
            AddPdfCell(tbl, (i + 1).ToString(CultureInfo.InvariantCulture), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, d.CodSap, bg);
            AddPdfCell(tbl, d.CodProveedor, bg);
            AddPdfCell(tbl, d.Destino, bg);
            AddPdfCell(tbl, d.Proforma, bg);
            AddPdfCell(tbl, d.Descripcion, bg);
            AddPdfCell(tbl, d.Cantidad.ToString("0.##", CultureInfo.InvariantCulture), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, d.CostoUnitario.ToString("N4", CultureInfo.GetCultureInfo("es-CL")), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, d.TotalLinea.ToString("N2", CultureInfo.GetCultureInfo("es-CL")), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, d.Moneda.ToString(), bg, Element.ALIGN_CENTER);
        }

        tbl.SpacingAfter = 10f;
        doc.Add(tbl);

        PdfPTable totTbl = new(2) { WidthPercentage = 42, HorizontalAlignment = Element.ALIGN_RIGHT };
        totTbl.SetWidths([62f, 38f]);
        AddSummaryRow(totTbl, $"Sub-Total {pedido.MonedaPrincipal}", pedido.Subtotal.ToString("N2", CultureInfo.GetCultureInfo("es-CL")), false);
        if (pedido.ValorCostoA1 > 0) AddSummaryRow(totTbl, string.IsNullOrWhiteSpace(pedido.DescCostoA1) ? "Costo Anexo 1" : pedido.DescCostoA1, pedido.ValorCostoA1.ToString("N2", CultureInfo.GetCultureInfo("es-CL")), false);
        if (pedido.ValorCostoA2 > 0) AddSummaryRow(totTbl, string.IsNullOrWhiteSpace(pedido.DescCostoA2) ? "Costo Anexo 2" : pedido.DescCostoA2, pedido.ValorCostoA2.ToString("N2", CultureInfo.GetCultureInfo("es-CL")), false);
        if (pedido.ValorCostoA3 > 0) AddSummaryRow(totTbl, string.IsNullOrWhiteSpace(pedido.DescCostoA3) ? "Costo Anexo 3" : pedido.DescCostoA3, pedido.ValorCostoA3.ToString("N2", CultureInfo.GetCultureInfo("es-CL")), false);
        if (pedido.ValorCostoA4 > 0) AddSummaryRow(totTbl, string.IsNullOrWhiteSpace(pedido.DescCostoA4) ? "Costo Anexo 4" : pedido.DescCostoA4, pedido.ValorCostoA4.ToString("N2", CultureInfo.GetCultureInfo("es-CL")), false);
        AddSummaryRow(totTbl, "Sub-Total Pedido", pedido.Total.ToString("N2", CultureInfo.GetCultureInfo("es-CL")), true);
        if (pedido.TasaClp > 0) AddSummaryRow(totTbl, "Tipo de Cambio CLP", pedido.TasaClp.ToString("N2", CultureInfo.GetCultureInfo("es-CL")), false);
        AddSummaryRow(totTbl, "TOTAL EN PESOS (CLP)", $"$ {pedido.TotalPesos.ToString("N0", CultureInfo.GetCultureInfo("es-CL"))}", true);
        doc.Add(totTbl);

        PdfPTable signs = new(2) { WidthPercentage = 90, SpacingBefore = 32f };
        AddSignCell(signs, $"{plantaConfig.CargoGerente}\n{plantaConfig.GerentePlanta}");
        AddSignCell(signs, $"{plantaConfig.CargoSubGerente}\n{plantaConfig.SubGerenteMantencion}");
        doc.Add(signs);

        doc.Close();
        return filePath;
    }

    public string ExportCotizacionPdf(string filePath, Cotizacion cotizacion)
    {
        EnsureDirectory(filePath);
        using FileStream fs = File.Create(filePath);
        using Document doc = new(PageSize.Letter, 28, 28, 24, 28);
        PdfWriter.GetInstance(doc, fs);
        doc.Open();

        AddPdfHeader(doc, "COTIZACIÓN DE REPUESTOS", $"Solicitud de Cotización N° {cotizacion.IdCotizacion}");

        Font fLbl = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8.5f, PdfPetrol);
        Font fVal = FontFactory.GetFont(FontFactory.HELVETICA, 8.5f, PdfBlack);
        PdfPTable meta = new(2) { WidthPercentage = 100, SpacingAfter = 10f };
        meta.SetWidths([22f, 78f]);
        AddMetaCell(meta, "Fecha :", fLbl); AddMetaCell(meta, cotizacion.FechaCotizacion.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture), fVal);
        AddMetaCell(meta, "Proveedor :", fLbl); AddMetaCell(meta, cotizacion.Proveedor, fLbl);
        AddMetaCell(meta, "Dirección :", fLbl); AddMetaCell(meta, cotizacion.Direccion, fVal);
        AddMetaCell(meta, "Persona Contacto :", fLbl); AddMetaCell(meta, cotizacion.Contacto, fVal);
        AddMetaCell(meta, "Correo :", fLbl); AddMetaCell(meta, cotizacion.CorreoContacto, fVal);
        AddMetaCell(meta, "Fono / Fax :", fLbl); AddMetaCell(meta, cotizacion.FonoFaxContacto, fVal);
        doc.Add(meta);

        PdfPTable tbl = new(5) { WidthPercentage = 100, SpacingAfter = 10f };
        tbl.SetWidths([6f, 18f, 48f, 12f, 16f]);
        AddPdfTableHeaders(tbl, ["N°", "Cod Proveedor", "Descripción Repuesto", "Cantidad", "Anexo"]);

        for (int i = 0; i < cotizacion.Detalles.Count; i++)
        {
            DetalleCotizacion d = cotizacion.Detalles[i];
            BaseColor bg = i % 2 == 1 ? PdfZebra : PdfWhite;
            AddPdfCell(tbl, (i + 1).ToString(CultureInfo.InvariantCulture), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, string.IsNullOrWhiteSpace(d.CodProveedor) ? d.CodSap : d.CodProveedor, bg);
            AddPdfCell(tbl, d.Descripcion, bg);
            AddPdfCell(tbl, d.Cantidad.ToString("0.##", CultureInfo.InvariantCulture), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, d.NombreAnexo, bg);
        }

        doc.Add(tbl);
        if (!string.IsNullOrWhiteSpace(cotizacion.Observacion))
        {
            doc.Add(new Paragraph($"Observación: {cotizacion.Observacion}", fVal));
        }

        doc.Close();
        return filePath;
    }

    public string ExportPendientesPdf(string filePath, int idConsulta, string grupoNombre, DateOnly fecha, IReadOnlyList<ItemPendienteDetalle> pendientes)
    {
        EnsureDirectory(filePath);
        using FileStream fs = File.Create(filePath);
        using Document doc = new(PageSize.Letter.Rotate(), 26, 26, 24, 28);
        PdfWriter.GetInstance(doc, fs);
        doc.Open();

        AddPdfHeader(doc, "SOLICITUD DE IMPORTACIÓN PENDIENTES", $"Consulta SAP N° {idConsulta} | Grupo: {grupoNombre} | Fecha: {fecha:dd-MM-yyyy}");

        PdfPTable tbl = new(8) { WidthPercentage = 100 };
        tbl.SetWidths([11f, 12f, 29f, 10f, 10f, 10f, 9f, 9f]);
        AddPdfTableHeaders(tbl, ["Cod SAP", "Cod Prov.", "Denominación / N° Pedido", "N° SAP", "Fecha", "Solic.", "Recib.", "Pend."]);

        int rowIdx = 0;
        foreach (ItemPendienteDetalle p in pendientes)
        {
            BaseColor bg = rowIdx++ % 2 == 1 ? PdfZebra : PdfWhite;
            AddPdfCell(tbl, p.CodSap, bg);
            AddPdfCell(tbl, p.CodProveedor, bg);
            AddPdfCell(tbl, $"{p.Descripcion} [{p.IdPedido}]", bg);
            AddPdfCell(tbl, p.NumeroPedidoSap, bg);
            AddPdfCell(tbl, p.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.CantidadSolicitada.ToString("0.##", CultureInfo.InvariantCulture), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, p.CantidadRecibida.ToString("0.##", CultureInfo.InvariantCulture), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, p.CantidadPendiente.ToString("0.##", CultureInfo.InvariantCulture), bg, Element.ALIGN_RIGHT);
        }

        doc.Add(tbl);
        doc.Close();
        return filePath;
    }

    public string ExportInformePedidosPdf(string filePath, IReadOnlyList<PedidoImportacion> pedidos, string tituloFiltro)
    {
        EnsureDirectory(filePath);
        using FileStream fs = File.Create(filePath);
        using Document doc = new(PageSize.Letter.Rotate(), 22, 22, 22, 24);
        PdfWriter.GetInstance(doc, fs);
        doc.Open();

        AddPdfHeader(doc, "INFORME CONSOLIDADO DE SOLICITUDES PE / TE", string.IsNullOrWhiteSpace(tituloFiltro) ? $"Total registros: {pedidos.Count}" : $"{tituloFiltro} ({pedidos.Count} solicitudes)");

        PdfPTable tbl = new(10) { WidthPercentage = 100 };
        tbl.SetWidths([11f, 6f, 9f, 24f, 15f, 10f, 7f, 10f, 12f, 9f]);
        AddPdfTableHeaders(tbl, ["N° Pedido", "Planta", "Fecha", "Proveedor / Asunto", "Trámite", "SAP PO", "Mon.", "Total Orig.", "Total CLP", "Estado"]);

        decimal sumClp = 0m;
        int idx = 0;
        foreach (PedidoImportacion p in pedidos)
        {
            BaseColor bg = idx++ % 2 == 1 ? PdfZebra : PdfWhite;
            AddPdfCell(tbl, p.IdPedido, bg);
            AddPdfCell(tbl, p.Planta.ToString(), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.AsuntoProveedor, bg);
            AddPdfCell(tbl, SolicitudImportaciones.Domain.Services.DomainNormalizer.ToDisplayText(p.Tramite), bg);
            AddPdfCell(tbl, p.NumeroPedidoSap, bg);
            AddPdfCell(tbl, p.MonedaPrincipal.ToString(), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.Total.ToString("N2", ClCulture), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, $"$ {p.TotalPesos.ToString("N0", ClCulture)}", bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, p.EstadoPedido.ToString(), bg, Element.ALIGN_CENTER);
            if (p.EstadoPedido != SolicitudImportaciones.Domain.Enums.EstadoPedido.Anulado)
            {
                sumClp += p.TotalPesos;
            }
        }

        tbl.SpacingAfter = 10f;
        doc.Add(tbl);

        PdfPTable totTbl = new(2) { WidthPercentage = 36, HorizontalAlignment = Element.ALIGN_RIGHT };
        totTbl.SetWidths([55f, 45f]);
        AddSummaryRow(totTbl, "TOTAL MONTO ACTIVO (CLP)", $"$ {sumClp.ToString("N0", ClCulture)}", true);
        doc.Add(totTbl);

        doc.Close();
        return filePath;
    }

    private static void AddPdfHeader(Document doc, string titulo, string subtitulo)
    {
        PdfPTable hdr = new(2) { WidthPercentage = 100, SpacingAfter = 10f };
        hdr.SetWidths([25f, 75f]);

        PdfPCell logoCell = new() { Border = Rectangle.BOTTOM_BORDER, BorderColor = PdfGold, BorderWidth = 2f, PaddingBottom = 6f };
        if (CachedWordmarkBytes is not null && CachedWordmarkBytes.Length > 0)
        {
            Image logo = Image.GetInstance(CachedWordmarkBytes);
            logo.ScaleToFit(120f, 44f);
            logoCell.AddElement(logo);
        }

        hdr.AddCell(logoCell);

        PdfPCell txtCell = new()
        {
            Border = Rectangle.BOTTOM_BORDER,
            BorderColor = PdfGold,
            BorderWidth = 2f,
            VerticalAlignment = Element.ALIGN_MIDDLE,
            HorizontalAlignment = Element.ALIGN_RIGHT,
            PaddingBottom = 6f
        };
        Paragraph p1 = new(titulo, PdfFontTitle) { Alignment = Element.ALIGN_RIGHT };
        Paragraph p2 = new(subtitulo, PdfFontSub) { Alignment = Element.ALIGN_RIGHT };
        txtCell.AddElement(p1);
        txtCell.AddElement(p2);
        hdr.AddCell(txtCell);

        doc.Add(hdr);
    }

    private static void AddMetaCell(PdfPTable tbl, string text, Font font)
    {
        PdfPCell cell = new(new Phrase(text, font))
        {
            BorderColor = PdfBorder,
            Padding = 4f
        };
        tbl.AddCell(cell);
    }

    private static void AddPdfTableHeaders(PdfPTable tbl, string[] headers)
    {
        foreach (string h in headers)
        {
            PdfPCell c = new(new Phrase(h, PdfFontHdr))
            {
                BackgroundColor = PdfPetrol,
                BorderColor = PdfBorder,
                HorizontalAlignment = Element.ALIGN_CENTER,
                VerticalAlignment = Element.ALIGN_MIDDLE,
                Padding = 5f
            };
            tbl.AddCell(c);
        }
    }

    private static void AddPdfCell(PdfPTable tbl, string text, BaseColor bg, int align = Element.ALIGN_LEFT)
    {
        PdfPCell c = new(new Phrase(text, PdfFontCell))
        {
            BackgroundColor = bg,
            BorderColor = PdfBorder,
            HorizontalAlignment = align,
            VerticalAlignment = Element.ALIGN_MIDDLE,
            Padding = 4f
        };
        tbl.AddCell(c);
    }

    private static void AddSummaryRow(PdfPTable tbl, string label, string value, bool highlight)
    {
        Font f = highlight ? PdfFontSummaryHi : PdfFontSummary;
        BaseColor bg = highlight ? PdfPetrol : PdfZebra;
        tbl.AddCell(new PdfPCell(new Phrase(label, f)) { BackgroundColor = bg, BorderColor = PdfBorder, Padding = 5f });
        tbl.AddCell(new PdfPCell(new Phrase(value, f)) { BackgroundColor = bg, BorderColor = PdfBorder, Padding = 5f, HorizontalAlignment = Element.ALIGN_RIGHT });
    }

    private static void AddSignCell(PdfPTable tbl, string text)
    {
        PdfPCell cell = new(new Phrase(text, PdfFontLbl))
        {
            Border = Rectangle.TOP_BORDER,
            BorderColor = PdfPetrol,
            HorizontalAlignment = Element.ALIGN_CENTER,
            PaddingTop = 6f,
            PaddingLeft = 24f,
            PaddingRight = 24f
        };
        tbl.AddCell(cell);
    }
}
