using System.Globalization;
using iTextSharp.text;
using iTextSharp.text.pdf;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;
using SolicitudImportaciones.Domain.ValueObjects;

namespace SolicitudImportaciones.Infrastructure.Export;

/// <summary>Exportador nativo PDF corporativo (Cambiaso Hnos. S.A.C.) sin impresoras virtuales externas.</summary>
public sealed partial class ClosedXmlExportService
{
    private static readonly BaseColor PdfWhite = new(255, 255, 255);
    private static readonly BaseColor PdfBlack = new(15, 23, 42);
    private static readonly BaseColor PdfBannerNavy = new(11, 37, 58);
    private static readonly BaseColor PdfPetrol = new(11, 60, 93);
    private static readonly BaseColor PdfTeal = new(8, 145, 178);
    private static readonly BaseColor PdfBannerSub = new(125, 211, 252);
    private static readonly BaseColor PdfGold = new(201, 164, 110);
    private static readonly BaseColor PdfGoldSoft = new(251, 245, 230);
    private static readonly BaseColor PdfMetaBg = new(241, 245, 249);
    private static readonly BaseColor PdfZebra = new(248, 250, 252);
    private static readonly BaseColor PdfBorder = new(203, 213, 225);
    private static readonly BaseColor PdfMuted = new(100, 116, 139);
    private static readonly BaseColor PdfNegative = new(185, 28, 28);

    private static readonly Font PdfFontTitle = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 13.5f, PdfWhite);
    private static readonly Font PdfFontSub = FontFactory.GetFont(FontFactory.HELVETICA, 8.8f, PdfBannerSub);
    private static readonly Font PdfFontLbl = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8.3f, PdfPetrol);
    private static readonly Font PdfFontVal = FontFactory.GetFont(FontFactory.HELVETICA, 8.3f, PdfBlack);
    private static readonly Font PdfFontValBold = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8.3f, PdfBlack);
    private static readonly Font PdfFontHdr = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8.0f, PdfWhite);
    private static readonly Font PdfFontCell = FontFactory.GetFont(FontFactory.HELVETICA, 7.8f, PdfBlack);
    private static readonly Font PdfFontCellBold = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 7.8f, PdfBlack);
    private static readonly Font PdfFontNeg = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8.2f, PdfNegative);
    private static readonly Font PdfFontSummary = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8.3f, PdfBlack);
    private static readonly Font PdfFontSummaryHi = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9.2f, PdfBannerNavy);
    private static readonly Font PdfFontFooter = FontFactory.GetFont(FontFactory.HELVETICA, 7.3f, PdfMuted);
    private static readonly CultureInfo ClCulture = CultureInfo.GetCultureInfo("es-CL");

    public string ExportSolicitudImportacionPdf(string filePath, PedidoImportacion pedido, PlantaConfiguracion plantaConfig)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(plantaConfig);
        EnsureDirectory(filePath);

        using FileStream fs = new(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        using Document doc = new(PageSize.Letter.Rotate(), 24, 24, 22, 34);
        PdfWriter writer = PdfWriter.GetInstance(doc, fs);
        writer.PageEvent = new CorporatePdfPageEvents();
        doc.Open();

        string subTitulo = string.IsNullOrWhiteSpace(plantaConfig.NombrePlanta)
            ? $"Planta {pedido.Planta} · Documento N° {pedido.IdPedido}"
            : $"{plantaConfig.NombrePlanta} · Documento N° {pedido.IdPedido}";
        AddPdfHeader(doc, $"SOLICITUD DE IMPORTACIÓN — PLANTA {pedido.Planta}", subTitulo, landscape: true);

        (string de, string para, string cc) = DomainNormalizer.ResolveOrderParties(pedido, plantaConfig);

        PdfPTable meta = new(4) { WidthPercentage = 100, SpacingBefore = 4f, SpacingAfter = 8f };
        meta.SetWidths([11f, 46f, 13f, 30f]);
        AddMetaCell(meta, "N° Solicitud:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, pedido.IdPedido, PdfFontValBold, isLabel: false);
        AddMetaCell(meta, "Pedido SAP:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, string.IsNullOrWhiteSpace(pedido.NumeroPedidoSap) ? "Sin asignar" : pedido.NumeroPedidoSap, PdfFontValBold, isLabel: false);

        AddMetaCell(meta, "Enviado:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, pedido.FechaPedido.ToDateTime(TimeOnly.MinValue).ToString("dddd, dd 'de' MMMM 'de' yyyy", ClCulture), PdfFontVal, isLabel: false);
        AddMetaCell(meta, "Estado:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, pedido.EstadoPedido.ToString(), PdfFontValBold, isLabel: false);

        AddMetaCell(meta, "De:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, de, PdfFontVal, isLabel: false);
        AddMetaCell(meta, "Para:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, para, PdfFontValBold, isLabel: false);

        AddMetaCell(meta, "Asunto:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, DomainNormalizer.FormatAsuntoExport(pedido.AsuntoProveedor), PdfFontValBold, isLabel: false);
        AddMetaCell(meta, "CC:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, string.IsNullOrWhiteSpace(cc) ? "—" : cc, PdfFontVal, isLabel: false);

        AddMetaCell(meta, "Trámite:", PdfFontLbl, isLabel: true);
        AddMetaSpanCell(meta, $"Para {DomainNormalizer.ToDisplayText(pedido.Tramite)}", PdfFontValBold, colspan: 3);
        doc.Add(meta);

        PdfPTable tbl = new(10) { WidthPercentage = 100, HeaderRows = 1, SplitLate = false };
        tbl.SetWidths([4f, 9.5f, 11f, 12.5f, 10f, 24f, 6.5f, 8.5f, 9f, 5f]);
        AddPdfTableHeaders(tbl, ["N°", "Cod. SAP", "Cod. Proveedor", "Destino", "Proforma", "Denominación", "Cant.", "Valor", "Total", "Mon."]);

        for (int i = 0; i < pedido.Detalles.Count; i++)
        {
            DetallePedido d = pedido.Detalles[i];
            BaseColor bg = i % 2 == 0 ? PdfWhite : PdfZebra;
            AddPdfCell(tbl, (d.Posicion > 0 ? d.Posicion : i + 1).ToString(CultureInfo.InvariantCulture), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, d.CodSap, bg, Element.ALIGN_LEFT);
            AddPdfCell(tbl, d.CodProveedor, bg, Element.ALIGN_LEFT);
            AddPdfCell(tbl, d.Destino, bg, Element.ALIGN_LEFT);
            AddPdfCell(tbl, d.Proforma, bg, Element.ALIGN_LEFT);
            AddPdfCell(tbl, d.Descripcion, bg, Element.ALIGN_LEFT);
            AddPdfCell(tbl, FormatQty(d.Cantidad), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, d.CostoUnitario.ToString("N3", ClCulture), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, d.TotalLinea.ToString("N3", ClCulture), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, d.Moneda.ToString(), bg, Element.ALIGN_CENTER);
        }

        if (pedido.Detalles.Count == 0)
        {
            PdfPCell empty = new(new Phrase("Sin líneas de detalle registradas.", PdfFontCell))
            {
                Colspan = 10,
                HorizontalAlignment = Element.ALIGN_CENTER,
                Padding = 8f,
                BorderColor = PdfBorder
            };
            tbl.AddCell(empty);
        }

        doc.Add(tbl);

        PedidoTotalesCalculo calc = ImportacionCalculator.CalcularTotales(
            pedido.Detalles,
            pedido.ValorCostoA1,
            pedido.ValorCostoA2,
            pedido.ValorCostoA3,
            pedido.ValorCostoA4,
            pedido.TasaDkkLibraUsd,
            pedido.TasaUsdEuro,
            pedido.TasaClp);

        PdfPTable totTbl = new(3) { WidthPercentage = 54, HorizontalAlignment = Element.ALIGN_RIGHT, SpacingBefore = 10f, KeepTogether = true };
        totTbl.SetWidths([54f, 18f, 28f]);
        AddSummaryRow(totTbl, $"Sub-Total ({pedido.MonedaPrincipal}):", pedido.MonedaPrincipal.ToString(), calc.SubtotalDetalle.ToString("N3", ClCulture), bold: true, hi: false);

        (string Desc, decimal Val)[] extras =
        [
            (pedido.DescCostoA1, pedido.ValorCostoA1),
            (pedido.DescCostoA2, pedido.ValorCostoA2),
            (pedido.DescCostoA3, pedido.ValorCostoA3),
            (pedido.DescCostoA4, pedido.ValorCostoA4)
        ];
        foreach ((string desc, decimal val) in extras)
        {
            if (val != 0m)
            {
                string lbl = string.IsNullOrWhiteSpace(desc) ? "Costo / Descuento Anexo:" : $"{desc.TrimEnd(':')}:";
                AddSummaryRow(totTbl, lbl, pedido.MonedaPrincipal.ToString(), val.ToString("N3", ClCulture), bold: false, hi: false, isNegative: val < 0m);
            }
        }

        AddSummaryRow(totTbl, $"Sub-Total Pedido ({pedido.MonedaPrincipal}):", pedido.MonedaPrincipal.ToString(), calc.TotalMonedaOrigen.ToString("N3", ClCulture), bold: true, hi: false);
        if (pedido.TasaDkkLibraUsd > 0m)
        {
            AddSummaryRow(totTbl, "(LIBRA o DKK) a DÓLAR:", $"FX {FormatRate(pedido.TasaDkkLibraUsd)}", calc.PasoIntermedioDkkLibra.ToString("N3", ClCulture), bold: false, hi: false);
        }
        if (pedido.TasaUsdEuro > 0m)
        {
            AddSummaryRow(totTbl, "(DÓLAR) a EURO:", $"FX {FormatRate(pedido.TasaUsdEuro)}", calc.PasoIntermedioEuro.ToString("N3", ClCulture), bold: false, hi: false);
        }
        if (pedido.TasaClp > 0m)
        {
            AddSummaryRow(totTbl, "(DÓLAR o EURO) a PESO:", FormatRate(pedido.TasaClp), calc.TotalPesos.ToString("N3", ClCulture), bold: false, hi: false);
        }

        AddSummaryRow(totTbl, "TOTAL EN PESOS (CLP):", "CLP", $"$ {calc.TotalPesos.ToString("N3", ClCulture)}", bold: true, hi: true);
        doc.Add(totTbl);

        // Separador central borderless para que ambas líneas de firma queden limpias e independientes
        PdfPTable signs = new(3) { WidthPercentage = 92, SpacingBefore = 28f, KeepTogether = true };
        signs.SetWidths([42f, 16f, 42f]);
        AddSignCell(signs, $"{plantaConfig.CargoGerente}\n{plantaConfig.GerentePlanta}");
        signs.AddCell(new PdfPCell { Border = Rectangle.NO_BORDER });
        AddSignCell(signs, $"{plantaConfig.CargoSubGerente}\n{plantaConfig.SubGerenteMantencion}");
        doc.Add(signs);

        doc.Close();
        return filePath;
    }

    public string ExportCotizacionPdf(string filePath, Cotizacion cotizacion)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);
        EnsureDirectory(filePath);

        using FileStream fs = new(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        using Document doc = new(PageSize.Letter, 28, 28, 24, 34);
        PdfWriter writer = PdfWriter.GetInstance(doc, fs);
        writer.PageEvent = new CorporatePdfPageEvents();
        doc.Open();

        AddPdfHeader(doc, $"SOLICITUD DE COTIZACIÓN N° {cotizacion.IdCotizacion}", $"Fecha: {cotizacion.FechaCotizacion:dd-MM-yyyy} · Cambiaso Hnos. S.A.C.", landscape: false);

        PdfPTable meta = new(2) { WidthPercentage = 100, SpacingBefore = 4f, SpacingAfter = 10f };
        meta.SetWidths([24f, 76f]);
        AddMetaCell(meta, "Señor(es) Proveedor:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, cotizacion.Proveedor, PdfFontValBold, isLabel: false);
        AddMetaCell(meta, "Dirección:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, cotizacion.Direccion, PdfFontVal, isLabel: false);
        AddMetaCell(meta, "Contacto / Email:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, JoinNonEmpty(" — ", cotizacion.Contacto, cotizacion.CorreoContacto), PdfFontVal, isLabel: false);
        AddMetaCell(meta, "Fono / Fax:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, cotizacion.FonoFaxContacto, PdfFontVal, isLabel: false);
        AddMetaCell(meta, "Observación:", PdfFontLbl, isLabel: true);
        AddMetaCell(meta, cotizacion.Observacion, PdfFontVal, isLabel: false);
        doc.Add(meta);

        PdfPTable tbl = new(5) { WidthPercentage = 100, HeaderRows = 1, SplitLate = false };
        tbl.SetWidths([5.5f, 18f, 48.5f, 10.5f, 17.5f]);
        AddPdfTableHeaders(tbl, ["N°", "Cód. Proveedor", "Descripción Repuesto", "Cantidad", "Anexo / Plano"]);

        for (int i = 0; i < cotizacion.Detalles.Count; i++)
        {
            DetalleCotizacion d = cotizacion.Detalles[i];
            BaseColor bg = i % 2 == 0 ? PdfWhite : PdfZebra;
            AddPdfCell(tbl, d.Posicion.ToString(CultureInfo.InvariantCulture), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, d.CodProveedor, bg, Element.ALIGN_LEFT);
            AddPdfCell(tbl, d.Descripcion, bg, Element.ALIGN_LEFT);
            AddPdfCell(tbl, FormatQty(d.Cantidad), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, d.NombreAnexo, bg, Element.ALIGN_LEFT);
        }

        if (cotizacion.Detalles.Count == 0)
        {
            PdfPCell empty = new(new Phrase("Sin repuestos asociados a esta cotización.", PdfFontCell))
            {
                Colspan = 5,
                HorizontalAlignment = Element.ALIGN_CENTER,
                Padding = 8f,
                BorderColor = PdfBorder
            };
            tbl.AddCell(empty);
        }

        doc.Add(tbl);
        doc.Close();
        return filePath;
    }

    public string ExportInformePedidosPdf(string filePath, IReadOnlyList<PedidoImportacion> pedidos, string tituloFiltro)
    {
        ArgumentNullException.ThrowIfNull(pedidos);
        EnsureDirectory(filePath);

        using FileStream fs = new(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        using Document doc = new(PageSize.Letter.Rotate(), 24, 24, 22, 34);
        PdfWriter writer = PdfWriter.GetInstance(doc, fs);
        writer.PageEvent = new CorporatePdfPageEvents();
        doc.Open();

        string sub = string.IsNullOrWhiteSpace(tituloFiltro)
            ? $"Todas las solicitudes ({pedidos.Count} solicitudes)"
            : $"{tituloFiltro} ({pedidos.Count} solicitudes)";
        AddPdfHeader(doc, "INFORME CONSOLIDADO DE SOLICITUDES PE / TE", sub, landscape: true);

        PdfPTable tbl = new(10) { WidthPercentage = 100, SpacingBefore = 4f, HeaderRows = 1, SplitLate = false };
        tbl.SetWidths([10f, 5.5f, 8.5f, 22f, 15.5f, 9.5f, 6f, 8.5f, 8.5f, 6f]);
        AddPdfTableHeaders(tbl, ["N° Pedido", "Planta", "Fecha", "Proveedor / Asunto", "Trámite", "SAP PO", "Mon.", "Total Orig.", "Total CLP", "Estado"]);

        decimal totalClp = 0m;
        for (int i = 0; i < pedidos.Count; i++)
        {
            PedidoImportacion p = pedidos[i];
            BaseColor bg = i % 2 == 0 ? PdfWhite : PdfZebra;
            AddPdfCell(tbl, p.IdPedido, bg, Element.ALIGN_LEFT);
            AddPdfCell(tbl, p.Planta.ToString(), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.AsuntoProveedor, bg, Element.ALIGN_LEFT);
            AddPdfCell(tbl, DomainNormalizer.ToDisplayText(p.Tramite), bg, Element.ALIGN_LEFT);
            AddPdfCell(tbl, p.NumeroPedidoSap, bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.MonedaPrincipal.ToString(), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.Total.ToString("N3", ClCulture), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, $"$ {p.TotalPesos.ToString("N3", ClCulture)}", bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, p.EstadoPedido.ToString(), bg, Element.ALIGN_CENTER);

            if (p.EstadoPedido != EstadoPedido.Anulado)
            {
                totalClp += p.TotalPesos;
            }
        }

        if (pedidos.Count == 0)
        {
            PdfPCell empty = new(new Phrase("No existen solicitudes para los filtros indicados.", PdfFontCell))
            {
                Colspan = 10,
                HorizontalAlignment = Element.ALIGN_CENTER,
                Padding = 8f,
                BorderColor = PdfBorder
            };
            tbl.AddCell(empty);
        }

        doc.Add(tbl);

        PdfPTable totTbl = new(3) { WidthPercentage = 46, HorizontalAlignment = Element.ALIGN_RIGHT, SpacingBefore = 10f, KeepTogether = true };
        totTbl.SetWidths([52f, 16f, 32f]);
        AddSummaryRow(totTbl, "TOTAL MONTO ACTIVO (CLP):", "CLP", $"$ {totalClp.ToString("N3", ClCulture)}", bold: true, hi: true);
        doc.Add(totTbl);

        doc.Close();
        return filePath;
    }

    public string ExportInformeProformasPdf(string filePath, IReadOnlyList<ProformaAnalisisItem> proformas, string tituloFiltro)
    {
        ArgumentNullException.ThrowIfNull(proformas);
        EnsureDirectory(filePath);
        using FileStream fs = new(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        using Document doc = new(PageSize.Letter.Rotate(), 24, 24, 22, 34);
        PdfWriter writer = PdfWriter.GetInstance(doc, fs);
        writer.PageEvent = new CorporatePdfPageEvents();
        doc.Open();

        string sub = string.IsNullOrWhiteSpace(tituloFiltro)
            ? $"Todas las proformas ({proformas.Count} registros)"
            : $"{tituloFiltro} ({proformas.Count} registros)";
        AddPdfHeader(doc, "INFORME Y ANÁLISIS DE PROFORMAS PE / TE", sub, landscape: true);

        PdfPTable tbl = new(10) { WidthPercentage = 100, SpacingBefore = 4f, HeaderRows = 1, SplitLate = false };
        tbl.SetWidths([13f, 10f, 5f, 8.5f, 8f, 22.5f, 6f, 5.5f, 10f, 11.5f]);
        AddPdfTableHeaders(tbl, ["N° Proforma", "Solicitud", "Pl.", "Fecha", "Estado", "Proveedor / Asunto", "Lín.", "Mon.", "Monto Orig.", "Monto CLP"]);

        decimal totalClp = 0m;
        for (int i = 0; i < proformas.Count; i++)
        {
            ProformaAnalisisItem p = proformas[i];
            BaseColor bg = i % 2 == 0 ? PdfWhite : PdfZebra;
            AddPdfCell(tbl, p.Proforma, bg, Element.ALIGN_LEFT, bold: true);
            AddPdfCell(tbl, p.IdPedido, bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.Planta.ToString(), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.EstadoPedido.ToString(), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.AsuntoProveedor, bg, Element.ALIGN_LEFT);
            AddPdfCell(tbl, p.LineasAsociadas.ToString(CultureInfo.InvariantCulture), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.MonedaPrincipal.ToString(), bg, Element.ALIGN_CENTER);
            AddPdfCell(tbl, p.MontoProforma.ToString("N3", ClCulture), bg, Element.ALIGN_RIGHT);
            AddPdfCell(tbl, $"$ {p.MontoClpEstimado.ToString("N3", ClCulture)}", bg, Element.ALIGN_RIGHT);

            if (p.EstadoPedido != EstadoPedido.Anulado)
            {
                totalClp += p.MontoClpEstimado;
            }
        }

        if (proformas.Count == 0)
        {
            PdfPCell empty = new(new Phrase("No existen proformas para los filtros indicados.", PdfFontCell))
            {
                Colspan = 10,
                HorizontalAlignment = Element.ALIGN_CENTER,
                Padding = 8f,
                BorderColor = PdfBorder
            };
            tbl.AddCell(empty);
        }

        doc.Add(tbl);

        PdfPTable totTbl = new(3) { WidthPercentage = 48, HorizontalAlignment = Element.ALIGN_RIGHT, SpacingBefore = 10f, KeepTogether = true };
        totTbl.SetWidths([54f, 14f, 32f]);
        AddSummaryRow(totTbl, "TOTAL PROFORMADO ACTIVO (CLP):", "CLP", $"$ {totalClp.ToString("N3", ClCulture)}", bold: true, hi: true);
        doc.Add(totTbl);

        doc.Close();
        return filePath;
    }

    private static void AddPdfHeader(Document doc, string titulo, string subtitulo, bool landscape)
    {
        PdfPTable hdr = new(2) { WidthPercentage = 100, SpacingAfter = 8f };
        hdr.SetWidths(landscape ? [18f, 82f] : [25f, 75f]);

        PdfPCell logoCell = new()
        {
            BackgroundColor = PdfBannerNavy,
            Border = Rectangle.BOTTOM_BORDER,
            BorderColorBottom = PdfGold,
            BorderWidthBottom = 2.4f,
            PaddingLeft = 10f,
            PaddingRight = 6f,
            PaddingTop = 8f,
            PaddingBottom = 8f,
            HorizontalAlignment = Element.ALIGN_LEFT,
            VerticalAlignment = Element.ALIGN_MIDDLE
        };
        if (CachedWordmarkBytes is not null)
        {
            Image img = Image.GetInstance(CachedWordmarkBytes);
            // cambiaso_wordmark.png: 512x269 (~1.903:1) sin deformación
            img.ScaleToFit(104f, 55f);
            logoCell.AddElement(img);
        }

        PdfPCell txtCell = new()
        {
            BackgroundColor = PdfBannerNavy,
            Border = Rectangle.BOTTOM_BORDER,
            BorderColorBottom = PdfGold,
            BorderWidthBottom = 2.4f,
            PaddingLeft = 8f,
            PaddingRight = 12f,
            PaddingTop = 10f,
            PaddingBottom = 10f,
            HorizontalAlignment = Element.ALIGN_RIGHT,
            VerticalAlignment = Element.ALIGN_MIDDLE
        };

        Paragraph pTitle = new(titulo, PdfFontTitle) { Alignment = Element.ALIGN_RIGHT, SpacingAfter = 3f };
        Paragraph pSub = new(subtitulo, PdfFontSub) { Alignment = Element.ALIGN_RIGHT };
        txtCell.AddElement(pTitle);
        txtCell.AddElement(pSub);

        hdr.AddCell(logoCell);
        hdr.AddCell(txtCell);
        doc.Add(hdr);
    }

    private static void AddMetaSpanCell(PdfPTable tbl, string text, Font font, int colspan)
    {
        PdfPCell cell = new(new Phrase(text, font))
        {
            Colspan = colspan,
            BackgroundColor = PdfWhite,
            BorderColor = PdfBorder,
            BorderWidth = 0.5f,
            PaddingLeft = 6f,
            PaddingRight = 6f,
            PaddingTop = 4f,
            PaddingBottom = 4f,
            HorizontalAlignment = Element.ALIGN_LEFT,
            VerticalAlignment = Element.ALIGN_MIDDLE
        };
        tbl.AddCell(cell);
    }

    private static void AddMetaCell(PdfPTable tbl, string text, Font font, bool isLabel)
    {
        PdfPCell cell = new(new Phrase(text, font))
        {
            BackgroundColor = isLabel ? PdfMetaBg : PdfWhite,
            BorderColor = PdfBorder,
            BorderWidth = 0.5f,
            PaddingLeft = 6f,
            PaddingRight = 6f,
            PaddingTop = 4f,
            PaddingBottom = 4f,
            HorizontalAlignment = isLabel ? Element.ALIGN_RIGHT : Element.ALIGN_LEFT,
            VerticalAlignment = Element.ALIGN_MIDDLE
        };
        tbl.AddCell(cell);
    }

    private static void AddPdfTableHeaders(PdfPTable tbl, string[] headers)
    {
        foreach (string h in headers)
        {
            PdfPCell hc = new(new Phrase(h, PdfFontHdr))
            {
                BackgroundColor = PdfPetrol,
                BorderColor = PdfBannerNavy,
                BorderWidth = 0.6f,
                HorizontalAlignment = Element.ALIGN_CENTER,
                VerticalAlignment = Element.ALIGN_MIDDLE,
                PaddingLeft = 4f,
                PaddingRight = 4f,
                PaddingTop = 5.5f,
                PaddingBottom = 5.5f
            };
            tbl.AddCell(hc);
        }
    }

    private static void AddPdfCell(PdfPTable tbl, string text, BaseColor bg, int align, bool bold = false)
    {
        PdfPCell cell = new(new Phrase(text, bold ? PdfFontCellBold : PdfFontCell))
        {
            BackgroundColor = bg,
            BorderColor = PdfBorder,
            BorderWidth = 0.5f,
            HorizontalAlignment = align,
            VerticalAlignment = Element.ALIGN_MIDDLE,
            PaddingLeft = 4f,
            PaddingRight = 4f,
            PaddingTop = 3.8f,
            PaddingBottom = 3.8f
        };
        tbl.AddCell(cell);
    }

    private static void AddSummaryRow(PdfPTable tbl, string label, string unitOrRate, string value, bool bold, bool hi, bool isNegative = false)
    {
        BaseColor bg = hi ? PdfGoldSoft : bold ? PdfMetaBg : PdfWhite;
        BaseColor borderColor = hi ? PdfGold : PdfBorder;
        Font lblFont = hi ? PdfFontSummaryHi : bold ? PdfFontSummary : PdfFontVal;
        Font valFont = hi ? PdfFontSummaryHi : isNegative ? PdfFontNeg : bold ? PdfFontSummary : PdfFontVal;

        PdfPCell lblCell = new(new Phrase(label, lblFont))
        {
            BackgroundColor = bg,
            BorderColor = borderColor,
            BorderWidth = hi ? 1.1f : 0.6f,
            PaddingLeft = 7f,
            PaddingRight = 7f,
            PaddingTop = 4.5f,
            PaddingBottom = 4.5f,
            HorizontalAlignment = Element.ALIGN_RIGHT,
            VerticalAlignment = Element.ALIGN_MIDDLE
        };
        PdfPCell midCell = new(new Phrase(unitOrRate, PdfFontLbl))
        {
            BackgroundColor = bg,
            BorderColor = borderColor,
            BorderWidth = hi ? 1.1f : 0.6f,
            PaddingLeft = 5f,
            PaddingRight = 5f,
            PaddingTop = 4.5f,
            PaddingBottom = 4.5f,
            HorizontalAlignment = Element.ALIGN_CENTER,
            VerticalAlignment = Element.ALIGN_MIDDLE
        };
        PdfPCell valCell = new(new Phrase(value, valFont))
        {
            BackgroundColor = bg,
            BorderColor = borderColor,
            BorderWidth = hi ? 1.1f : 0.6f,
            PaddingLeft = 7f,
            PaddingRight = 7f,
            PaddingTop = 4.5f,
            PaddingBottom = 4.5f,
            HorizontalAlignment = Element.ALIGN_RIGHT,
            VerticalAlignment = Element.ALIGN_MIDDLE
        };
        tbl.AddCell(lblCell);
        tbl.AddCell(midCell);
        tbl.AddCell(valCell);
    }

    private static void AddSignCell(PdfPTable tbl, string text)
    {
        PdfPCell cell = new(new Phrase(text, PdfFontLbl))
        {
            Border = Rectangle.TOP_BORDER,
            BorderColorTop = PdfPetrol,
            BorderWidthTop = 1.1f,
            HorizontalAlignment = Element.ALIGN_CENTER,
            VerticalAlignment = Element.ALIGN_TOP,
            PaddingTop = 6f,
            PaddingLeft = 10f,
            PaddingRight = 10f
        };
        tbl.AddCell(cell);
    }

    private static string FormatQty(decimal value) => value == decimal.Truncate(value) ? value.ToString("N0", ClCulture) : value.ToString("N3", ClCulture);

    private static string FormatRate(decimal value)
    {
        decimal scaled3 = value * 1000m;
        return scaled3 == decimal.Truncate(scaled3) ? value.ToString("N3", ClCulture) : value.ToString("N4", ClCulture);
    }

    private sealed class CorporatePdfPageEvents : PdfPageEventHelper
    {
        private readonly string _timestamp = DateTime.Now.ToString("dd-MM-yyyy HH:mm", ClCulture);

        public override void OnEndPage(PdfWriter writer, Document document)
        {
            PdfContentByte cb = writer.DirectContent;
            float lineY = document.BottomMargin - 10f;
            float textY = document.BottomMargin - 21f;

            cb.SaveState();
            cb.SetColorStroke(PdfBorder);
            cb.SetLineWidth(0.6f);
            cb.MoveTo(document.LeftMargin, lineY);
            cb.LineTo(document.PageSize.Width - document.RightMargin, lineY);
            cb.Stroke();
            cb.RestoreState();

            ColumnText.ShowTextAligned(
                cb,
                Element.ALIGN_LEFT,
                new Phrase("Cambiaso Hnos. S.A.C. — Sistema de Solicitud de Importaciones", PdfFontFooter),
                document.LeftMargin,
                textY,
                0f);

            ColumnText.ShowTextAligned(
                cb,
                Element.ALIGN_RIGHT,
                new Phrase($"Generado {_timestamp} · Pág. {writer.PageNumber}", PdfFontFooter),
                document.PageSize.Width - document.RightMargin,
                textY,
                0f);
        }
    }
}
