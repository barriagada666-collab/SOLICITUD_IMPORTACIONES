using System.Globalization;
using System.Reflection;
using ClosedXML.Excel;
using ClosedXML.Excel.Drawings;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;
using SolicitudImportaciones.Domain.ValueObjects;

namespace SolicitudImportaciones.Infrastructure.Export;

/// <summary>
/// Exportación corporativa en Excel (.xlsx) y PDF sin dependencia de Excel COM ni impresoras externas.
/// Mantiene la fidelidad visual de las plantillas Cambiaso Hnos. S.A.C. (PE, TE, Cotización, Recepción, Auditoría e Informes).
/// </summary>
public sealed partial class ClosedXmlExportService : SolicitudImportaciones.Application.Interfaces.IExportService
{
    private static readonly XLColor BannerNavy = XLColor.FromHtml("#0B253A");
    private static readonly XLColor PetrolDark = XLColor.FromHtml("#0B3C5D");
    private static readonly XLColor TealAccent = XLColor.FromHtml("#0891B2");
    private static readonly XLColor BannerSubBlue = XLColor.FromHtml("#7DD3FC");
    private static readonly XLColor GoldAccent = XLColor.FromHtml("#C9A46E");
    private static readonly XLColor GoldSoftFill = XLColor.FromHtml("#FBF5E6");
    private static readonly XLColor HeaderOrange = XLColor.FromHtml("#EA580C");
    private static readonly XLColor ZebraFill = XLColor.FromHtml("#F8FAFC");
    private static readonly XLColor GridBorder = XLColor.FromHtml("#CBD5E1");
    private static readonly XLColor MetaBg = XLColor.FromHtml("#F1F5F9");
    private static readonly XLColor NegativeRed = XLColor.FromHtml("#B91C1C");

    private static readonly CultureInfo EsCl = CultureInfo.GetCultureInfo("es-CL");
    private static readonly byte[]? CachedWordmarkBytes = LoadEmbeddedWordmarkBytes();

    private static byte[]? LoadEmbeddedWordmarkBytes()
    {
        Assembly asm = typeof(ClosedXmlExportService).Assembly;
        string? resName = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("cambiaso_wordmark.png", StringComparison.OrdinalIgnoreCase));
        if (resName is null) return null;
        using Stream? s = asm.GetManifestResourceStream(resName);
        if (s is null) return null;
        using MemoryStream ms = new();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    public string ExportSolicitudImportacionExcel(string filePath, PedidoImportacion pedido, PlantaConfiguracion plantaConfig)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(plantaConfig);
        EnsureDirectory(filePath);

        using XLWorkbook wb = new();
        string sheetName = pedido.Planta == PlantaCodigo.PE ? "Solicitud Planta Pe" : "Solicitud Planta Te";
        IXLWorksheet ws = wb.Worksheets.Add(sheetName);
        ConfigurePageSetup(ws, XLPageOrientation.Portrait, fitWidth: 1, fitHeight: 0);

        ConfigureColWidths(ws, [5.0, 14.5, 20.0, 19.0, 14.0, 44.0, 11.0, 14.5, 16.5, 10.5]);

        string subPlanta = string.IsNullOrWhiteSpace(plantaConfig.NombrePlanta)
            ? $"Planta {pedido.Planta} — División Cambiaso Hnos. S.A.C."
            : $"{plantaConfig.NombrePlanta} — Cambiaso Hnos. S.A.C.";
        WriteCorporateBanner(ws, totalCols: 10, "SOLICITUD DE IMPORTACIÓN", subPlanta, wordmarkEndCol: 2);

        // Fila 4..10: Bloque metadata limpio idéntico a plantilla impresa (sin Consulta SAP heredada)
        (string remitentes, string paraDest, string ccDest) = DomainNormalizer.ResolveOrderParties(pedido, plantaConfig);
        WriteMetaRow(ws, 4, "N° :", pedido.IdPedido, boldVal: true, valueEndCol: 7);
        WriteMetaRow(ws, 5, "DE :", remitentes, boldVal: false, valueEndCol: 7);
        ws.Row(5).Height = CalculateWrappedRowHeight((remitentes, 70.0)) + 4.0;

        string fechaLarga = pedido.FechaPedido.ToDateTime(TimeOnly.MinValue).ToString("dddd, dd 'de' MMMM 'de' yyyy", EsCl);
        WriteMetaRow(ws, 6, "ENVIADO :", fechaLarga, boldVal: false, valueEndCol: 7);
        WriteMetaRow(ws, 7, "PARA :", paraDest, boldVal: false, valueEndCol: 10);
        WriteMetaRow(ws, 8, "CC :", ccDest, boldVal: false, valueEndCol: 10);
        WriteMetaRow(ws, 9, "ASUNTO :", DomainNormalizer.FormatAsuntoExport(pedido.AsuntoProveedor), boldVal: true, valueEndCol: 10);
        WriteMetaRow(ws, 10, "TRÁMITE :", $"Para {DomainNormalizer.ToDisplayText(pedido.Tramite)}", boldVal: true, valueEndCol: 10);

        // Bloque derecho superior (Cols 8..10): Pedido SAP y Estado
        ws.Cell(4, 8).Value = "PEDIDO SAP :";
        ws.Cell(4, 8).Style.Font.Bold = true;
        ws.Cell(4, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        ws.Cell(4, 8).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Cell(4, 9).Value = string.IsNullOrWhiteSpace(pedido.NumeroPedidoSap) ? "Sin asignar" : pedido.NumeroPedidoSap;
        IXLRange sapValRng = ws.Range(4, 9, 4, 10).Merge();
        sapValRng.Style.Font.Bold = true;
        sapValRng.Style.Font.FontColor = string.IsNullOrWhiteSpace(pedido.NumeroPedidoSap) ? TealAccent : PetrolDark;
        sapValRng.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        sapValRng.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        ws.Cell(5, 8).Value = "ESTADO :";
        ws.Cell(5, 8).Style.Font.Bold = true;
        ws.Cell(5, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        ws.Cell(5, 8).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Cell(5, 9).Value = pedido.EstadoPedido.ToString();
        IXLRange estValRng = ws.Range(5, 9, 5, 10).Merge();
        estValRng.Style.Font.Bold = true;
        estValRng.Style.Font.FontColor = PetrolDark;
        estValRng.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        estValRng.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        ws.Row(11).Height = 8;

        // Sección Detalle Solicitud
        ws.Cell(12, 1).Value = "DETALLE DE SOLICITUD";
        IXLRange secRange = ws.Range(12, 1, 12, 10).Merge();
        secRange.Style.Font.Bold = true;
        secRange.Style.Font.FontSize = 10.5;
        secRange.Style.Font.FontColor = XLColor.White;
        secRange.Style.Fill.BackgroundColor = PetrolDark;
        secRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        secRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Row(12).Height = 22;

        const int headerRow = 13;
        string[] headers = ["N°", "Cod. SAP", "Cod. Proveedor", "Destino", "Proforma", "Denominación", "Cantidad", "Valor", "Total", "Moneda"];
        WriteTableHeaderRow(ws, headerRow, headers, TealAccent, height: 24);
        ws.PageSetup.SetRowsToRepeatAtTop(headerRow, headerRow);

        int firstDetailRow = headerRow + 1;
        int r = firstDetailRow;
        for (int i = 0; i < pedido.Detalles.Count; i++)
        {
            DetallePedido d = pedido.Detalles[i];
            ws.Cell(r, 1).Value = d.Posicion > 0 ? d.Posicion : i + 1;
            ws.Cell(r, 2).Value = d.CodSap;
            ws.Cell(r, 3).Value = d.CodProveedor;
            ws.Cell(r, 4).Value = d.Destino;
            ws.Cell(r, 5).Value = d.Proforma;
            ws.Cell(r, 6).Value = d.Descripcion;
            ws.Cell(r, 7).Value = (double)d.Cantidad;
            ws.Cell(r, 8).Value = (double)d.CostoUnitario;
            ws.Cell(r, 9).FormulaA1 = $"=ROUND(G{r}*H{r},3)";
            ws.Cell(r, 10).Value = d.Moneda.ToString();

            ws.Cell(r, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 7).Style.NumberFormat.Format = QuantityFormat(d.Cantidad);
            ws.Cell(r, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 8).Style.NumberFormat.Format = "#,##0.000";
            ws.Cell(r, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 9).Style.NumberFormat.Format = "#,##0.000";
            ws.Cell(r, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            for (int c = 3; c <= 6; c++)
            {
                ws.Cell(r, c).Style.Alignment.WrapText = true;
            }

            IXLRange rowRange = ws.Range(r, 1, r, 10);
            ApplyDetailRowStyle(rowRange, isAlt: i % 2 == 1);
            ws.Row(r).Height = CalculateWrappedRowHeight(
                18.0,
                (d.CodProveedor, 20.0),
                (d.Destino, 19.0),
                (d.Proforma, 14.0),
                (d.Descripcion, 44.0));
            r++;
        }

        if (pedido.Detalles.Count == 0)
        {
            ws.Cell(r, 1).Value = "Sin líneas de detalle registradas.";
            IXLRange emptyRng = ws.Range(r, 1, r, 10).Merge();
            emptyRng.Style.Font.Italic = true;
            emptyRng.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ApplyDetailRowStyle(emptyRng, isAlt: false);
            ws.Row(r).Height = 20;
            r++;
        }

        int lastDetailRow = Math.Max(firstDetailRow, r - 1);
        ws.Row(r).Height = 8;
        r++;

        // Bloque de Subtotales, Anexos (positivos y negativos) y Conversiones FX a 3 decimales
        PedidoTotalesCalculo calc = ImportacionCalculator.CalcularTotales(
            pedido.Detalles,
            pedido.ValorCostoA1,
            pedido.ValorCostoA2,
            pedido.ValorCostoA3,
            pedido.ValorCostoA4,
            pedido.TasaDkkLibraUsd,
            pedido.TasaUsdEuro,
            pedido.TasaClp);

        int subDetRow = r;
        WriteFinancialSummaryRow(
            ws,
            r,
            $"Sub-Total {pedido.MonedaPrincipal} :",
            formulaOrValue: pedido.Detalles.Count > 0 ? $"=ROUND(SUM(I{firstDetailRow}:I{lastDetailRow}),3)" : "0",
            isFormula: true,
            numFormat: "#,##0.000",
            unitLabel: pedido.MonedaPrincipal.ToString(),
            bold: true,
            highlight: false);
        r++;

        int firstExtraRow = r;
        (string Desc, decimal Val)[] extras =
        [
            (pedido.DescCostoA1, pedido.ValorCostoA1),
            (pedido.DescCostoA2, pedido.ValorCostoA2),
            (pedido.DescCostoA3, pedido.ValorCostoA3),
            (pedido.DescCostoA4, pedido.ValorCostoA4)
        ];
        bool hasAnyExtra = false;
        foreach ((string desc, decimal val) in extras)
        {
            if (val != 0m)
            {
                hasAnyExtra = true;
                string lbl = string.IsNullOrWhiteSpace(desc) ? "Costo / Descuento Anexo :" : $"{desc.TrimEnd(':')} :";
                WriteFinancialSummaryRow(
                    ws,
                    r,
                    lbl,
                    formulaOrValue: null,
                    isFormula: false,
                    numFormat: "#,##0.000",
                    unitLabel: pedido.MonedaPrincipal.ToString(),
                    bold: false,
                    highlight: false,
                    numericValue: val);
                r++;
            }
        }

        int lastExtraRow = r - 1;
        WriteFinancialSummaryRow(
            ws,
            r,
            "Sub-Total Pedido :",
            formulaOrValue: hasAnyExtra ? $"=MAX(0,ROUND(I{subDetRow}+SUM(I{firstExtraRow}:I{lastExtraRow}),3))" : $"=I{subDetRow}",
            isFormula: true,
            numFormat: "#,##0.000",
            unitLabel: pedido.MonedaPrincipal.ToString(),
            bold: true,
            highlight: false);
        int runningBaseRow = r;
        r++;

        if (pedido.TasaDkkLibraUsd > 0m)
        {
            string dkkRateInv = pedido.TasaDkkLibraUsd.ToString(CultureInfo.InvariantCulture);
            string dkkFormula = pedido.TasaUsdEuro > 0m
                ? $"=ROUND(I{runningBaseRow}*{dkkRateInv},3)"
                : $"=ROUND(I{runningBaseRow}/{dkkRateInv},3)";
            WriteFinancialSummaryRow(
                ws,
                r,
                $"(LIBRA o DKK) a DÓLAR (FX {FormatRateText(pedido.TasaDkkLibraUsd)}) :",
                formulaOrValue: dkkFormula,
                isFormula: true,
                numFormat: "#,##0.000",
                unitLabel: "USD",
                bold: false,
                highlight: false,
                numericValue: calc.PasoIntermedioDkkLibra);
            runningBaseRow = r;
            r++;
        }

        if (pedido.TasaUsdEuro > 0m)
        {
            string eurRateInv = pedido.TasaUsdEuro.ToString(CultureInfo.InvariantCulture);
            WriteFinancialSummaryRow(
                ws,
                r,
                $"(DÓLAR) a EURO (FX {FormatRateText(pedido.TasaUsdEuro)}) :",
                formulaOrValue: $"=ROUND(I{runningBaseRow}*{eurRateInv},3)",
                isFormula: true,
                numFormat: "#,##0.000",
                unitLabel: "EURO",
                bold: false,
                highlight: false,
                numericValue: calc.PasoIntermedioEuro);
            runningBaseRow = r;
            r++;
        }

        int clpRateRow = r;
        if (pedido.TasaClp > 0m)
        {
            WriteFinancialSummaryRow(
                ws,
                r,
                "(DÓLAR o EURO) a PESO :",
                formulaOrValue: null,
                isFormula: false,
                numFormat: RateFormat(pedido.TasaClp),
                unitLabel: "CLP/Div",
                bold: false,
                highlight: false,
                numericValue: pedido.TasaClp);
            r++;
        }

        // Total Pesos CLP con 3 decimales
        string clpFormula = pedido.TasaClp > 0m
            ? $"=ROUND(I{runningBaseRow}*I{clpRateRow},3)"
            : $"=ROUND(I{runningBaseRow},3)";
        WriteFinancialSummaryRow(
            ws,
            r,
            "TOTAL EN PESOS (CLP) :",
            formulaOrValue: clpFormula,
            isFormula: true,
            numFormat: "$ #,##0.000",
            unitLabel: "CLP",
            bold: true,
            highlight: true);

        // Firmas (Cols 2..4 y Cols 7..9 con WrapText y altura compacta para evitar salto huérfano)
        ws.Row(r + 1).Height = 14;
        int signRow = r + 2;
        ws.Row(signRow).Height = 16;
        ws.Row(signRow + 1).Height = 17;

        IXLRange leftSign = ws.Range(signRow, 2, signRow + 1, 4).Merge();
        leftSign.Value = $"{plantaConfig.CargoGerente}\n{plantaConfig.GerentePlanta}";
        leftSign.Style.Border.TopBorder = XLBorderStyleValues.Medium;
        leftSign.Style.Border.TopBorderColor = PetrolDark;
        leftSign.Style.Font.Bold = true;
        leftSign.Style.Font.FontSize = 9.5;
        leftSign.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        leftSign.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        leftSign.Style.Alignment.WrapText = true;

        IXLRange rightSign = ws.Range(signRow, 7, signRow + 1, 9).Merge();
        rightSign.Value = $"{plantaConfig.CargoSubGerente}\n{plantaConfig.SubGerenteMantencion}";
        rightSign.Style.Border.TopBorder = XLBorderStyleValues.Medium;
        rightSign.Style.Border.TopBorderColor = PetrolDark;
        rightSign.Style.Font.Bold = true;
        rightSign.Style.Font.FontSize = 9.5;
        rightSign.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        rightSign.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        rightSign.Style.Alignment.WrapText = true;

        // Segunda hoja: Proformas / Anexos vinculados
        List<DetallePedido> conProformas = [.. pedido.Detalles.Where(d => !string.IsNullOrWhiteSpace(d.PathProforma) || !string.IsNullOrWhiteSpace(d.Proforma))];
        if (conProformas.Count > 0)
        {
            IXLWorksheet wsAnexos = wb.Worksheets.Add("Proformas y Anexos");
            ConfigurePageSetup(wsAnexos, XLPageOrientation.Portrait, fitWidth: 1, fitHeight: 0);
            ConfigureColWidths(wsAnexos, [6.0, 22.0, 72.0]);
            WriteCorporateBanner(wsAnexos, totalCols: 3, $"PROFORMAS Y ANEXOS — {pedido.IdPedido}", $"Planta {pedido.Planta} · {pedido.AsuntoProveedor}", wordmarkEndCol: 2);

            WriteTableHeaderRow(wsAnexos, 4, ["N°", "N° Proforma / Ref.", "Archivo / Ruta Vinculada"], HeaderOrange, height: 24);
            wsAnexos.PageSetup.SetRowsToRepeatAtTop(4, 4);

            int ar = 5;
            foreach (DetallePedido det in conProformas)
            {
                wsAnexos.Cell(ar, 1).Value = det.Posicion;
                wsAnexos.Cell(ar, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                wsAnexos.Cell(ar, 2).Value = det.Proforma;
                wsAnexos.Cell(ar, 2).Style.Alignment.WrapText = true;
                string rutaText = string.IsNullOrWhiteSpace(det.PathProforma) ? "(Sin archivo local adjunto)" : det.PathProforma;
                wsAnexos.Cell(ar, 3).Value = rutaText;
                wsAnexos.Cell(ar, 3).Style.Alignment.WrapText = true;

                IXLRange aRng = wsAnexos.Range(ar, 1, ar, 3);
                ApplyDetailRowStyle(aRng, isAlt: (ar - 5) % 2 == 1);
                wsAnexos.Row(ar).Height = CalculateWrappedRowHeight((det.Proforma, 22.0), (rutaText, 72.0));

                if (!string.IsNullOrWhiteSpace(det.PathProforma) && File.Exists(det.PathProforma) && IsImageFile(det.PathProforma))
                {
                    ar++;
                    IXLPicture pic = wsAnexos.AddPicture(det.PathProforma);
                    pic.MoveTo(wsAnexos.Cell(ar, 2), 4, 4).WithSize(280, 180);
                    wsAnexos.Row(ar).Height = 148;
                }

                ar++;
            }
        }

        wb.SaveAs(filePath);
        return filePath;
    }

    public string ExportCotizacionExcel(string filePath, Cotizacion cotizacion)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);
        EnsureDirectory(filePath);

        using XLWorkbook wb = new();
        IXLWorksheet ws = wb.Worksheets.Add("Cotización");
        ConfigurePageSetup(ws, XLPageOrientation.Portrait, fitWidth: 1, fitHeight: 0);
        // 5 columnas: ajuste limpio a 1 página de ancho sin partir columnas
        ConfigureColWidths(ws, [6.0, 20.0, 56.0, 12.0, 26.0]);
        WriteCorporateBanner(ws, totalCols: 5, "SOLICITUD DE COTIZACIÓN", $"Cambiaso Hnos. S.A.C. · Documento N° {cotizacion.IdCotizacion}", wordmarkEndCol: 2);

        WriteMetaRowMerged(ws, 4, 1, 2, "Cotización N° :", cotizacion.IdCotizacion.ToString(CultureInfo.InvariantCulture), 3, 5, boldVal: true);
        WriteMetaRowMerged(ws, 5, 1, 2, "Fecha :", cotizacion.FechaCotizacion.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture), 3, 5, boldVal: false);
        WriteMetaRowMerged(ws, 6, 1, 2, "Señor(es) Proveedor :", cotizacion.Proveedor, 3, 5, boldVal: true);
        WriteMetaRowMerged(ws, 7, 1, 2, "Dirección :", cotizacion.Direccion, 3, 5, boldVal: false);
        WriteMetaRowMerged(ws, 8, 1, 2, "Contacto / Email :", JoinNonEmpty(" — ", cotizacion.Contacto, cotizacion.CorreoContacto), 3, 5, boldVal: false);
        WriteMetaRowMerged(ws, 9, 1, 2, "Fono / Fax :", cotizacion.FonoFaxContacto, 3, 5, boldVal: false);
        WriteMetaRowMerged(ws, 10, 1, 2, "Observación :", cotizacion.Observacion, 3, 5, boldVal: false);

        ws.Row(11).Height = 8;

        const int headerRow = 12;
        string[] headers = ["N°", "Cód. Proveedor", "Descripción Repuesto", "Cantidad", "Anexo / Plano"];
        WriteTableHeaderRow(ws, headerRow, headers, PetrolDark, height: 24);
        ws.PageSetup.SetRowsToRepeatAtTop(headerRow, headerRow);

        int r = headerRow + 1;
        for (int i = 0; i < cotizacion.Detalles.Count; i++)
        {
            DetalleCotizacion d = cotizacion.Detalles[i];
            ws.Cell(r, 1).Value = d.Posicion;
            ws.Cell(r, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 2).Value = d.CodProveedor;
            ws.Cell(r, 3).Value = d.Descripcion;
            ws.Cell(r, 4).Value = (double)d.Cantidad;
            ws.Cell(r, 4).Style.NumberFormat.Format = QuantityFormat(d.Cantidad);
            ws.Cell(r, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 5).Value = d.NombreAnexo;

            ws.Cell(r, 2).Style.Alignment.WrapText = true;
            ws.Cell(r, 3).Style.Alignment.WrapText = true;
            ws.Cell(r, 5).Style.Alignment.WrapText = true;

            ApplyDetailRowStyle(ws.Range(r, 1, r, 5), isAlt: i % 2 == 1);
            ws.Row(r).Height = CalculateWrappedRowHeight(
                (d.CodProveedor, 20.0),
                (d.Descripcion, 56.0),
                (d.NombreAnexo, 26.0));
            r++;
        }

        if (cotizacion.Detalles.Count == 0)
        {
            ws.Cell(r, 1).Value = "Sin repuestos asociados a esta cotización.";
            IXLRange emptyRng = ws.Range(r, 1, r, 5).Merge();
            emptyRng.Style.Font.Italic = true;
            emptyRng.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ApplyDetailRowStyle(emptyRng, isAlt: false);
            ws.Row(r).Height = 22;
        }

        wb.SaveAs(filePath);
        return filePath;
    }

    public string ExportRecepcionPedidoExcel(string filePath, PedidoImportacion pedido)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        EnsureDirectory(filePath);

        using XLWorkbook wb = new();
        IXLWorksheet ws = wb.Worksheets.Add("Recepción Bodega");
        ConfigurePageSetup(ws, XLPageOrientation.Landscape, fitWidth: 1, fitHeight: 0);
        ConfigureColWidths(ws, [5.5, 14.0, 16.0, 44.0, 18.0, 11.5, 11.5, 11.5, 14.0, 13.0]);

        string sapInfo = string.IsNullOrWhiteSpace(pedido.NumeroPedidoSap) ? "Sin asignar" : pedido.NumeroPedidoSap;
        WriteCorporateBanner(
            ws,
            totalCols: 10,
            $"CONTROL DE RECEPCIÓN EN BODEGA — {pedido.IdPedido}",
            $"Planta: {pedido.Planta} · Proveedor: {pedido.AsuntoProveedor} · SAP PO: {sapInfo} · Fecha: {pedido.FechaPedido:dd-MM-yyyy}",
            wordmarkEndCol: 2);

        const int headerRow = 4;
        string[] headers = ["N°", "Cód. SAP", "Cód. Prov.", "Denominación", "Destino", "Solicitado", "Recibido", "Pendiente", "Estado", "Fecha Rec."];
        WriteTableHeaderRow(ws, headerRow, headers, TealAccent, height: 24);
        ws.PageSetup.SetRowsToRepeatAtTop(headerRow, headerRow);

        int r = headerRow + 1;
        for (int i = 0; i < pedido.Detalles.Count; i++)
        {
            DetallePedido d = pedido.Detalles[i];
            ws.Cell(r, 1).Value = d.Posicion;
            ws.Cell(r, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 2).Value = d.CodSap;
            ws.Cell(r, 3).Value = d.CodProveedor;
            ws.Cell(r, 4).Value = d.Descripcion;
            ws.Cell(r, 5).Value = d.Destino;
            ws.Cell(r, 6).Value = (double)d.Cantidad;
            ws.Cell(r, 7).Value = (double)d.CantidadRecibida;
            ws.Cell(r, 8).Value = (double)d.CantidadPendiente;
            ws.Cell(r, 9).Value = d.EstadoRecepcion.ToString();
            ws.Cell(r, 10).Value = d.FechaRecepcion?.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture) ?? "—";

            ws.Cell(r, 3).Style.Alignment.WrapText = true;
            ws.Cell(r, 4).Style.Alignment.WrapText = true;
            ws.Cell(r, 5).Style.Alignment.WrapText = true;
            ws.Cell(r, 6).Style.NumberFormat.Format = QuantityFormat(d.Cantidad);
            ws.Cell(r, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 7).Style.NumberFormat.Format = QuantityFormat(d.CantidadRecibida);
            ws.Cell(r, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 8).Style.NumberFormat.Format = QuantityFormat(d.CantidadPendiente);
            ws.Cell(r, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            ApplyDetailRowStyle(ws.Range(r, 1, r, 10), isAlt: i % 2 == 1);
            ws.Row(r).Height = CalculateWrappedRowHeight(
                (d.CodProveedor, 16.0),
                (d.Descripcion, 44.0),
                (d.Destino, 18.0));
            r++;
        }

        if (pedido.Detalles.Count == 0)
        {
            ws.Cell(r, 1).Value = "No hay líneas de recepción registradas para esta solicitud.";
            IXLRange emptyRng = ws.Range(r, 1, r, 10).Merge();
            emptyRng.Style.Font.Italic = true;
            emptyRng.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ApplyDetailRowStyle(emptyRng, isAlt: false);
            ws.Row(r).Height = 22;
        }

        wb.SaveAs(filePath);
        return filePath;
    }

    public string ExportAuditoriaExcel(string filePath, IReadOnlyList<AuditEntry> entradas)
    {
        ArgumentNullException.ThrowIfNull(entradas);
        EnsureDirectory(filePath);

        using XLWorkbook wb = new();
        IXLWorksheet ws = wb.Worksheets.Add("Auditoría");
        ConfigurePageSetup(ws, XLPageOrientation.Landscape, fitWidth: 1, fitHeight: 0);
        ConfigureColWidths(ws, [7.5, 29.0, 15.0, 19.0, 15.0, 15.0, 50.0]);
        WriteCorporateBanner(
            ws,
            totalCols: 7,
            "BITÁCORA DE AUDITORÍA — SOLICITUD DE IMPORTACIONES",
            $"Cambiaso Hnos. S.A.C. · Registros exportados: {entradas.Count}",
            wordmarkEndCol: 2);

        const int headerRow = 4;
        string[] headers = ["ID", "Fecha UTC", "Usuario", "Acción", "Entidad", "Clave Reg.", "Detalle"];
        WriteTableHeaderRow(ws, headerRow, headers, TealAccent, height: 24);
        ws.PageSetup.SetRowsToRepeatAtTop(headerRow, headerRow);

        int r = headerRow + 1;
        for (int i = 0; i < entradas.Count; i++)
        {
            AuditEntry e = entradas[i];
            ws.Cell(r, 1).Value = e.Id;
            ws.Cell(r, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 2).Value = e.TimestampUtc;
            ws.Cell(r, 3).Value = e.Usuario;
            ws.Cell(r, 4).Value = e.Accion;
            ws.Cell(r, 5).Value = e.Entidad;
            ws.Cell(r, 6).Value = e.RegistroId;
            ws.Cell(r, 7).Value = e.Detalle;

            ws.Cell(r, 2).Style.Alignment.WrapText = true;
            ws.Cell(r, 6).Style.Alignment.WrapText = true;
            ws.Cell(r, 7).Style.Alignment.WrapText = true;

            ApplyDetailRowStyle(ws.Range(r, 1, r, 7), isAlt: i % 2 == 1);
            ws.Row(r).Height = CalculateWrappedRowHeight(
                (e.TimestampUtc, 29.0),
                (e.RegistroId, 15.0),
                (e.Detalle, 50.0));
            r++;
        }

        if (entradas.Count == 0)
        {
            ws.Cell(r, 1).Value = "No existen registros de auditoría para exportar.";
            IXLRange emptyRng = ws.Range(r, 1, r, 7).Merge();
            emptyRng.Style.Font.Italic = true;
            emptyRng.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ApplyDetailRowStyle(emptyRng, isAlt: false);
            ws.Row(r).Height = 22;
        }

        wb.SaveAs(filePath);
        return filePath;
    }

    public string ExportInformePedidosExcel(string filePath, IReadOnlyList<PedidoImportacion> pedidos, string tituloFiltro)
    {
        ArgumentNullException.ThrowIfNull(pedidos);
        EnsureDirectory(filePath);

        using XLWorkbook wb = new();
        IXLWorksheet ws = wb.Worksheets.Add("Informe Solicitudes PE-TE");
        ConfigurePageSetup(ws, XLPageOrientation.Landscape, fitWidth: 1, fitHeight: 0);
        ConfigureColWidths(ws, [13.5, 7.5, 11.5, 29.0, 26.0, 14.0, 8.5, 14.5, 16.5, 12.0, 8.5]);

        string sub = string.IsNullOrWhiteSpace(tituloFiltro) ? $"Todas las solicitudes ({pedidos.Count} registros)" : $"{tituloFiltro} ({pedidos.Count} solicitudes)";
        WriteCorporateBanner(ws, totalCols: 11, "INFORME CONSOLIDADO DE SOLICITUDES PE / TE", sub, wordmarkEndCol: 2);

        const int headerRow = 4;
        string[] headers = ["N° Solicitud", "Planta", "Fecha", "Proveedor / Asunto", "Trámite", "N° SAP PO", "Moneda", "Total Origen", "Total Pesos (CLP)", "Estado", "Ítems"];
        WriteTableHeaderRow(ws, headerRow, headers, PetrolDark, height: 25);
        ws.PageSetup.SetRowsToRepeatAtTop(headerRow, headerRow);

        int r = headerRow + 1;
        decimal sumClp = 0m;
        for (int i = 0; i < pedidos.Count; i++)
        {
            PedidoImportacion p = pedidos[i];
            string tramiteTxt = DomainNormalizer.ToDisplayText(p.Tramite);
            ws.Cell(r, 1).Value = p.IdPedido;
            ws.Cell(r, 2).Value = p.Planta.ToString();
            ws.Cell(r, 3).Value = p.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
            ws.Cell(r, 4).Value = p.AsuntoProveedor;
            ws.Cell(r, 5).Value = tramiteTxt;
            ws.Cell(r, 6).Value = p.NumeroPedidoSap;
            ws.Cell(r, 7).Value = p.MonedaPrincipal.ToString();
            ws.Cell(r, 8).Value = (double)p.Total;
            ws.Cell(r, 9).Value = (double)p.TotalPesos;
            ws.Cell(r, 10).Value = p.EstadoPedido.ToString();
            ws.Cell(r, 11).Value = p.CantidadLineas;

            ws.Cell(r, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            ws.Cell(r, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 4).Style.Alignment.WrapText = true;
            ws.Cell(r, 5).Style.Alignment.WrapText = true;
            ws.Cell(r, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 8).Style.NumberFormat.Format = "#,##0.000";
            ws.Cell(r, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 9).Style.NumberFormat.Format = "$ #,##0.000";
            ws.Cell(r, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 11).Style.NumberFormat.Format = "#,##0";
            ws.Cell(r, 11).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            ApplyDetailRowStyle(ws.Range(r, 1, r, 11), isAlt: i % 2 == 1);
            ws.Row(r).Height = CalculateWrappedRowHeight((p.AsuntoProveedor, 29.0), (tramiteTxt, 26.0));

            if (p.EstadoPedido != EstadoPedido.Anulado)
            {
                sumClp += p.TotalPesos;
            }

            r++;
        }

        if (pedidos.Count > 0)
        {
            r++;
            ws.Cell(r, 6).Value = "TOTAL MONTO ACTIVO CLP :";
            IXLRange totLbl = ws.Range(r, 6, r, 8).Merge();
            totLbl.Style.Font.Bold = true;
            totLbl.Style.Font.FontColor = XLColor.White;
            totLbl.Style.Fill.BackgroundColor = PetrolDark;
            totLbl.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            totLbl.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            ws.Cell(r, 9).Value = (double)sumClp;
            ws.Cell(r, 9).Style.Font.Bold = true;
            ws.Cell(r, 9).Style.Font.FontColor = BannerNavy;
            ws.Cell(r, 9).Style.NumberFormat.Format = "$ #,##0.000";
            ws.Cell(r, 9).Style.Fill.BackgroundColor = GoldSoftFill;
            ws.Cell(r, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 9).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            IXLRange totRng = ws.Range(r, 6, r, 9);
            totRng.Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
            totRng.Style.Border.OutsideBorderColor = GoldAccent;
            ws.Row(r).Height = 24;
        }
        else
        {
            ws.Cell(r, 1).Value = "No existen solicitudes para los filtros indicados.";
            IXLRange emptyRng = ws.Range(r, 1, r, 11).Merge();
            emptyRng.Style.Font.Italic = true;
            emptyRng.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ApplyDetailRowStyle(emptyRng, isAlt: false);
            ws.Row(r).Height = 22;
        }

        wb.SaveAs(filePath);
        return filePath;
    }

    public string ExportInformeProformasExcel(string filePath, IReadOnlyList<ProformaAnalisisItem> proformas, string tituloFiltro)
    {
        ArgumentNullException.ThrowIfNull(proformas);
        EnsureDirectory(filePath);
        using XLWorkbook wb = new();
        IXLWorksheet ws = wb.Worksheets.Add("Analisis_Proformas");
        ConfigurePageSetup(ws, XLPageOrientation.Landscape, fitWidth: 1, fitHeight: 0);

        double[] widths = [16, 14, 7.5, 11.5, 10.5, 28, 12.5, 7.5, 7.5, 14, 17, 26];
        for (int i = 0; i < widths.Length; i++)
        {
            ws.Column(i + 1).Width = widths[i];
        }

        string sub = string.IsNullOrWhiteSpace(tituloFiltro)
            ? $"Todas las proformas ({proformas.Count} registros)"
            : $"{tituloFiltro} ({proformas.Count} registros)";
        WriteCorporateBanner(ws, 12, "INFORME Y ANÁLISIS DE PROFORMAS", sub, wordmarkEndCol: 2);

        WriteTableHeaderRow(
            ws,
            4,
            ["N° Proforma", "N° Solicitud", "Pl.", "Fecha", "Estado", "Proveedor / Asunto", "Pedido SAP", "Líneas", "Mon.", "Monto Orig.", "Monto CLP", "Archivo Adjunto"],
            PetrolDark,
            23);
        ws.SheetView.FreezeRows(4);
        ws.PageSetup.SetRowsToRepeatAtTop(1, 4);

        int r = 5;
        decimal sumClp = 0m;
        for (int i = 0; i < proformas.Count; i++)
        {
            ProformaAnalisisItem item = proformas[i];
            ws.Cell(r, 1).Value = item.Proforma;
            ws.Cell(r, 2).Value = item.IdPedido;
            ws.Cell(r, 3).Value = item.Planta.ToString();
            ws.Cell(r, 4).Value = item.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
            ws.Cell(r, 5).Value = item.EstadoPedido.ToString();
            ws.Cell(r, 6).Value = item.AsuntoProveedor;
            ws.Cell(r, 7).Value = item.NumeroPedidoSap;
            ws.Cell(r, 8).Value = item.LineasAsociadas;
            ws.Cell(r, 9).Value = item.MonedaPrincipal.ToString();
            ws.Cell(r, 10).Value = (double)item.MontoProforma;
            ws.Cell(r, 11).Value = (double)item.MontoClpEstimado;
            ws.Cell(r, 12).Value = string.IsNullOrWhiteSpace(item.PathProforma) ? "Sin archivo" : item.PathProforma;

            ws.Cell(r, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            ws.Cell(r, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 5).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 6).Style.Alignment.WrapText = true;
            ws.Cell(r, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 8).Style.NumberFormat.Format = "#,##0";
            ws.Cell(r, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 10).Style.NumberFormat.Format = "#,##0.000";
            ws.Cell(r, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 11).Style.NumberFormat.Format = "$ #,##0.000";
            ws.Cell(r, 11).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 12).Style.Alignment.WrapText = true;

            ApplyDetailRowStyle(ws.Range(r, 1, r, 12), isAlt: i % 2 == 1);
            ws.Row(r).Height = CalculateWrappedRowHeight((item.AsuntoProveedor, 28.0), (item.PathProforma, 26.0));

            if (item.EstadoPedido != EstadoPedido.Anulado)
            {
                sumClp += item.MontoClpEstimado;
            }

            r++;
        }

        if (proformas.Count > 0)
        {
            r++;
            ws.Cell(r, 7).Value = "TOTAL PROFORMADO ACTIVO CLP :";
            IXLRange totLbl = ws.Range(r, 7, r, 10).Merge();
            totLbl.Style.Font.Bold = true;
            totLbl.Style.Font.FontColor = XLColor.White;
            totLbl.Style.Fill.BackgroundColor = PetrolDark;
            totLbl.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            totLbl.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            ws.Cell(r, 11).Value = (double)sumClp;
            ws.Cell(r, 11).Style.Font.Bold = true;
            ws.Cell(r, 11).Style.Font.FontColor = BannerNavy;
            ws.Cell(r, 11).Style.NumberFormat.Format = "$ #,##0.000";
            ws.Cell(r, 11).Style.Fill.BackgroundColor = GoldSoftFill;
            ws.Cell(r, 11).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(r, 11).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            IXLRange totRng = ws.Range(r, 7, r, 11);
            totRng.Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
            totRng.Style.Border.OutsideBorderColor = GoldAccent;
            ws.Row(r).Height = 24;
        }
        else
        {
            ws.Cell(r, 1).Value = "No existen proformas para los filtros indicados.";
            IXLRange emptyRng = ws.Range(r, 1, r, 12).Merge();
            emptyRng.Style.Font.Italic = true;
            emptyRng.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ApplyDetailRowStyle(emptyRng, isAlt: false);
            ws.Row(r).Height = 22;
        }

        wb.SaveAs(filePath);
        return filePath;
    }

    private static void ConfigurePageSetup(IXLWorksheet ws, XLPageOrientation orientation, int fitWidth, int fitHeight)
    {
        ws.Style.Font.FontName = "Segoe UI";
        ws.Style.Font.FontSize = 9.5;
        ws.PageSetup.PageOrientation = orientation;
        ws.PageSetup.PaperSize = XLPaperSize.LetterPaper;
        ws.PageSetup.FitToPages(fitWidth, fitHeight);
        ws.PageSetup.Margins.Top = 0.40;
        ws.PageSetup.Margins.Bottom = 0.48;
        ws.PageSetup.Margins.Left = 0.35;
        ws.PageSetup.Margins.Right = 0.35;
        ws.PageSetup.Margins.Header = 0.20;
        ws.PageSetup.Margins.Footer = 0.22;
        ws.PageSetup.Footer.Left.AddText("Cambiaso Hnos. S.A.C. — Solicitud de Importaciones");
        ws.PageSetup.Footer.Right.AddText($"Generado {DateTime.Now.ToString("dd-MM-yyyy HH:mm", EsCl)} · Página &P de &N");
    }

    private static void WriteCorporateBanner(IXLWorksheet ws, int totalCols, string title, string subtitle, int wordmarkEndCol)
    {
        int titleStartCol = Math.Min(totalCols, wordmarkEndCol + 1);
        IXLRange bannerFull = ws.Range(1, 1, 2, totalCols);
        bannerFull.Style.Fill.BackgroundColor = BannerNavy;

        ws.Range(1, 1, 2, wordmarkEndCol).Merge();

        ws.Cell(1, titleStartCol).Value = title;
        IXLRange titleRange = ws.Range(1, titleStartCol, 1, totalCols).Merge();
        titleRange.Style.Font.Bold = true;
        titleRange.Style.Font.FontSize = 14;
        titleRange.Style.Font.FontColor = XLColor.White;
        titleRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        titleRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Bottom;

        ws.Cell(2, titleStartCol).Value = subtitle;
        IXLRange subRange = ws.Range(2, titleStartCol, 2, totalCols).Merge();
        subRange.Style.Font.FontSize = 9.5;
        subRange.Style.Font.FontColor = BannerSubBlue;
        subRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        subRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;

        // Borde dorado únicamente en el borde inferior de la fila 2 (sin línea intermedia entre fila 1 y 2)
        IXLRange bottomEdge = ws.Range(2, 1, 2, totalCols);
        bottomEdge.Style.Border.BottomBorder = XLBorderStyleValues.Medium;
        bottomEdge.Style.Border.BottomBorderColor = GoldAccent;

        ws.Row(1).Height = 27;
        ws.Row(2).Height = 25;
        ws.Row(3).Height = 7;

        EmbedCorporateWordmark(ws, row: 1, col: 1);
    }

    private static void WriteTableHeaderRow(IXLWorksheet ws, int row, string[] headers, XLColor bg, double height)
    {
        ws.Row(row).Height = height;
        for (int c = 0; c < headers.Length; c++)
        {
            IXLCell hc = ws.Cell(row, c + 1);
            hc.Value = headers[c];
            hc.Style.Font.Bold = true;
            hc.Style.Font.FontSize = 9.5;
            hc.Style.Font.FontColor = XLColor.White;
            hc.Style.Fill.BackgroundColor = bg;
            hc.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            hc.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            hc.Style.Alignment.WrapText = true;
            hc.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            hc.Style.Border.OutsideBorderColor = BannerNavy;
        }
    }

    private static void ApplyDetailRowStyle(IXLRange rowRange, bool isAlt)
    {
        rowRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        rowRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        rowRange.Style.Border.OutsideBorderColor = GridBorder;
        rowRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        rowRange.Style.Border.InsideBorderColor = GridBorder;
        if (isAlt)
        {
            rowRange.Style.Fill.BackgroundColor = ZebraFill;
        }
    }

    private static void WriteFinancialSummaryRow(
        IXLWorksheet ws,
        int row,
        string label,
        string? formulaOrValue,
        bool isFormula,
        string numFormat,
        string unitLabel,
        bool bold,
        bool highlight,
        decimal? numericValue = null)
    {
        ws.Row(row).Height = highlight ? 23 : 20;

        ws.Cell(row, 6).Value = label;
        IXLRange lblRange = ws.Range(row, 6, row, 8).Merge();
        lblRange.Style.Font.Bold = bold;
        lblRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        lblRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        lblRange.Style.Alignment.WrapText = true;

        IXLCell valCell = ws.Cell(row, 9);
        if (isFormula && !string.IsNullOrEmpty(formulaOrValue))
        {
            valCell.FormulaA1 = formulaOrValue;
        }
        else if (numericValue.HasValue)
        {
            valCell.Value = (double)numericValue.Value;
        }

        valCell.Style.Font.Bold = bold;
        if (numericValue is < 0m)
        {
            valCell.Style.Font.FontColor = NegativeRed;
        }
        valCell.Style.NumberFormat.Format = numFormat;
        valCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        valCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        IXLCell unitCell = ws.Cell(row, 10);
        unitCell.Value = unitLabel;
        unitCell.Style.Font.Bold = bold;
        unitCell.Style.Font.FontSize = 8.5;
        unitCell.Style.Font.FontColor = PetrolDark;
        unitCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        unitCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        IXLRange rowBox = ws.Range(row, 6, row, 10);
        rowBox.Style.Border.OutsideBorder = highlight ? XLBorderStyleValues.Medium : XLBorderStyleValues.Thin;
        rowBox.Style.Border.OutsideBorderColor = highlight ? GoldAccent : GridBorder;
        rowBox.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        rowBox.Style.Border.InsideBorderColor = GridBorder;
        if (highlight)
        {
            rowBox.Style.Fill.BackgroundColor = GoldSoftFill;
        }
        else if (bold)
        {
            rowBox.Style.Fill.BackgroundColor = MetaBg;
        }
    }

    private static void WriteMetaRow(IXLWorksheet ws, int row, string label, string value, bool boldVal, int valueEndCol)
    {
        ws.Cell(row, 2).Value = label;
        ws.Cell(row, 2).Style.Font.Bold = true;
        ws.Cell(row, 2).Style.Font.FontColor = PetrolDark;
        ws.Cell(row, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        ws.Cell(row, 2).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        ws.Cell(row, 3).Value = value;
        IXLRange rng = ws.Range(row, 3, row, valueEndCol).Merge();
        rng.Style.Font.Bold = boldVal;
        rng.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        rng.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        rng.Style.Alignment.WrapText = true;
        ws.Row(row).Height = CalculateWrappedRowHeight(17.5, (value, 65.0));
    }

    private static void WriteMetaRowMerged(IXLWorksheet ws, int row, int lblStart, int lblEnd, string label, string value, int valStart, int valEnd, bool boldVal)
    {
        ws.Cell(row, lblStart).Value = label;
        IXLRange lblRng = ws.Range(row, lblStart, row, lblEnd).Merge();
        lblRng.Style.Font.Bold = true;
        lblRng.Style.Font.FontColor = PetrolDark;
        lblRng.Style.Fill.BackgroundColor = MetaBg;
        lblRng.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        lblRng.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        lblRng.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        lblRng.Style.Border.OutsideBorderColor = GridBorder;

        ws.Cell(row, valStart).Value = value;
        IXLRange valRng = ws.Range(row, valStart, row, valEnd).Merge();
        valRng.Style.Font.Bold = boldVal;
        valRng.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        valRng.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        valRng.Style.Alignment.WrapText = true;
        valRng.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        valRng.Style.Border.OutsideBorderColor = GridBorder;

        ws.Row(row).Height = CalculateWrappedRowHeight(20.0, (value, 86.0));
    }

    private static void ConfigureColWidths(IXLWorksheet ws, double[] widths)
    {
        for (int i = 0; i < widths.Length; i++)
        {
            ws.Column(i + 1).Width = widths[i];
        }
    }

    private static void EmbedCorporateWordmark(IXLWorksheet ws, int row, int col)
    {
        if (CachedWordmarkBytes is null) return;
        using MemoryStream ms = new(CachedWordmarkBytes);
        IXLPicture pic = ws.AddPicture(ms);
        // cambiaso_wordmark.png es 512x269 (~1.903:1); 114x60 px cabe holgado en el banner de 52pt (~69px)
        pic.MoveTo(ws.Cell(row, col), 8, 4).WithSize(114, 60);
    }

    private static string QuantityFormat(decimal value) => value == decimal.Truncate(value) ? "#,##0" : "#,##0.###";

    private static string RateFormat(decimal value)
    {
        decimal scaled3 = value * 1000m;
        return scaled3 == decimal.Truncate(scaled3) ? "#,##0.000" : "#,##0.0000";
    }

    private static string FormatRateText(decimal value)
    {
        decimal scaled3 = value * 1000m;
        return scaled3 == decimal.Truncate(scaled3) ? value.ToString("N3", EsCl) : value.ToString("N4", EsCl);
    }

    private static string JoinNonEmpty(string separator, params string?[] parts)
        => string.Join(separator, parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));

    private static double CalculateWrappedRowHeight(params (string Text, double ColWidth)[] cells)
        => CalculateWrappedRowHeight(20.0, cells);

    private static double CalculateWrappedRowHeight(double minHeight, params (string Text, double ColWidth)[] cells)
    {
        int maxLines = 1;
        foreach ((string text, double colWidth) in cells)
        {
            if (string.IsNullOrWhiteSpace(text)) continue;
            double usableChars = Math.Max(8.0, colWidth - 2.4);
            int lines = 0;
            foreach (string paragraph in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
            {
                lines += Math.Max(1, (int)Math.Ceiling(paragraph.Length / usableChars));
            }

            maxLines = Math.Max(maxLines, lines);
        }

        return Math.Clamp(15.0 + ((maxLines - 1) * 13.5) + 4.5, minHeight, 150.0);
    }

    private static bool IsImageFile(string path)
    {
        string ext = Path.GetExtension(path);
        return ext.Equals(".png", StringComparison.OrdinalIgnoreCase)
               || ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
               || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
               || ext.Equals(".bmp", StringComparison.OrdinalIgnoreCase);
    }

    private static void EnsureDirectory(string filePath)
    {
        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }
}
