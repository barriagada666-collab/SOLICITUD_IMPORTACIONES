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
    public async Task ExportacionesExcelPdfGeneranArchivosValidos()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        // 1. Crear ítem maestro directamente para probar exportaciones XLSX y PDF
        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "10055511",
            CodProveedor = "BOSCH-9981",
            Descripcion = "SENSOR INDUCTIVO M12",
            DiasStockUnidad = 2m,
            DiasEntrega = 20m,
            Prioridad = 1
        });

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
                    IdItem = item.IdItem,
                    Posicion = 1,
                    CodSap = item.CodSap,
                    CodProveedor = item.CodProveedor,
                    Descripcion = item.Descripcion,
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
                    IdItem = item.IdItem,
                    Posicion = 1,
                    CodSap = item.CodSap,
                    CodProveedor = item.CodProveedor,
                    Descripcion = item.Descripcion,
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
        string infXlsx = await ctx.App.ExportInformePedidosAsync(PlantaCodigo.PE, null, null, null, null, null, "Prueba PE", Path.Combine(ctx.TempDirectory, "inf_pe.xlsx"), asPdf: false);
        string infPdf = await ctx.App.ExportInformePedidosAsync(PlantaCodigo.PE, null, null, null, null, null, "Prueba PE", Path.Combine(ctx.TempDirectory, "inf_pe.pdf"), asPdf: true);
        string auditXlsx = await ctx.App.ExportAuditoriaAsync(Path.Combine(ctx.TempDirectory, "audit.xlsx"), null, null, null);

        AssertValidExcel(pedXlsx);
        AssertValidPdf(pedPdf);
        AssertValidExcel(recXlsx);
        AssertValidExcel(infXlsx);
        AssertValidPdf(infPdf);
        AssertValidExcel(auditXlsx);
    }

    [Fact]
    public async Task MigracionEsquemaV5LimpiaPermisoObsoletoYActualizaPerfilesSeeded()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        // Simular una base heredada en esquema v4 con permiso obsoleto (4) y rol personalizado
        using (Microsoft.Data.Sqlite.SqliteConnection conn = new($"Data Source={ctx.DatabasePath}"))
        {
            await conn.OpenAsync();
            using (Microsoft.Data.Sqlite.SqliteCommand cmd = conn.CreateCommand())
            {
                cmd.CommandText = """
                    UPDATE role_profiles
                    SET permisos_json = '[1,2,4]',
                        descripcion = 'Consulta de stock SAP y exportaciones'
                    WHERE id = 4;

                    INSERT INTO role_profiles (id, nombre, descripcion, es_sistema, permisos_json)
                    VALUES (99, 'Rol Personalizado', 'Auditor externo SAP personalizado', 0, '[1,2,4,8]');

                    DELETE FROM schema_migrations WHERE version >= 5;
                    """;
                await cmd.ExecuteNonQueryAsync();
            }
        }

        // Reabrir repositorio: debe ejecutar migración v5 automáticamente
        using SolicitudImportaciones.Infrastructure.Persistence.SqliteImportacionesRepository reopened = new(ctx.DatabasePath);
        await reopened.InitializeAsync();

        IReadOnlyList<PerfilRol> perfiles = await reopened.GetPerfilesAsync();
        PerfilRol visor = Assert.Single(perfiles, p => p.Id == 4);
        Assert.Contains(PermisoSistema.VerDashboard, visor.Permisos);
        Assert.Contains(PermisoSistema.ConsultarInformacion, visor.Permisos);
        Assert.DoesNotContain((PermisoSistema)4, visor.Permisos);
        Assert.DoesNotContain("SAP", visor.Descripcion, StringComparison.OrdinalIgnoreCase);

        PerfilRol custom = Assert.Single(perfiles, p => p.Id == 99);
        Assert.DoesNotContain((PermisoSistema)4, custom.Permisos);
        Assert.Contains(PermisoSistema.VerDashboard, custom.Permisos);
        Assert.Contains(PermisoSistema.ConsultarInformacion, custom.Permisos);
        Assert.Contains(PermisoSistema.AnularEliminarPedidos, custom.Permisos);
        Assert.Equal("Auditor externo SAP personalizado", custom.Descripcion);

        Usuario legacyAdmin = Assert.IsType<Usuario>(await reopened.GetUsuarioByUsernameAsync("barriagada"));
        Assert.True(legacyAdmin.DebeCambiarClave);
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

            // Cantidad entera sin coma decimal final ("#,##0"), fraccionaria con hasta 3 decimales ("#,##0.###")
            Assert.Equal("#,##0", ws.Cell(14, 7).Style.NumberFormat.Format);
            Assert.Equal("#,##0.###", ws.Cell(15, 7).Style.NumberFormat.Format);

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
        Assert.Contains("-100,000", pdfText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("1,25", pdfText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("0,92", pdfText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("950,000", pdfText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("1", pdfText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SincronizacionCatalogoDesdePedidoSoloOcurreConPermisoExplicito()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "900001",
            CodProveedor = "PROV-ORIGINAL",
            Descripcion = "DESCRIPCIÓN ORIGINAL"
        });

        static PedidoImportacion BuildOrder(RepuestoItem source, string asunto) => new()
        {
            Planta = PlantaCodigo.PE,
            AsuntoProveedor = asunto,
            TasaClp = 1m,
            Detalles =
            [
                new DetallePedido
                {
                    IdItem = source.IdItem,
                    Posicion = 1,
                    CodSap = "900001",
                    CodProveedor = "PROV-EDITADO",
                    Descripcion = "DESCRIPCIÓN EDITADA",
                    Cantidad = 1m,
                    CostoUnitario = 10m
                }
            ]
        };

        await ctx.Repository.SavePedidoAsync(BuildOrder(item, "SIN SINCRONIZAR"), esNuevo: true, "barriagada");
        RepuestoItem unchanged = Assert.IsType<RepuestoItem>(await ctx.Repository.GetItemByIdAsync(item.IdItem));
        Assert.Equal("PROV-ORIGINAL", unchanged.CodProveedor);
        Assert.Equal("DESCRIPCIÓN ORIGINAL", unchanged.Descripcion);

        await ctx.Repository.SavePedidoAsync(BuildOrder(item, "CON SINCRONIZAR"), esNuevo: true, "barriagada", syncCatalogItems: true);
        RepuestoItem synced = Assert.IsType<RepuestoItem>(await ctx.Repository.GetItemByIdAsync(item.IdItem));
        Assert.Equal("PROV-EDITADO", synced.CodProveedor);
        Assert.Equal("DESCRIPCIÓN EDITADA", synced.Descripcion);
    }

    [Fact]
    public async Task PedidoTe111445CrudSincronizacionCatalogoYExportesTresDecimales()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        RepuestoItem item1 = await ctx.App.SaveItemAsync(new RepuestoItem { CodSap = "EDL-OLD-1", CodProveedor = "OLD-1", Descripcion = "DESC OLD 1" });
        RepuestoItem item2 = await ctx.App.SaveItemAsync(new RepuestoItem { CodSap = "EDL0000301", CodProveedor = "RD300", Descripcion = "TROQUEL ROTATIVO TIPO RD300 98 DIENTES (TIPO LINEAL)" });
        RepuestoItem item3 = await ctx.App.SaveItemAsync(new RepuestoItem { CodSap = "EDL0000305", CodProveedor = "YUNQUE", Descripcion = "CILINDRO YUNQUE (CONTRA TROQUEL)" });
        RepuestoItem item4 = await ctx.App.SaveItemAsync(new RepuestoItem { CodSap = "EDL0000300", CodProveedor = "SOPORTE", Descripcion = "RODILLO DE SOPORTE YUNQUE" });

        PedidoImportacion saved = await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "TE-111445",
            Planta = PlantaCodigo.TE,
            FechaPedido = new DateOnly(2026, 12, 2),
            Tramite = TipoTramite.InstalacionInmediata,
            AsuntoProveedor = "ROTOMETRICS",
            MonedaPrincipal = MonedaCodigo.EURO,
            DescCostoA1 = "TRANSPORTE",
            ValorCostoA1 = 950m,
            TasaClp = 1109.48m,
            DeRemitentes = "Rubén Urrejola (Gerente de Planta Te)\nArturo Romero (Sub-Gerente de Mantención)",
            ParaDestinatario = "Catalina Nieto",
            CcDestinatario = "Control Importaciones",
            Detalles =
            [
                new DetallePedido { IdItem = item2.IdItem, Posicion = 1, CodSap = "EDL0000301", CodProveedor = "RD300", Destino = "EDALE", Proforma = "16302259-11", Descripcion = item2.Descripcion, Cantidad = 2m, CostoUnitario = 2226.15m, Moneda = MonedaCodigo.EURO },
                new DetallePedido { IdItem = item1.IdItem, Posicion = 2, CodSap = "EDL0000250", CodProveedor = "RD250", Destino = "EDALE", Proforma = "16302259-11", Descripcion = "TROQUEL ROTATIVO TIPO RD 250 98 DIENTES (TIPO ROMBO)", Cantidad = 1m, CostoUnitario = 3757.78m, Moneda = MonedaCodigo.EURO },
                new DetallePedido { IdItem = item3.IdItem, Posicion = 3, CodSap = "EDL0000305", CodProveedor = "YUNQUE", Destino = "EDALE", Proforma = "16302259-11", Descripcion = item3.Descripcion, Cantidad = 6m, CostoUnitario = 1211.53m, Moneda = MonedaCodigo.EURO },
                new DetallePedido { IdItem = item4.IdItem, Posicion = 4, CodSap = "EDL0000300", CodProveedor = "SOPORTE", Destino = "EDALE", Proforma = "16302259-11", Descripcion = item4.Descripcion, Cantidad = 2m, CostoUnitario = 924.41m, Moneda = MonedaCodigo.EURO }
            ]
        }, esNuevo: true);

        Assert.Equal("TE-111445", saved.IdPedido);
        Assert.Equal(20279164.198m, saved.TotalPesos);

        // Sincronización automática al catálogo ITEM desde AppService
        RepuestoItem syncedItem1 = Assert.IsType<RepuestoItem>(await ctx.Repository.GetItemByIdAsync(item1.IdItem));
        Assert.Equal("EDL0000250", syncedItem1.CodSap);
        Assert.Equal("RD250", syncedItem1.CodProveedor);
        Assert.Equal("TROQUEL ROTATIVO TIPO RD 250 98 DIENTES (TIPO ROMBO)", syncedItem1.Descripcion);

        // Verificar reordenamiento (Posicion) persistido
        PedidoImportacion reloaded = Assert.IsType<PedidoImportacion>(await ctx.App.GetPedidoCompletoAsync("TE-111445"));
        Assert.Equal("EDL0000301", reloaded.Detalles[0].CodSap);
        Assert.Equal("EDL0000250", reloaded.Detalles[1].CodSap);
        Assert.Equal("Catalina Nieto", reloaded.ParaDestinatario);
        Assert.Equal("Control Importaciones", reloaded.CcDestinatario);

        string xlsxPath = await ctx.App.ExportPedidoAsync("TE-111445", Path.Combine(ctx.TempDirectory, "TE-111445.xlsx"), asPdf: false);
        string pdfPath = await ctx.App.ExportPedidoAsync("TE-111445", Path.Combine(ctx.TempDirectory, "TE-111445.pdf"), asPdf: true);
        AssertValidExcel(xlsxPath);
        AssertValidPdf(pdfPath);

        using (XLWorkbook wb = new(xlsxPath))
        {
            IXLWorksheet ws = wb.Worksheet(1);
            string allCells = string.Join(" | ", ws.CellsUsed().Select(c => c.GetFormattedString(CultureInfo.InvariantCulture)));
            Assert.Contains("Catalina Nieto", allCells, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Control Importaciones", allCells, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Consulta SAP", allCells, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(ws.CellsUsed(), c => c.Style.NumberFormat.Format == "$ #,##0.000");
        }

        using iTextSharp.text.pdf.PdfReader reader = new(pdfPath);
        string pdfText = System.Text.Encoding.Latin1.GetString(reader.GetPageContent(1));
        Assert.Contains("20.279.164,198", pdfText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Catalina Nieto", pdfText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Consulta", pdfText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UsuariosCrudCompletoYAnalisisProformasConExportesFuncionan()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        // 1. CRUD completo de usuarios con edición de nombre de usuario, desbloqueo y protecciones
        Usuario created = await ctx.App.SaveUsuarioAsync(new Usuario
        {
            NombreUsuario = "operador.crud",
            NombreCompleto = "Operador CRUD Inicial",
            PerfilId = 2,
            Activo = true,
            DebeCambiarClave = false
        }, "Operador2026");

        Assert.True(created.Id > 0);

        Usuario renamed = await ctx.App.SaveUsuarioAsync(new Usuario
        {
            Id = created.Id,
            NombreUsuario = "operador.editado",
            NombreCompleto = "Operador Editado Final",
            PerfilId = 3,
            Activo = true,
            DebeCambiarClave = false
        }, "NuevaClave2026");

        Assert.Equal("operador.editado", renamed.NombreUsuario);
        Assert.Equal("Operador Editado Final", renamed.NombreCompleto);
        Assert.Equal(3, renamed.PerfilId);

        await ctx.App.UnlockUsuarioAsync(renamed.Id);
        await ctx.App.DeleteUsuarioAsync(renamed.Id);

        IReadOnlyList<Usuario> remaining = await ctx.App.GetUsuariosAsync();
        Assert.DoesNotContain(remaining, u => u.Id == renamed.Id);

        // No puede eliminarse a sí mismo (último administrador activo)
        Usuario currentAdmin = Assert.Single(remaining, u => string.Equals(u.NombreUsuario, "barriagada", StringComparison.OrdinalIgnoreCase));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ctx.App.DeleteUsuarioAsync(currentAdmin.Id));

        // 2. Módulo de Análisis de Proformas (filtros por planta, fecha, texto, solo archivo y exportes 3 decimales)
        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "PRF10001",
            CodProveedor = "PRF-01",
            Descripcion = "RODAMIENTO DE PROFORMA"
        });

        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "TE-5001",
            Planta = PlantaCodigo.TE,
            FechaPedido = new DateOnly(2026, 12, 10),
            EstadoPedido = EstadoPedido.Activo,
            AsuntoProveedor = "PROVEEDOR PROFORMA TE",
            MonedaPrincipal = MonedaCodigo.EURO,
            TasaClp = 1100m,
            Detalles =
            [
                new DetallePedido
                {
                    IdItem = item.IdItem,
                    Posicion = 1,
                    CodSap = item.CodSap,
                    CodProveedor = item.CodProveedor,
                    Descripcion = item.Descripcion,
                    Destino = "MAQ 01",
                    Proforma = "PF-2026-99",
                    PathProforma = @"C:\Proformas\PF-2026-99.pdf",
                    Cantidad = 2m,
                    CostoUnitario = 123.456m,
                    Moneda = MonedaCodigo.EURO
                }
            ]
        }, esNuevo: true);

        IReadOnlyList<ProformaAnalisisItem> allProf = await ctx.App.GetProformasAnalisisAsync(
            PlantaCodigo.TE,
            EstadoPedido.Activo,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 31),
            "PF-2026-99",
            soloConArchivo: true);

        ProformaAnalisisItem found = Assert.Single(allProf);
        Assert.Equal("TE-5001", found.IdPedido);
        Assert.Equal(246.912m, found.MontoProforma);
        Assert.Equal(271603.200m, found.MontoClpEstimado);
        Assert.Single(found.Lineas);

        string xlsxProf = await ctx.App.ExportInformeProformasAsync(
            Path.Combine(ctx.TempDirectory, "proformas.xlsx"),
            PlantaCodigo.TE,
            EstadoPedido.Activo,
            null,
            null,
            null,
            soloConArchivo: false,
            tituloFiltro: "Planta TE",
            asPdf: false);
        string pdfProf = await ctx.App.ExportInformeProformasAsync(
            Path.Combine(ctx.TempDirectory, "proformas.pdf"),
            PlantaCodigo.TE,
            EstadoPedido.Activo,
            null,
            null,
            null,
            soloConArchivo: false,
            tituloFiltro: "Planta TE",
            asPdf: true);

        AssertValidExcel(xlsxProf);
        AssertValidPdf(pdfProf);
    }

    [Fact]
    public async Task ProformasYExportesConDescuentosDeLineaYPlaceholdersHistoricosFuncionan()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        RepuestoItem repuesto = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "DESC-001",
            CodProveedor = "PROV-DESC",
            Descripcion = "KIT PRINCIPAL CON DESCUENTO"
        });
        RepuestoItem descuento = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "",
            CodProveedor = "DESC-LINE",
            Descripcion = "ESPECIAL DESCUENTO 50 %"
        });

        // Caso real migrado (ej. PE-336): cantidad negativa -1 como línea de descuento + placeholder proforma='0'
        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-336",
            Planta = PlantaCodigo.PE,
            FechaPedido = new DateOnly(2026, 6, 3),
            AsuntoProveedor = "ROLL-O-MATIC",
            MonedaPrincipal = MonedaCodigo.EURO,
            TasaClp = 950m,
            Detalles =
            [
                new DetallePedido { Posicion = 1, IdItem = repuesto.IdItem, CodSap = repuesto.CodSap, CodProveedor = repuesto.CodProveedor, Descripcion = repuesto.Descripcion, Cantidad = 2m, CostoUnitario = 1500m, Moneda = MonedaCodigo.EURO, Proforma = "217533" },
                new DetallePedido { Posicion = 2, IdItem = descuento.IdItem, CodSap = "", CodProveedor = "DESC-LINE", Descripcion = "ESPECIAL DESCUENTO 50 %", Cantidad = -1m, CostoUnitario = 875m, Moneda = MonedaCodigo.EURO, Proforma = "217533" },
                new DetallePedido { Posicion = 3, IdItem = repuesto.IdItem, CodSap = repuesto.CodSap, CodProveedor = repuesto.CodProveedor, Descripcion = "SIN PROFORMA REAL", Cantidad = 1m, CostoUnitario = 0m, Moneda = MonedaCodigo.EURO, Proforma = "0" }
            ]
        }, esNuevo: true);

        // Caso real migrado (ej. PE-601): costo unitario negativo + proforma '0' con adjunto
        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-601",
            Planta = PlantaCodigo.PE,
            FechaPedido = new DateOnly(2026, 3, 26),
            AsuntoProveedor = "ROLL-O-MATIC",
            MonedaPrincipal = MonedaCodigo.EURO,
            TasaClp = 900m,
            Detalles =
            [
                new DetallePedido { Posicion = 1, IdItem = repuesto.IdItem, CodSap = repuesto.CodSap, CodProveedor = repuesto.CodProveedor, Descripcion = repuesto.Descripcion, Cantidad = 5m, CostoUnitario = 1000m, Moneda = MonedaCodigo.EURO, Proforma = "223166" },
                new DetallePedido { Posicion = 2, IdItem = descuento.IdItem, CodSap = "", CodProveedor = "DESC-LINE", Descripcion = "DESCUENTO ESPECIAL", Cantidad = 2m, CostoUnitario = -1004m, Moneda = MonedaCodigo.EURO, Proforma = "223166" },
                new DetallePedido { Posicion = 3, IdItem = repuesto.IdItem, CodSap = repuesto.CodSap, CodProveedor = repuesto.CodProveedor, Descripcion = "CON ADJUNTO SIN N°", Cantidad = 1m, CostoUnitario = 100m, Moneda = MonedaCodigo.EURO, Proforma = "0", PathProforma = @"C:\Temp\PC22-908.pdf" }
            ]
        }, esNuevo: true);

        IReadOnlyList<ProformaAnalisisItem> todas = await ctx.App.GetProformasAnalisisAsync();
        Assert.DoesNotContain(todas, p => p.Proforma == "0");
        ProformaAnalisisItem pf336 = Assert.Single(todas, p => p.IdPedido == "PE-336" && p.Proforma == "217533");
        Assert.Equal(2125.000m, pf336.MontoProforma);
        Assert.Equal(2018750.000m, pf336.MontoClpEstimado);

        ProformaAnalisisItem pf601 = Assert.Single(todas, p => p.IdPedido == "PE-601" && p.Proforma == "223166");
        Assert.Equal(2992.000m, pf601.MontoProforma);
        Assert.Contains(todas, p => p.IdPedido == "PE-601" && p.Proforma == "(Adjunto sin N°)");

        string pedXlsx = await ctx.App.ExportPedidoAsync("PE-336", Path.Combine(ctx.TempDirectory, "PE-336.xlsx"), asPdf: false);
        string pedPdf = await ctx.App.ExportPedidoAsync("PE-336", Path.Combine(ctx.TempDirectory, "PE-336.pdf"), asPdf: true);
        string infXlsx = await ctx.App.ExportInformeProformasAsync(Path.Combine(ctx.TempDirectory, "inf_desc.xlsx"), null, null, null, null, null, false, "Desc", asPdf: false);
        string infPdf = await ctx.App.ExportInformeProformasAsync(Path.Combine(ctx.TempDirectory, "inf_desc.pdf"), null, null, null, null, null, false, "Desc", asPdf: true);

        AssertValidExcel(pedXlsx);
        AssertValidPdf(pedPdf);
        AssertValidExcel(infXlsx);
        AssertValidPdf(infPdf);
    }

    [Fact]
    public async Task DashboardResumenKpisModernizadosPorPlantaMesAnioProveedorYTramiteFuncionan()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "KPI-100",
            CodProveedor = "KP-1",
            Descripcion = "REPUESTO KPI DASHBOARD"
        });

        DateTime today = DateTime.Today;
        DateOnly thisMonth = DateOnly.FromDateTime(today);
        DateOnly earlierThisYear = today.Month > 1
            ? new DateOnly(today.Year, 1, 10)
            : new DateOnly(today.Year, 1, 1);

        // 2 de AMUTEC (1 PE este mes Urgente con SAP + 1 TE mes/año Inmediata sin SAP) y 1 de EREMA (PE Repuesto sin SAP)
        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-KPI-1",
            Planta = PlantaCodigo.PE,
            FechaPedido = thisMonth,
            AsuntoProveedor = "AMUTEC",
            Tramite = TipoTramite.InstalacionInmediataUrgente,
            MonedaPrincipal = MonedaCodigo.USD,
            TasaClp = 900m,
            NumeroPedidoSap = "45000123",
            Detalles = [new DetallePedido { Posicion = 1, IdItem = item.IdItem, CodSap = item.CodSap, CodProveedor = item.CodProveedor, Descripcion = item.Descripcion, Cantidad = 2m, CostoUnitario = 100m, Moneda = MonedaCodigo.USD, Proforma = "PF-A1", PathProforma = @"C:\Temp\a.pdf" }]
        }, esNuevo: true);

        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "TE-KPI-2",
            Planta = PlantaCodigo.TE,
            FechaPedido = earlierThisYear,
            AsuntoProveedor = "AMUTEC",
            Tramite = TipoTramite.InstalacionInmediata,
            MonedaPrincipal = MonedaCodigo.USD,
            TasaClp = 900m,
            Detalles = [new DetallePedido { Posicion = 1, IdItem = item.IdItem, CodSap = item.CodSap, CodProveedor = item.CodProveedor, Descripcion = item.Descripcion, Cantidad = 1m, CostoUnitario = 200m, Moneda = MonedaCodigo.USD, Proforma = "PF-A2" }]
        }, esNuevo: true);

        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-KPI-3",
            Planta = PlantaCodigo.PE,
            FechaPedido = thisMonth,
            AsuntoProveedor = "EREMA",
            Tramite = TipoTramite.Repuesto,
            MonedaPrincipal = MonedaCodigo.USD,
            TasaClp = 900m,
            Detalles = [new DetallePedido { Posicion = 1, IdItem = item.IdItem, CodSap = item.CodSap, CodProveedor = item.CodProveedor, Descripcion = item.Descripcion, Cantidad = 1m, CostoUnitario = 50m, Moneda = MonedaCodigo.USD }]
        }, esNuevo: true);

        DashboardResumen dash = await ctx.App.GetDashboardResumenAsync();
        Assert.Equal(3, dash.TotalPedidosActivos);
        Assert.Equal(2, dash.PedidosMesPe);
        Assert.Equal(today.Month == 1 ? 1 : 0, dash.PedidosMesTe);
        Assert.Equal(2, dash.PedidosAnioPe);
        Assert.Equal(1, dash.PedidosAnioTe);
        Assert.Equal("AMUTEC", dash.TopProveedorNombre);
        Assert.Equal(2, dash.TopProveedorSolicitudes);
        Assert.Equal(1, dash.TramiteRepuesto);
        Assert.Equal(1, dash.TramiteInstalacionInmediata);
        Assert.Equal(1, dash.TramiteInstalacionInmediataUrgente);
        Assert.Equal(2, dash.TotalProformasDistintas);
        Assert.Equal(1, dash.ProformasConArchivo);
        Assert.Equal(2, dash.PedidosSinSap);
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
