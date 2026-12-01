using System.Globalization;
using ClosedXML.Excel;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Tests.Helpers;
using Xunit;

namespace SolicitudImportaciones.Tests.Integration;

public sealed class SqliteAndExportsTests
{
    [Fact]
    public async Task SqliteWalCrudPedidosRecepcionesYBackupFuncionan()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        string wal = await ctx.App.GetJournalModeAsync();
        Assert.Equal("wal", wal.ToLowerInvariant());
        Assert.Equal("ok", await ctx.App.QuickCheckAsync());

        // Crear repuesto y grupo
        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "100200300",
            CodProveedor = "SKF-6205-2Z",
            Descripcion = "RODAMIENTO RIGIDO DE BOLAS",
            DiasStockUnidad = 2.5m,
            DiasEntrega = 30m,
            Prioridad = 1
        });
        Assert.True(item.IdItem > 0);

        GrupoItem grupo = await ctx.App.SaveGrupoAsync(new GrupoItem { Nombre = "EMPAQUE LEMO" });
        await ctx.App.AssignItemsToGrupoAsync(grupo.IdGrupo, [item.IdItem]);

        // Destino y costo
        DestinoItem dest = await ctx.App.SaveDestinoAsync(new DestinoItem { Nombre = "ENVASADORA IMA C2000" });
        await ctx.App.AssignDestinoToItemAsync(item.IdItem, dest.IdDestino);
        await ctx.App.AddCostoItemAsync(new CostoItem
        {
            IdItem = item.IdItem,
            CodSap = item.CodSap,
            Fecha = DateOnly.FromDateTime(DateTime.Today),
            Moneda = MonedaCodigo.EURO,
            CostoUnitario = 18.75m
        });

        // Crear pedido Planta PE
        string nextPe = await ctx.App.GetNextPedidoIdAsync(PlantaCodigo.PE);
        PedidoImportacion pedido = new()
        {
            IdPedido = nextPe,
            Planta = PlantaCodigo.PE,
            FechaPedido = DateOnly.FromDateTime(DateTime.Today),
            Tramite = TipoTramite.InstalacionInmediataUrgente,
            AsuntoProveedor = "IMA S.P.A.",
            ValorCostoA1 = 50m,
            DescCostoA1 = "FLETE AÉREO",
            TasaClp = 1020m,
            Detalles =
            [
                new DetallePedido
                {
                    IdItem = item.IdItem,
                    Posicion = 1,
                    CodSap = item.CodSap,
                    CodProveedor = item.CodProveedor,
                    Descripcion = item.Descripcion,
                    Destino = dest.Nombre,
                    Cantidad = 10m,
                    CostoUnitario = 18.75m,
                    Moneda = MonedaCodigo.EURO
                }
            ]
        };

        PedidoImportacion saved = await ctx.App.SavePedidoAsync(pedido, esNuevo: true);
        Assert.Equal(187.50m, saved.Subtotal);
        Assert.Equal(237.50m, saved.Total);
        Assert.Equal(242250.00m, saved.TotalPesos);

        // Registrar recepción parcial (4 de 10)
        await ctx.App.RegisterRecepcionAsync(new RecepcionItem
        {
            IdPedido = saved.IdPedido,
            IdItem = item.IdItem,
            FechaIngreso = DateOnly.FromDateTime(DateTime.Today),
            Cantidad = 4m,
            Observacion = "GUIA PARCIAL 1"
        });

        PedidoImportacion? reloaded = await ctx.App.GetPedidoCompletoAsync(saved.IdPedido);
        Assert.NotNull(reloaded);
        Assert.Equal(EstadoRecepcion.Parcial, reloaded.Detalles[0].EstadoRecepcion);
        Assert.Equal(4m, reloaded.Detalles[0].CantidadRecibida);

        // No debe permitir eliminar físicamente un pedido que ya tiene recepciones en bodega
        await Assert.ThrowsAsync<InvalidOperationException>(() => ctx.App.DeletePedidoControladoAsync(saved.IdPedido));

        // Completar recepción (6 de 10 -> 10 total)
        await ctx.App.RegisterRecepcionAsync(new RecepcionItem
        {
            IdPedido = saved.IdPedido,
            IdItem = item.IdItem,
            FechaIngreso = DateOnly.FromDateTime(DateTime.Today),
            Cantidad = 6m,
            Observacion = "SALDO FINAL"
        });

        PedidoImportacion? completed = await ctx.App.GetPedidoCompletoAsync(saved.IdPedido);
        Assert.NotNull(completed);
        Assert.Equal(EstadoRecepcion.Recibido, completed.Detalles[0].EstadoRecepcion);
        Assert.Equal(10m, completed.Detalles[0].CantidadRecibida);

        // Backup online SQLite WAL
        string backupPath = Path.Combine(ctx.TempDirectory, "backup_wal.db");
        await ctx.App.BackupDatabaseAsync(backupPath);
        Assert.True(File.Exists(backupPath));
        Assert.True(new FileInfo(backupPath).Length > 0);
    }

    [Fact]
    public async Task SapExcelReaderYExportacionesExcelPdfGeneranArchivosValidos()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        // 1. Crear archivo SAP P020 simulado en formato XLSX
        string sapXlsx = Path.Combine(ctx.TempDirectory, "P020_test.xlsx");
        using (XLWorkbook wb = new())
        {
            IXLWorksheet ws = wb.Worksheets.Add("P020");
            ws.Cell(1, 2).Value = "Sistema: SAP PRD  Usuario: MQUINTANA";
            ws.Cell(2, 2).Value = "Fecha: 01.12.2026  Hora: 09:45:00";
            ws.Cell(4, 1).Value = "Material";
            ws.Cell(4, 2).Value = "Cod. Prov.";
            ws.Cell(4, 3).Value = "Texto breve de material";
            ws.Cell(4, 4).Value = "Stock mín.";
            ws.Cell(4, 5).Value = "Stock máx.";
            ws.Cell(4, 6).Value = "Libre util.";

            ws.Cell(5, 1).Value = "10055511";
            ws.Cell(5, 2).Value = "BOSCH-9981";
            ws.Cell(5, 3).Value = "SENSOR INDUCTIVO M12";
            ws.Cell(5, 4).Value = 10;
            ws.Cell(5, 5).Value = 25;
            ws.Cell(5, 6).Value = 2;

            ws.Cell(6, 1).Value = "10055512";
            ws.Cell(6, 2).Value = "FESTO-4402";
            ws.Cell(6, 3).Value = "VALVULA SOLENOIDE 24VDC";
            ws.Cell(6, 4).Value = 4;
            ws.Cell(6, 5).Value = 12;
            ws.Cell(6, 6).Value = 8;

            wb.SaveAs(sapXlsx);
        }

        int idConsulta = await ctx.App.ImportSapFileAsync(sapXlsx);
        Assert.True(idConsulta > 0);

        IReadOnlyList<ItemConsultaStock> criticos = await ctx.App.GetItemsConsultaAsync(idConsulta, soloCriticos: true);
        Assert.Single(criticos);
        Assert.Equal("10055511", criticos[0].CodSap);

        // 2. Generar Cotización y Pedido para probar exportadores XLSX y PDF
        Cotizacion cot = await ctx.App.SaveCotizacionAsync(new Cotizacion
        {
            FechaCotizacion = DateOnly.FromDateTime(DateTime.Today),
            Proveedor = "FESTO CHILE",
            Contacto = "Carlos Méndez",
            CorreoContacto = "cmendez@festo.cl",
            Detalles =
            [
                new DetalleCotizacion
                {
                    IdItem = criticos[0].IdItem,
                    Posicion = 1,
                    CodSap = criticos[0].CodSap,
                    CodProveedor = criticos[0].CodProveedor,
                    Descripcion = criticos[0].Descripcion,
                    Cantidad = 8m
                }
            ]
        });

        string cotXlsx = await ctx.App.ExportCotizacionAsync(cot.IdCotizacion, Path.Combine(ctx.TempDirectory, "cot.xlsx"), asPdf: false);
        string cotPdf = await ctx.App.ExportCotizacionAsync(cot.IdCotizacion, Path.Combine(ctx.TempDirectory, "cot.pdf"), asPdf: true);
        AssertValidExcel(cotXlsx);
        AssertValidPdf(cotPdf);

        PedidoImportacion ped = await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-2001",
            Planta = PlantaCodigo.PE,
            FechaPedido = DateOnly.FromDateTime(DateTime.Today),
            Tramite = TipoTramite.Repuesto,
            AsuntoProveedor = "FESTO AG",
            TasaClp = 950m,
            Detalles =
            [
                new DetallePedido
                {
                    IdItem = criticos[0].IdItem,
                    Posicion = 1,
                    CodSap = criticos[0].CodSap,
                    CodProveedor = criticos[0].CodProveedor,
                    Descripcion = criticos[0].Descripcion,
                    Destino = "ENVASADORA",
                    Cantidad = 8m,
                    CostoUnitario = 45m,
                    Moneda = MonedaCodigo.USD
                }
            ]
        }, esNuevo: true);

        string pedXlsx = await ctx.App.ExportPedidoAsync(ped.IdPedido, Path.Combine(ctx.TempDirectory, "ped_pe.xlsx"), asPdf: false);
        string pedPdf = await ctx.App.ExportPedidoAsync(ped.IdPedido, Path.Combine(ctx.TempDirectory, "ped_pe.pdf"), asPdf: true);
        string recXlsx = await ctx.App.ExportRecepcionAsync(ped.IdPedido, Path.Combine(ctx.TempDirectory, "rec.xlsx"));
        string pendXlsx = await ctx.App.ExportPendientesAsync(idConsulta, null, "Todos", Path.Combine(ctx.TempDirectory, "pend.xlsx"), asPdf: false);
        string pendPdf = await ctx.App.ExportPendientesAsync(idConsulta, null, "Todos", Path.Combine(ctx.TempDirectory, "pend.pdf"), asPdf: true);
        string auditXlsx = await ctx.App.ExportAuditoriaAsync(Path.Combine(ctx.TempDirectory, "audit.xlsx"), null, null, null);

        AssertValidExcel(pedXlsx);
        AssertValidPdf(pedPdf);
        AssertValidExcel(recXlsx);
        AssertValidExcel(pendXlsx);
        AssertValidPdf(pendPdf);
        AssertValidExcel(auditXlsx);
    }

    [Fact]
    public async Task SapReaderSoportaFormatoHistoricoP020ConMetadatosEnFilasSeparadas()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        string p020 = Path.Combine(ctx.TempDirectory, "P020_legacy_format.xlsx");
        using (XLWorkbook wb = new())
        {
            IXLWorksheet ws = wb.Worksheets.Add("Sheet1");
            ws.Cell(1, 2).Value = "SOLICITUD DE PEDIDO AUTOMATICO PAÑOL";
            ws.Cell(2, 2).Value = "FECHA  : 07.04.2010";
            ws.Cell(3, 2).Value = "HORA   : 16:40:08";
            ws.Cell(4, 2).Value = "USUARIO: RARAYA";
            ws.Cell(6, 2).Value = "Sel";
            ws.Cell(6, 3).Value = "Código";
            ws.Cell(6, 4).Value = "Material";
            ws.Cell(6, 5).Value = "Stk.Min";
            ws.Cell(6, 6).Value = "Stk.Máx";
            ws.Cell(6, 7).Value = "Stk.Libre";
            ws.Cell(6, 8).Value = "Cantidad";

            ws.Cell(8, 3).Value = "ALP0010010";
            ws.Cell(8, 4).Value = "ALPINA RESORTE TRINQUETE G-0001";
            ws.Cell(8, 5).Value = 3;
            ws.Cell(8, 6).Value = 0;
            ws.Cell(8, 7).Value = 0;
            ws.Cell(8, 8).Value = 3;
            wb.SaveAs(p020);
        }

        int id = await ctx.App.ImportSapFileAsync(p020);
        IReadOnlyList<ConsultaStockSap> cabeceras = await ctx.App.GetConsultasStockAsync();
        ConsultaStockSap cab = Assert.Single(cabeceras, c => c.IdConsulta == id);
        Assert.Equal("RARAYA", cab.UsuarioSap);
        Assert.Equal(new DateOnly(2010, 4, 7), cab.FechaConsulta);

        IReadOnlyList<ItemConsultaStock> rows = await ctx.App.GetItemsConsultaAsync(id);
        ItemConsultaStock row = Assert.Single(rows);
        Assert.Equal("ALP0010010", row.CodSap);
        Assert.Equal(3m, row.StockMinimo);
        Assert.Equal(3m, row.CantidadSolicitar);
    }

    [Fact]
    public async Task SapGuiConnectorDpapiYConfiguracionPrdFuncionanSinSecretosEnTextoPlano()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        SapConnectionSettings def = new();
        Assert.Equal("Produccion_PE", def.Descripcion);
        Assert.Equal("192.168.3.87", def.ServidorAplicacion);
        Assert.Equal("01", def.NumeroInstancia);
        Assert.Equal("PRD", def.IdSistema);
        Assert.Equal("barriagada", def.UsuarioSap);
        Assert.Equal(3201, def.PuertoDispatcher);
        Assert.Equal(string.Empty, def.PasswordEncryptedBase64);

        const string sampleSecret = "ClaveTestSap123!";
        string cipher = ctx.SapConnector.ProtectSecret(sampleSecret);
        Assert.False(string.IsNullOrWhiteSpace(cipher));
        Assert.DoesNotContain(sampleSecret, cipher, StringComparison.Ordinal);
        Assert.Equal(sampleSecret, ctx.SapConnector.UnprotectSecret(cipher));

        ctx.Settings.SapConfig.PasswordEncryptedBase64 = cipher;
        ctx.SettingsStore.Save(ctx.Settings);
        AppSettings reloaded = ctx.SettingsStore.Load();
        Assert.Equal(sampleSecret, ctx.SapConnector.UnprotectSecret(reloaded.SapConfig.PasswordEncryptedBase64));

        (bool reachable, _, string diag) = await ctx.SapConnector.TestConnectionAsync(new SapConnectionSettings
        {
            Descripcion = "TestLoopback",
            ServidorAplicacion = "127.0.0.1",
            NumeroInstancia = "99"
        });
        Assert.False(reachable);
        Assert.False(string.IsNullOrWhiteSpace(diag));
    }

    [Fact]
    public async Task PanelModeracionYInformesPedidosCrudDuplicacionYExportacionFuncionan()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        Assert.Equal("barriagada", ctx.Session.CurrentUsername);
        Assert.Equal(1, ctx.Session.CurrentUser?.PerfilId);
        Assert.True(ctx.Session.HasPermission(PermisoSistema.AdministrarSeguridad));

        RepuestoItem it1 = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "20010001",
            CodProveedor = "MOD-01",
            Descripcion = "VALVULA PROPORCIONAL MODERACION",
            DiasStockUnidad = 1m,
            DiasEntrega = 14m,
            Prioridad = 1
        });

        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-5001",
            Planta = PlantaCodigo.PE,
            FechaPedido = DateOnly.FromDateTime(DateTime.Today),
            Tramite = TipoTramite.InstalacionInmediataUrgente,
            AsuntoProveedor = "PARKER HANNIFIN",
            NumeroPedidoSap = "4500100100",
            TasaClp = 980m,
            Detalles =
            [
                new DetallePedido
                {
                    IdItem = it1.IdItem,
                    Posicion = 1,
                    CodSap = it1.CodSap,
                    CodProveedor = it1.CodProveedor,
                    Descripcion = it1.Descripcion,
                    Cantidad = 4m,
                    CostoUnitario = 120m,
                    Moneda = MonedaCodigo.EURO
                }
            ]
        }, esNuevo: true);

        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "TE-5001",
            Planta = PlantaCodigo.TE,
            FechaPedido = DateOnly.FromDateTime(DateTime.Today.AddDays(-2)),
            Tramite = TipoTramite.Repuesto,
            AsuntoProveedor = "DANFOSS CHILE",
            NumeroPedidoSap = "4500200200",
            TasaClp = 980m,
            Detalles =
            [
                new DetallePedido
                {
                    IdItem = it1.IdItem,
                    Posicion = 1,
                    CodSap = it1.CodSap,
                    CodProveedor = it1.CodProveedor,
                    Descripcion = it1.Descripcion,
                    Cantidad = 2m,
                    CostoUnitario = 95m,
                    Moneda = MonedaCodigo.USD
                }
            ]
        }, esNuevo: true);

        IReadOnlyList<PedidoImportacion> soloPe = await ctx.App.GetPedidosFiltradosAsync(planta: PlantaCodigo.PE);
        PedidoImportacion peRow = Assert.Single(soloPe);
        Assert.Equal("PE-5001", peRow.IdPedido);
        Assert.Equal(1, peRow.CantidadLineas);

        IReadOnlyList<PedidoImportacion> porSap = await ctx.App.GetPedidosFiltradosAsync(filtro: "4500100100");
        Assert.Single(porSap);

        IReadOnlyList<PedidoImportacion> soloRep = await ctx.App.GetPedidosFiltradosAsync(tramite: TipoTramite.Repuesto);
        Assert.Equal("TE-5001", Assert.Single(soloRep).IdPedido);

        await ctx.App.UpdateEstadoPedidoAsync("PE-5001", EstadoPedido.Pendiente, "Revisión Gerencia PE");
        PedidoImportacion? moderated = await ctx.App.GetPedidoCompletoAsync("PE-5001");
        Assert.NotNull(moderated);
        Assert.Equal(EstadoPedido.Pendiente, moderated.EstadoPedido);

        PedidoImportacion cloned = await ctx.App.DuplicatePedidoAsync("PE-5001", PlantaCodigo.TE);
        Assert.StartsWith("TE-", cloned.IdPedido, StringComparison.Ordinal);
        Assert.Equal(PlantaCodigo.TE, cloned.Planta);
        Assert.Equal(EstadoPedido.Activo, cloned.EstadoPedido);
        Assert.Equal(string.Empty, cloned.NumeroPedidoSap);
        Assert.Single(cloned.Detalles);

        string xlsx = await ctx.App.ExportInformePedidosAsync(
            null,
            null,
            null,
            null,
            null,
            null,
            "Informe General Test",
            Path.Combine(ctx.TempDirectory, "informe_pe_te.xlsx"),
            asPdf: false);
        string pdf = await ctx.App.ExportInformePedidosAsync(
            null,
            null,
            null,
            null,
            null,
            null,
            "Informe General Test",
            Path.Combine(ctx.TempDirectory, "informe_pe_te.pdf"),
            asPdf: true);

        AssertValidExcel(xlsx);
        AssertValidPdf(pdf);

        IReadOnlyList<AuditEntry> audits = await ctx.App.GetAuditLogsAsync(null, null, "MODERAR_ESTADO", 20);
        Assert.NotEmpty(audits);
        _ = CultureInfo.InvariantCulture;
    }

    [Fact]
    public async Task ExportadoresIncluyenDescuentosNegativosTasasFxYAjusteDePaginaSinRecortesAsync()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "MAT-DISC-01",
            CodProveedor = "PRV-DISC-01",
            Descripcion = "VALVULA PROPORCIONAL DE PRESION CON DESCUENTO CORPORATIVO",
            DiasStockUnidad = 1m,
            DiasEntrega = 15m,
            Prioridad = 1
        });

        PedidoImportacion pedido = await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "TE-9901",
            Planta = PlantaCodigo.TE,
            FechaPedido = DateOnly.FromDateTime(DateTime.Today),
            Tramite = TipoTramite.Repuesto,
            AsuntoProveedor = "PROVEEDOR FX TEST",
            MonedaPrincipal = MonedaCodigo.LIBRAS,
            DescCostoA1 = "10% DESCUENTO",
            ValorCostoA1 = -100m,
            DescCostoA2 = "FLETE AEREO",
            ValorCostoA2 = 50m,
            TasaDkkLibraUsd = 1.25m,
            TasaUsdEuro = 0.92m,
            TasaClp = 950m,
            Detalles =
            [
                new DetallePedido
                {
                    IdItem = item.IdItem,
                    Posicion = 1,
                    CodSap = item.CodSap,
                    CodProveedor = item.CodProveedor,
                    Descripcion = item.Descripcion,
                    Destino = "LINEA TE 01",
                    Proforma = "PF-FX-01",
                    PathProforma = @"C:\Proformas\PF-FX-01.pdf",
                    Cantidad = 2m,
                    CostoUnitario = 400m,
                    Moneda = MonedaCodigo.LIBRAS
                },
                new DetallePedido
                {
                    IdItem = item.IdItem,
                    Posicion = 2,
                    CodSap = item.CodSap,
                    CodProveedor = item.CodProveedor,
                    Descripcion = "SELLO FRACCIONADO",
                    Destino = "LINEA TE 02",
                    Cantidad = 1.5m,
                    CostoUnitario = 100m,
                    Moneda = MonedaCodigo.LIBRAS
                }
            ]
        }, esNuevo: true);

        string pedXlsx = await ctx.App.ExportPedidoAsync(pedido.IdPedido, Path.Combine(ctx.TempDirectory, "ped_disc.xlsx"), asPdf: false);
        string pedPdf = await ctx.App.ExportPedidoAsync(pedido.IdPedido, Path.Combine(ctx.TempDirectory, "ped_disc.pdf"), asPdf: true);

        AssertValidExcel(pedXlsx);
        AssertValidPdf(pedPdf);

        using (XLWorkbook wb = new(pedXlsx))
        {
            IXLWorksheet ws = wb.Worksheet(1);
            Assert.Equal(1, ws.PageSetup.PagesWide);
            Assert.True(ws.PageSetup.FirstRowToRepeatAtTop > 0);

            // Cantidad entera sin coma decimal final ("#,##0"), fraccionaria con "#,##0.##"
            Assert.Equal("#,##0", ws.Cell(14, 7).Style.NumberFormat.Format);
            Assert.Equal("#,##0.##", ws.Cell(15, 7).Style.NumberFormat.Format);

            string allCells = string.Join(" | ", ws.CellsUsed().Select(c => c.GetFormattedString(CultureInfo.InvariantCulture)));
            Assert.Contains("10% DESCUENTO", allCells, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("-100", allCells, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("(LIBRA o DKK) a DÓLAR", allCells, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("(DÓLAR) a EURO", allCells, StringComparison.OrdinalIgnoreCase);
        }

        using iTextSharp.text.pdf.PdfReader reader = new(pedPdf);
        Assert.True(reader.NumberOfPages >= 1);
        string pdfText = System.Text.Encoding.Latin1.GetString(reader.GetPageContent(1));
        Assert.Contains("10% DESCUENTO", pdfText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("-100,00", pdfText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("1,25", pdfText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("0,92", pdfText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("950,00", pdfText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("1", pdfText, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertValidExcel(string path)
    {
        Assert.True(File.Exists(path));
        using XLWorkbook wb = new(path);
        Assert.True(wb.Worksheets.Count >= 1);
        foreach (IXLWorksheet ws in wb.Worksheets)
        {
            Assert.Equal(1, ws.PageSetup.PagesWide);
            Assert.True(ws.RowsUsed().Any());
        }
    }

    private static void AssertValidPdf(string path)
    {
        Assert.True(File.Exists(path));
        byte[] bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length > 1000);
        Assert.Equal((byte)'%', bytes[0]);
        Assert.Equal((byte)'P', bytes[1]);
        Assert.Equal((byte)'D', bytes[2]);
        Assert.Equal((byte)'F', bytes[3]);
    }
}
