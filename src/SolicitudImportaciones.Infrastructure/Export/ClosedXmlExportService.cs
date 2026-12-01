using System.Globalization;
using System.Reflection;
using ClosedXML.Excel;
using ClosedXML.Excel.Drawings;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;

namespace SolicitudImportaciones.Infrastructure.Export;

/// <summary>
/// Generador nativo de libros Excel (.xlsx) con ClosedXML reproduciendo los formatos oficiales
/// de Planta PE, Planta TE, Cotización, Pendientes, Recepciones y Auditoría.
/// </summary>
public sealed partial class ClosedXmlExportService : SolicitudImportaciones.Application.Interfaces.IExportService
{
    private static readonly XLColor PetrolDark = XLColor.FromHtml("#0B3C5D");
    private static readonly XLColor TealAccent = XLColor.FromHtml("#0891B2");
    private static readonly XLColor GoldAccent = XLColor.FromHtml("#C9A46E");
    private static readonly XLColor HeaderOrange = XLColor.FromHtml("#F97316");
    private static readonly XLColor HeaderYellow = XLColor.FromHtml("#FEF08A");
    private static readonly XLColor ZebraFill = XLColor.FromHtml("#F8FAFC");
    private static readonly byte[]? CachedWordmarkBytes = LoadEmbeddedWordmarkBytes();

    private static byte[]? LoadEmbeddedWordmarkBytes()
    {
        Assembly asm = typeof(ClosedXmlExportService).Assembly;
        using Stream? s = asm.GetManifestResourceStream("SolicitudImportaciones.Infrastructure.Assets.cambiaso_wordmark.png");
        if (s is null) return null;
        using MemoryStream ms = new();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    public string ExportSolicitudImportacionExcel(string filePath, PedidoImportacion pedido, PlantaConfiguracion plantaConfig)
    {
        EnsureDirectory(filePath);
        using XLWorkbook wb = new();
        string sheetName = pedido.Planta == PlantaCodigo.PE ? "Solicitud Planta Pe" : "Solicitud Planta Te";
        IXLWorksheet ws = wb.Worksheets.Add(sheetName);
        ws.PageSetup.PageOrientation = XLPageOrientation.Portrait;
        ws.PageSetup.PaperSize = XLPaperSize.LetterPaper;
        ws.PageSetup.FitToPages(1, 0);

        ConfigureColWidths(ws, [4.5, 15.5, 20.5, 16.0, 14.5, 48.0, 13.0, 16.5, 17.5, 11.5]);
        EmbedCorporateWordmark(ws, 1, 1, 0.42);

        ws.Cell(2, 1).Value = "SOLICITUD DE IMPORTACIÓN";
        IXLRange titleRange = ws.Range(2, 1, 2, 10).Merge();
        titleRange.Style.Font.Bold = true;
        titleRange.Style.Font.FontSize = 20;
        titleRange.Style.Font.FontColor = PetrolDark;
        titleRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        titleRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Row(2).Height = 52;

        CultureInfo esCl = CultureInfo.GetCultureInfo("es-CL");
        WriteMetaRow(ws, 4, "N° :", pedido.IdPedido, boldVal: true);
        WriteMetaRow(ws, 5, "DE :", $"{plantaConfig.GerentePlanta} ({plantaConfig.CargoGerente})\n{plantaConfig.SubGerenteMantencion} ({plantaConfig.CargoSubGerente})");
        ws.Row(5).Height = 32;
        ws.Cell(5, 3).Style.Alignment.WrapText = true;
        WriteMetaRow(ws, 6, "ENVIADO :", pedido.FechaPedido.ToDateTime(TimeOnly.MinValue).ToString("dddd, dd 'de' MMMM 'de' yyyy", esCl));
        WriteMetaRow(ws, 7, "PARA :", plantaConfig.DestinatarioPara);
        WriteMetaRow(ws, 8, "CC :", plantaConfig.DestinatarioCc);
        WriteMetaRow(ws, 9, "ASUNTO :", $"Solicitud de importación repuestos {pedido.AsuntoProveedor}");
        WriteMetaRow(ws, 10, "TRÁMITE :", $"Para {DomainNormalizer.ToDisplayText(pedido.Tramite)}");

        if (!string.IsNullOrWhiteSpace(pedido.NumeroPedidoSap))
        {
            ws.Cell(4, 8).Value = "PEDIDO SAP :";
            ws.Cell(4, 8).Style.Font.Bold = true;
            ws.Cell(4, 9).Value = pedido.NumeroPedidoSap;
            ws.Cell(4, 9).Style.Font.Bold = true;
        }

        ws.Cell(12, 1).Value = "Detalle Solicitud";
        IXLRange secRange = ws.Range(12, 1, 12, 10).Merge();
        secRange.Style.Font.Bold = true;
        secRange.Style.Font.FontSize = 14;
        secRange.Style.Font.FontColor = XLColor.White;
        secRange.Style.Fill.BackgroundColor = PetrolDark;
        secRange.Style.Border.BottomBorder = XLBorderStyleValues.Thick;
        secRange.Style.Border.BottomBorderColor = GoldAccent;

        string[] headers = ["N°", "Cod. SAP", "Cod. Proveedor", "Destino", "Proforma", "Denominación", "Cantidad", "Valor", "Total", "Moneda"];
        ws.Row(13).Height = 32;
        for (int c = 0; c < headers.Length; c++)
        {
            IXLCell hc = ws.Cell(13, c + 1);
            hc.Value = headers[c];
            hc.Style.Font.Bold = true;
            hc.Style.Font.FontColor = PetrolDark;
            hc.Style.Fill.BackgroundColor = HeaderYellow;
            hc.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            hc.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            hc.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        int firstDetailRow = 14;
        int r = firstDetailRow;
        for (int i = 0; i < pedido.Detalles.Count; i++)
        {
            DetallePedido d = pedido.Detalles[i];
            ws.Cell(r, 1).Value = i + 1;
            ws.Cell(r, 2).Value = d.CodSap;
            ws.Cell(r, 3).Value = d.CodProveedor;
            ws.Cell(r, 4).Value = d.Destino;
            ws.Cell(r, 5).Value = d.Proforma;
            ws.Cell(r, 6).Value = d.Descripcion;
            ws.Cell(r, 7).Value = (double)d.Cantidad;
            ws.Cell(r, 8).Value = (double)d.CostoUnitario;
            ws.Cell(r, 9).FormulaA1 = $"=G{r}*H{r}";
            ws.Cell(r, 10).Value = d.Moneda.ToString();

            ws.Cell(r, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 7).Style.NumberFormat.Format = "#,##0.##";
            ws.Cell(r, 8).Style.NumberFormat.Format = "#,##0.0000";
            ws.Cell(r, 9).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(r, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 6).Style.Alignment.WrapText = true;

            IXLRange rowRange = ws.Range(r, 1, r, 10);
            rowRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            rowRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            if (i % 2 == 1)
            {
                rowRange.Style.Fill.BackgroundColor = ZebraFill;
            }

            r++;
        }

        int lastDetailRow = Math.Max(firstDetailRow, r - 1);
        r++;

        // Sub-Total Detalle
        ws.Cell(r, 7).Value = $"Sub-Total {pedido.MonedaPrincipal}";
        ws.Range(r, 7, r, 8).Merge().Style.Font.Bold = true;
        ws.Cell(r, 9).FormulaA1 = pedido.Detalles.Count > 0 ? $"=SUM(I{firstDetailRow}:I{lastDetailRow})" : "0";
        ws.Cell(r, 9).Style.Font.Bold = true;
        ws.Cell(r, 9).Style.NumberFormat.Format = "#,##0.00";
        ws.Cell(r, 9).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        int subDetRow = r;
        r++;

        // 4 Costos Adicionales
        (string Desc, decimal Val)[] extras =
        [
            (pedido.DescCostoA1, pedido.ValorCostoA1),
            (pedido.DescCostoA2, pedido.ValorCostoA2),
            (pedido.DescCostoA3, pedido.ValorCostoA3),
            (pedido.DescCostoA4, pedido.ValorCostoA4)
        ];
        int firstExtraRow = r;
        foreach ((string desc, decimal val) in extras)
        {
            ws.Cell(r, 7).Value = desc;
            ws.Range(r, 7, r, 8).Merge();
            ws.Cell(r, 9).Value = (double)val;
            ws.Cell(r, 9).Style.NumberFormat.Format = "#,##0.00";
            ws.Range(r, 7, r, 9).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            r++;
        }

        int lastExtraRow = r - 1;

        // Sub-Total con adicionales
        ws.Cell(r, 7).Value = "Sub-Total :";
        ws.Range(r, 7, r, 8).Merge().Style.Font.Bold = true;
        ws.Cell(r, 9).FormulaA1 = $"=I{subDetRow}+SUM(I{firstExtraRow}:I{lastExtraRow})";
        ws.Cell(r, 9).Style.Font.Bold = true;
        ws.Cell(r, 9).Style.NumberFormat.Format = "#,##0.00";
        ws.Cell(r, 9).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        r++;

        // Conversiones de moneda observada
        if (pedido.TasaDkkLibraUsd > 0m)
        {
            ws.Cell(r, 7).Value = "(LIBRA o DKK) a DÓLAR :";
            ws.Cell(r, 8).Value = (double)pedido.TasaDkkLibraUsd;
            ws.Cell(r, 8).Style.NumberFormat.Format = "#,##0.0000";
            r++;
        }

        if (pedido.TasaUsdEuro > 0m)
        {
            ws.Cell(r, 7).Value = "(DÓLAR) a EURO :";
            ws.Cell(r, 8).Value = (double)pedido.TasaUsdEuro;
            ws.Cell(r, 8).Style.NumberFormat.Format = "#,##0.0000";
            r++;
        }

        if (pedido.TasaClp > 0m)
        {
            ws.Cell(r, 7).Value = "(DÓLAR o EURO) a PESO :";
            ws.Cell(r, 8).Value = (double)pedido.TasaClp;
            ws.Cell(r, 8).Style.NumberFormat.Format = "#,##0.00";
            r++;
        }

        ws.Cell(r, 8).Value = "TOTAL EN PESOS :";
        ws.Cell(r, 8).Style.Font.Bold = true;
        ws.Cell(r, 8).Style.Fill.BackgroundColor = PetrolDark;
        ws.Cell(r, 8).Style.Font.FontColor = XLColor.White;
        ws.Cell(r, 9).Value = (double)pedido.TotalPesos;
        ws.Cell(r, 9).Style.Font.Bold = true;
        ws.Cell(r, 9).Style.NumberFormat.Format = "$ #,##0";
        ws.Cell(r, 9).Style.Fill.BackgroundColor = GoldAccent;
        ws.Cell(r, 9).Style.Border.OutsideBorder = XLBorderStyleValues.Medium;

        // Firmas
        int signRow = r + 5;
        ws.Range(signRow, 2, signRow, 4).Style.Border.TopBorder = XLBorderStyleValues.Thin;
        ws.Range(signRow, 7, signRow, 9).Style.Border.TopBorder = XLBorderStyleValues.Thin;
        ws.Cell(signRow, 2).Value = $"{plantaConfig.CargoGerente}\n{plantaConfig.GerentePlanta}";
        ws.Range(signRow, 2, signRow + 1, 4).Merge().Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Cell(signRow, 7).Value = $"{plantaConfig.CargoSubGerente}\n{plantaConfig.SubGerenteMantencion}";
        ws.Range(signRow, 7, signRow + 1, 9).Merge().Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        // Hoja anexa de Proformas / Documentos adjuntos
        List<(string Proforma, string Ruta)> proformas = [.. pedido.Detalles
            .Where(d => !string.IsNullOrWhiteSpace(d.Proforma) || !string.IsNullOrWhiteSpace(d.PathProforma))
            .Select(d => (d.Proforma, d.PathProforma))
            .Distinct()];
        if (proformas.Count > 0)
        {
            IXLWorksheet wsProf = wb.Worksheets.Add("Proformas y Anexos");
            wsProf.Cell(1, 1).Value = $"PROFORMAS ASOCIADAS — {pedido.IdPedido}";
            wsProf.Range(1, 1, 1, 3).Merge().Style.Font.Bold = true;
            wsProf.Cell(3, 1).Value = "Proforma";
            wsProf.Cell(3, 2).Value = "Archivo / Ruta";
            wsProf.Cell(3, 3).Value = "Estado";
            wsProf.Range(3, 1, 3, 3).Style.Fill.BackgroundColor = PetrolDark;
            wsProf.Range(3, 1, 3, 3).Style.Font.FontColor = XLColor.White;
            int pr = 4;
            foreach ((string prof, string path) in proformas)
            {
                wsProf.Cell(pr, 1).Value = prof;
                wsProf.Cell(pr, 2).Value = path;
                wsProf.Cell(pr, 3).Value = !string.IsNullOrWhiteSpace(path) && File.Exists(path) ? "Disponible" : "Referencia";
                if (!string.IsNullOrWhiteSpace(path) && IsImageFile(path) && File.Exists(path))
                {
                    try
                    {
                        IXLWorksheet imgWs = wb.Worksheets.Add(SanitizeSheetName($"PROFORMA {prof}"));
                        imgWs.AddPicture(path).MoveTo(imgWs.Cell(1, 1));
                    }
                    catch
                    {
                        // Si la imagen está corrupta se mantiene referencia textual
                    }
                }

                pr++;
            }

            wsProf.Columns().AdjustToContents(1, 35, 10.0, 58.0);
        }

        wb.SaveAs(filePath);
        return filePath;
    }

    public string ExportCotizacionExcel(string filePath, Cotizacion cotizacion)
    {
        EnsureDirectory(filePath);
        using XLWorkbook wb = new();
        IXLWorksheet ws = wb.Worksheets.Add("Cotización");
        ws.PageSetup.PageOrientation = XLPageOrientation.Portrait;
        ConfigureColWidths(ws, [5.0, 18.0, 62.0, 14.0, 24.0]);
        EmbedCorporateWordmark(ws, 1, 1, 0.36);

        ws.Cell(1, 2).Value = "COTIZACIÓN REPUESTO";
        IXLRange title = ws.Range(1, 2, 1, 5).Merge();
        title.Style.Font.Bold = true;
        title.Style.Font.FontSize = 20;
        title.Style.Font.FontColor = PetrolDark;
        title.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        title.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Row(1).Height = 56;

        WriteMetaRow(ws, 3, "Cotización :", $"N° {cotizacion.IdCotizacion}", boldVal: true);
        WriteMetaRow(ws, 4, "Fecha :", cotizacion.FechaCotizacion.ToString("dddd, dd 'de' MMMM 'de' yyyy", CultureInfo.GetCultureInfo("es-CL")));
        WriteMetaRow(ws, 5, "Proveedor :", cotizacion.Proveedor, boldVal: true);
        WriteMetaRow(ws, 6, "Dirección :", cotizacion.Direccion);
        WriteMetaRow(ws, 7, "Persona Contacto :", cotizacion.Contacto);
        WriteMetaRow(ws, 8, "Correo :", cotizacion.CorreoContacto);
        WriteMetaRow(ws, 9, "Fono / Fax :", cotizacion.FonoFaxContacto);

        string[] headers = ["N°", "Cod Proveedor", "Descripción Repuesto", "Cantidad", "Anexo"];
        ws.Row(12).Height = 30;
        for (int c = 0; c < headers.Length; c++)
        {
            IXLCell hc = ws.Cell(12, c + 1);
            hc.Value = headers[c];
            hc.Style.Font.Bold = true;
            hc.Style.Fill.BackgroundColor = HeaderYellow;
            hc.Style.Font.FontColor = PetrolDark;
            hc.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            hc.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            hc.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        int r = 13;
        for (int i = 0; i < cotizacion.Detalles.Count; i++)
        {
            DetalleCotizacion d = cotizacion.Detalles[i];
            ws.Cell(r, 1).Value = i + 1;
            ws.Cell(r, 2).Value = string.IsNullOrWhiteSpace(d.CodProveedor) ? d.CodSap : d.CodProveedor;
            ws.Cell(r, 3).Value = d.Descripcion;
            ws.Cell(r, 4).Value = (double)d.Cantidad;
            ws.Cell(r, 5).Value = d.NombreAnexo;
            ws.Cell(r, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(r, 4).Style.NumberFormat.Format = "#,##0.##";
            ws.Range(r, 1, r, 5).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            ws.Range(r, 1, r, 5).Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            r++;
        }

        r++;
        ws.Cell(r, 1).Value = "Observación :";
        ws.Cell(r, 1).Style.Font.Bold = true;
        ws.Range(r, 2, r, 5).Merge().Value = cotizacion.Observacion;
        ws.Cell(r, 2).Style.Alignment.WrapText = true;

        wb.SaveAs(filePath);
        return filePath;
    }

    public string ExportPendientesExcel(string filePath, int idConsulta, string grupoNombre, DateOnly fecha, IReadOnlyList<ItemPendienteDetalle> pendientes)
    {
        EnsureDirectory(filePath);
        using XLWorkbook wb = new();
        IXLWorksheet ws = wb.Worksheets.Add("Pendientes");
        ConfigureColWidths(ws, [18.0, 18.0, 15.0, 15.0, 14.0, 14.0, 14.0, 14.0]);
        EmbedCorporateWordmark(ws, 1, 1, 0.36);

        ws.Cell(2, 2).Value = "SOLICITUD DE IMPORTACIÓN PENDIENTES";
        ws.Range(2, 2, 2, 8).Merge().Style.Font.Bold = true;
        ws.Cell(2, 2).Style.Font.FontSize = 18;
        ws.Cell(2, 2).Style.Font.FontColor = PetrolDark;
        ws.Row(2).Height = 52;

        ws.Cell(3, 1).Value = $"Consulta N° : {idConsulta}";
        ws.Cell(3, 3).Value = $"Grupo : {grupoNombre}";
        ws.Cell(3, 6).Value = $"Fecha : {fecha:dd-MM-yyyy}";
        ws.Range(3, 1, 3, 8).Style.Font.Bold = true;

        ws.Cell(4, 1).Value = "Detalle Pedidos Pendientes";
        IXLRange sec = ws.Range(4, 1, 4, 8).Merge();
        sec.Style.Font.Bold = true;
        sec.Style.Fill.BackgroundColor = PetrolDark;
        sec.Style.Font.FontColor = XLColor.White;

        string[] h1 = ["Cod SAP", "Cod Proveedor", "Denominación", "", "", "", "", ""];
        for (int c = 0; c < h1.Length; c++)
        {
            ws.Cell(5, c + 1).Value = h1[c];
        }

        ws.Range(5, 3, 5, 8).Merge();
        ws.Range(5, 1, 5, 8).Style.Fill.BackgroundColor = TealAccent;
        ws.Range(5, 1, 5, 8).Style.Font.FontColor = XLColor.White;
        ws.Range(5, 1, 5, 8).Style.Font.Bold = true;

        string[] h2 = ["", "", "N° Pedido", "N° Pedido SAP", "Fecha Pedido", "Cant. Solicitada", "Cant. Recibida", "Cant. Pendiente"];
        for (int c = 0; c < h2.Length; c++)
        {
            ws.Cell(6, c + 1).Value = h2[c];
        }

        ws.Range(6, 1, 6, 8).Style.Fill.BackgroundColor = HeaderOrange;
        ws.Range(6, 1, 6, 8).Style.Font.Bold = true;
        ws.Range(6, 1, 6, 8).Style.Font.FontColor = XLColor.White;

        int r = 7;
        foreach (IGrouping<int, ItemPendienteDetalle> grp in pendientes.GroupBy(p => p.IdItem))
        {
            ItemPendienteDetalle first = grp.First();
            ws.Cell(r, 1).Value = first.CodSap;
            ws.Cell(r, 2).Value = first.CodProveedor;
            ws.Cell(r, 3).Value = first.Descripcion;
            ws.Range(r, 3, r, 8).Merge();
            ws.Range(r, 1, r, 8).Style.Font.Bold = true;
            ws.Range(r, 1, r, 8).Style.Fill.BackgroundColor = ZebraFill;
            r++;

            foreach (ItemPendienteDetalle p in grp)
            {
                ws.Cell(r, 3).Value = p.IdPedido;
                ws.Cell(r, 4).Value = p.NumeroPedidoSap;
                ws.Cell(r, 5).Value = p.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
                ws.Cell(r, 6).Value = (double)p.CantidadSolicitada;
                ws.Cell(r, 7).Value = (double)p.CantidadRecibida;
                ws.Cell(r, 8).FormulaA1 = $"=F{r}-G{r}";
                ws.Range(r, 3, r, 8).Style.Border.OutsideBorder = XLBorderStyleValues.Dotted;
                r++;
            }
        }

        wb.SaveAs(filePath);
        return filePath;
    }

    public string ExportRecepcionPedidoExcel(string filePath, PedidoImportacion pedido)
    {
        EnsureDirectory(filePath);
        using XLWorkbook wb = new();
        IXLWorksheet ws = wb.Worksheets.Add("Recepción Bodega");
        ConfigureColWidths(ws, [6.0, 15.0, 16.0, 44.0, 16.0, 12.0, 12.0, 12.0, 14.0, 14.0]);

        ws.Cell(1, 1).Value = $"CAMBIASO HNOS. · CONTROL DE RECEPCIÓN EN BODEGA — {pedido.IdPedido}";
        ws.Range(1, 1, 1, 10).Merge().Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Fill.BackgroundColor = PetrolDark;
        ws.Cell(1, 1).Style.Font.FontColor = XLColor.White;

        ws.Cell(2, 1).Value = $"Planta: {pedido.Planta} | Proveedor: {pedido.AsuntoProveedor} | N° Pedido SAP: {pedido.NumeroPedidoSap} | Fecha: {pedido.FechaPedido:dd-MM-yyyy}";
        ws.Range(2, 1, 2, 10).Merge();

        string[] headers = ["N°", "Cod SAP", "Cod Prov.", "Denominación", "Destino", "Solicitado", "Recibido", "Pendiente", "Estado", "Fecha Rec."];
        for (int c = 0; c < headers.Length; c++)
        {
            ws.Cell(4, c + 1).Value = headers[c];
            ws.Cell(4, c + 1).Style.Fill.BackgroundColor = TealAccent;
            ws.Cell(4, c + 1).Style.Font.FontColor = XLColor.White;
            ws.Cell(4, c + 1).Style.Font.Bold = true;
        }

        int r = 5;
        foreach (DetallePedido d in pedido.Detalles)
        {
            ws.Cell(r, 1).Value = d.Posicion;
            ws.Cell(r, 2).Value = d.CodSap;
            ws.Cell(r, 3).Value = d.CodProveedor;
            ws.Cell(r, 4).Value = d.Descripcion;
            ws.Cell(r, 5).Value = d.Destino;
            ws.Cell(r, 6).Value = (double)d.Cantidad;
            ws.Cell(r, 7).Value = (double)d.CantidadRecibida;
            ws.Cell(r, 8).FormulaA1 = $"=F{r}-G{r}";
            ws.Cell(r, 9).Value = d.EstadoRecepcion.ToString();
            ws.Cell(r, 10).Value = d.FechaRecepcion?.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture) ?? string.Empty;
            ws.Range(r, 1, r, 10).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            r++;
        }

        wb.SaveAs(filePath);
        return filePath;
    }

    public string ExportAuditoriaExcel(string filePath, IReadOnlyList<AuditEntry> entradas)
    {
        EnsureDirectory(filePath);
        using XLWorkbook wb = new();
        IXLWorksheet ws = wb.Worksheets.Add("Auditoría");
        ConfigureColWidths(ws, [8.0, 24.0, 16.0, 20.0, 16.0, 16.0, 56.0]);
        ws.Cell(1, 1).Value = "CAMBIASO HNOS. · BITÁCORA DE AUDITORÍA — SOLICITUD DE IMPORTACIONES";
        ws.Range(1, 1, 1, 7).Merge().Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Fill.BackgroundColor = PetrolDark;
        ws.Cell(1, 1).Style.Font.FontColor = XLColor.White;

        string[] headers = ["ID", "Fecha UTC", "Usuario", "Acción", "Entidad", "Registro", "Detalle"];
        for (int c = 0; c < headers.Length; c++)
        {
            ws.Cell(3, c + 1).Value = headers[c];
            ws.Cell(3, c + 1).Style.Fill.BackgroundColor = TealAccent;
            ws.Cell(3, c + 1).Style.Font.FontColor = XLColor.White;
            ws.Cell(3, c + 1).Style.Font.Bold = true;
        }

        int r = 4;
        foreach (AuditEntry e in entradas)
        {
            ws.Cell(r, 1).Value = e.Id;
            ws.Cell(r, 2).Value = e.TimestampUtc;
            ws.Cell(r, 3).Value = e.Usuario;
            ws.Cell(r, 4).Value = e.Accion;
            ws.Cell(r, 5).Value = e.Entidad;
            ws.Cell(r, 6).Value = e.RegistroId;
            ws.Cell(r, 7).Value = e.Detalle;
            r++;
        }

        wb.SaveAs(filePath);
        return filePath;
    }

    public string ExportInformePedidosExcel(string filePath, IReadOnlyList<PedidoImportacion> pedidos, string tituloFiltro)
    {
        EnsureDirectory(filePath);
        using XLWorkbook wb = new();
        IXLWorksheet ws = wb.Worksheets.Add("Informe Solicitudes PE-TE");
        ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        ws.PageSetup.PaperSize = XLPaperSize.LetterPaper;
        ws.PageSetup.FitToPages(1, 0);

        ConfigureColWidths(ws, [14.0, 8.0, 12.0, 32.0, 22.0, 14.0, 10.0, 15.0, 17.0, 13.0, 10.0]);
        EmbedCorporateWordmark(ws, 1, 1, 0.36);

        ws.Cell(1, 3).Value = "INFORME CONSOLIDADO DE SOLICITUDES DE IMPORTACIÓN (PE / TE)";
        ws.Range(1, 3, 1, 11).Merge().Style.Font.Bold = true;
        ws.Cell(1, 3).Style.Font.FontSize = 14;
        ws.Cell(1, 3).Style.Font.FontColor = PetrolDark;

        ws.Cell(2, 3).Value = string.IsNullOrWhiteSpace(tituloFiltro) ? "Todas las solicitudes" : tituloFiltro;
        ws.Range(2, 3, 2, 11).Merge().Style.Font.FontColor = TealAccent;

        string[] headers = ["N° Solicitud", "Planta", "Fecha", "Proveedor / Asunto", "Trámite", "Pedido SAP", "Moneda", "Total Origen", "Total CLP", "Estado", "Ítems"];
        for (int c = 0; c < headers.Length; c++)
        {
            IXLCell cell = ws.Cell(4, c + 1);
            cell.Value = headers[c];
            cell.Style.Fill.BackgroundColor = PetrolDark;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Font.Bold = true;
        }

        int r = 5;
        decimal sumClp = 0m;
        foreach (PedidoImportacion p in pedidos)
        {
            ws.Cell(r, 1).Value = p.IdPedido;
            ws.Cell(r, 2).Value = p.Planta.ToString();
            ws.Cell(r, 3).Value = p.FechaPedido.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);
            ws.Cell(r, 4).Value = p.AsuntoProveedor;
            ws.Cell(r, 5).Value = DomainNormalizer.ToDisplayText(p.Tramite);
            ws.Cell(r, 6).Value = p.NumeroPedidoSap;
            ws.Cell(r, 7).Value = p.MonedaPrincipal.ToString();
            ws.Cell(r, 8).Value = (double)p.Total;
            ws.Cell(r, 8).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(r, 9).Value = (double)p.TotalPesos;
            ws.Cell(r, 9).Style.NumberFormat.Format = "$ #,##0";
            ws.Cell(r, 10).Value = p.EstadoPedido.ToString();
            ws.Cell(r, 11).Value = p.CantidadLineas;
            if (r % 2 == 0)
            {
                ws.Range(r, 1, r, 11).Style.Fill.BackgroundColor = ZebraFill;
            }

            if (p.EstadoPedido != EstadoPedido.Anulado)
            {
                sumClp += p.TotalPesos;
            }

            r++;
        }

        ws.Cell(r, 8).Value = "TOTAL ACTIVO CLP:";
        ws.Cell(r, 8).Style.Font.Bold = true;
        ws.Cell(r, 9).Value = (double)sumClp;
        ws.Cell(r, 9).Style.Font.Bold = true;
        ws.Cell(r, 9).Style.NumberFormat.Format = "$ #,##0";
        ws.Cell(r, 9).Style.Fill.BackgroundColor = GoldAccent;

        wb.SaveAs(filePath);
        return filePath;
    }

    private static void WriteMetaRow(IXLWorksheet ws, int row, string label, string value, bool boldVal = false)
    {
        ws.Cell(row, 2).Value = label;
        ws.Cell(row, 2).Style.Font.Bold = true;
        ws.Cell(row, 3).Value = value;
        ws.Range(row, 3, row, 6).Merge();
        ws.Cell(row, 3).Style.Font.Bold = boldVal;
    }

    private static void ConfigureColWidths(IXLWorksheet ws, double[] widths)
    {
        for (int i = 0; i < widths.Length; i++)
        {
            ws.Column(i + 1).Width = widths[i];
        }
    }

    private static void EmbedCorporateWordmark(IXLWorksheet ws, int row, int col, double scale)
    {
        if (CachedWordmarkBytes is null || CachedWordmarkBytes.Length == 0) return;
        using MemoryStream ms = new(CachedWordmarkBytes, writable: false);
        IXLPicture pic = ws.AddPicture(ms);
        pic.MoveTo(ws.Cell(row, col));
        pic.Scale(scale);
    }

    private static string SanitizeSheetName(string name)
    {
        char[] invalid = ['\\', '/', '?', '*', '[', ']', ':'];
        string clean = new([.. name.Select(ch => invalid.Contains(ch) ? '_' : ch)]);
        return clean.Length > 31 ? clean[..31] : clean;
    }

    private static bool IsImageFile(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif";
    }

    private static void EnsureDirectory(string filePath)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }
}
