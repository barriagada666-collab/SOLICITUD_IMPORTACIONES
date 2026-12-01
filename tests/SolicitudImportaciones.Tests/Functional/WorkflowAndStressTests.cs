using System.Diagnostics;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Tests.Helpers;
using Xunit;

namespace SolicitudImportaciones.Tests.Functional;

public sealed class WorkflowAndStressTests
{
    [Fact]
    public async Task FlujoCompletoSapCotizacionPedidoTeAnulacionYDashboard()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        // Importar CSV SAP P020
        string csvPath = Path.Combine(ctx.TempDirectory, "sap_p020.csv");
        File.WriteAllLines(csvPath,
        [
            "Material;CodProveedor;Descripcion;Min;Max;Libre",
            "88001122;SIEMENS-3RT;CONTACTOR TRIPOLAR 24VDC;5;15;1",
            "88001123;OMRON-E3Z;FOTOCELULA REFLECTIVA;3;10;0"
        ]);

        int idConsulta = await ctx.App.ImportSapFileAsync(csvPath);
        IReadOnlyList<ItemConsultaStock> filas = await ctx.App.GetItemsConsultaAsync(idConsulta);
        Assert.Equal(2, filas.Count);

        // Generar pedido TE
        string nextTe = await ctx.App.GetNextPedidoIdAsync(PlantaCodigo.TE);
        Assert.StartsWith("TE-", nextTe, StringComparison.Ordinal);

        PedidoImportacion pedidoTe = new()
        {
            IdPedido = nextTe,
            Planta = PlantaCodigo.TE,
            FechaPedido = DateOnly.FromDateTime(DateTime.Today),
            Tramite = TipoTramite.InstalacionInmediata,
            AsuntoProveedor = "SIEMENS AG",
            TasaClp = 1000m,
            Detalles =
            [
                new DetallePedido
                {
                    IdItem = filas[0].IdItem,
                    Posicion = 1,
                    CodSap = filas[0].CodSap,
                    CodProveedor = filas[0].CodProveedor,
                    Descripcion = filas[0].Descripcion,
                    Cantidad = 6m,
                    CostoUnitario = 85m,
                    Moneda = MonedaCodigo.EURO
                }
            ]
        };

        await ctx.App.SavePedidoAsync(pedidoTe, esNuevo: true);
        await ctx.App.UpdateNumeroPedidoSapAsync(nextTe, "4500987654");

        // Verificar pendientes de ítem
        IReadOnlyList<ItemPendienteDetalle> pend = await ctx.App.GetPedidosPendientesPorItemAsync(filas[0].IdItem);
        Assert.Single(pend);
        Assert.Equal("4500987654", pend[0].NumeroPedidoSap);
        Assert.Equal(6m, pend[0].CantidadPendiente);

        // Anular pedido TE -> pendientes pasan a 0 y Dashboard actualiza contadores
        await ctx.App.AnularPedidoAsync(nextTe);
        DashboardResumen dash = await ctx.App.GetDashboardResumenAsync();
        Assert.Equal(1, dash.PedidosAnulados);
        Assert.Equal(0, dash.LineasPendientes);

        // Pedido sin recepciones sí permite eliminación física controlada
        await ctx.App.DeletePedidoControladoAsync(nextTe);
        Assert.Null(await ctx.App.GetPedidoCompletoAsync(nextTe));
    }

    [Fact]
    public async Task StressTestConcurrenciaSqliteWalCon1500ItemsYConsultasParalelas()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        // Carga masiva de 1,500 repuestos en lote mediante ApplyMdbBatchAsync simulado
        List<RepuestoItem> batchItems = new(1500);
        for (int i = 1; i <= 1500; i++)
        {
            batchItems.Add(new RepuestoItem
            {
                IdItem = i,
                CodSap = $"100{i:00000}",
                CodProveedor = $"PRV-{i:0000}",
                Descripcion = $"REPUESTO STRESS CONCURRENCIA #{i}",
                DiasStockUnidad = 1.5m,
                DiasEntrega = 15m,
                Prioridad = i % 5
            });
        }

        MdbMigrationSummary res = await ctx.Repository.ApplyMdbBatchAsync(
            batchItems,
            [new GrupoItem { IdGrupo = 1, Nombre = "STRESS" }],
            [(1, 1, batchItems[0].CodSap)],
            [new DestinoItem { IdDestino = 1, Nombre = "MAQUINA TEST" }],
            [(1, 1)],
            [],
            [],
            [],
            [],
            [],
            [],
            0,
            [],
            "STRESS_IN_MEMORY",
            "barriagada");

        Assert.Equal(1500, res.ItemsImportados);

        Stopwatch sw = Stopwatch.StartNew();
        Task[] readers = Enumerable.Range(0, 30).Select(async idx =>
        {
            IReadOnlyList<RepuestoItem> found = await ctx.App.SearchItemsAsync(CampoBusquedaItem.CodSap, $"100{(idx % 9) + 1}", 100);
            Assert.NotEmpty(found);
        }).ToArray();

        await Task.WhenAll(readers);
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 10_000, $"Las 30 consultas concurrentes tardaron demasiado: {sw.ElapsedMilliseconds}ms");
        Assert.Equal("ok", await ctx.App.QuickCheckAsync());
    }

    [Fact]
    public async Task BenchmarkRendimientoConsultasDashboardModeracionYExportacion()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        List<RepuestoItem> batchItems = new(1500);
        List<ItemConsultaStock> stockRows = new(1500);
        for (int i = 1; i <= 1500; i++)
        {
            string sap = $"300{i:00000}";
            batchItems.Add(new RepuestoItem
            {
                IdItem = i,
                CodSap = sap,
                CodProveedor = $"BMK-{i:0000}",
                Descripcion = $"REPUESTO BENCHMARK #{i}",
                DiasStockUnidad = 2m,
                DiasEntrega = 20m,
                Prioridad = (i % 3) + 1
            });
            stockRows.Add(new ItemConsultaStock
            {
                IdConsulta = 1,
                IdItem = i,
                CodSap = sap,
                CodProveedor = $"BMK-{i:0000}",
                Descripcion = $"REPUESTO BENCHMARK #{i}",
                StockMinimo = 10m,
                StockMaximo = 30m,
                StockLibre = i % 15,
                CantidadSolicitar = i % 15 < 10 ? 10m - (i % 15) : 0m
            });
        }

        List<PedidoImportacion> pedidos = new(120);
        DateOnly baseDate = DateOnly.FromDateTime(DateTime.Today);
        for (int i = 1; i <= 120; i++)
        {
            PlantaCodigo pl = i % 2 == 0 ? PlantaCodigo.TE : PlantaCodigo.PE;
            string idPed = $"{pl}-8{i:000}";
            RepuestoItem it = batchItems[i - 1];
            pedidos.Add(new PedidoImportacion
            {
                IdPedido = idPed,
                Planta = pl,
                FechaPedido = baseDate.AddDays(-(i % 45)),
                Tramite = TipoTramite.Repuesto,
                AsuntoProveedor = $"PROVEEDOR BENCHMARK {i}",
                EstadoPedido = i % 10 == 0 ? EstadoPedido.Anulado : EstadoPedido.Activo,
                NumeroPedidoSap = $"4508{i:00000}",
                MonedaPrincipal = MonedaCodigo.EURO,
                Subtotal = 250m,
                Total = 250m,
                TasaClp = 980m,
                TotalPesos = 245000m,
                Detalles =
                [
                    new DetallePedido
                    {
                        IdPedido = idPed,
                        IdItem = it.IdItem,
                        Posicion = 1,
                        CodSap = it.CodSap,
                        CodProveedor = it.CodProveedor,
                        Descripcion = it.Descripcion,
                        Cantidad = 5m,
                        CostoUnitario = 50m,
                        Moneda = MonedaCodigo.EURO
                    }
                ]
            });
        }

        await ctx.Repository.ApplyMdbBatchAsync(
            batchItems,
            [],
            [],
            [],
            [],
            [],
            [new ConsultaStockSap { IdConsulta = 1, FechaConsulta = baseDate, UsuarioSap = "BARRIAGADA" }],
            stockRows,
            [],
            pedidos,
            [],
            0,
            [],
            "BENCHMARK",
            "barriagada");

        Stopwatch sw = Stopwatch.StartNew();
        DashboardResumen dash = await ctx.App.GetDashboardResumenAsync();
        long dashMs = sw.ElapsedMilliseconds;
        Assert.Equal(1500, dash.TotalItemsMaestro);
        Assert.True(dash.PedidosRecientes.Count <= 12);
        Assert.True(dashMs < 2000, $"Dashboard lento: {dashMs} ms");

        sw.Restart();
        IReadOnlyList<PedidoImportacion> filtered = await ctx.App.GetPedidosFiltradosAsync(PlantaCodigo.PE, null, null, null, null, "PROVEEDOR BENCHMARK 1");
        long filterMs = sw.ElapsedMilliseconds;
        Assert.NotEmpty(filtered);
        Assert.True(filterMs < 1500, $"Filtro SQLite PE lento: {filterMs} ms");

        sw.Restart();
        IReadOnlyList<ItemConsultaStock> sapRows = await ctx.App.GetItemsConsultaAsync(1);
        long sapMs = sw.ElapsedMilliseconds;
        Assert.Equal(1500, sapRows.Count);
        Assert.True(sapMs < 1500, $"Join SAP P020 lento: {sapMs} ms");

        sw.Restart();
        string xl = await ctx.App.ExportInformePedidosAsync(null, null, null, null, null, null, "Benchmark 120", Path.Combine(ctx.TempDirectory, "bench.xlsx"), asPdf: false);
        string pdf = await ctx.App.ExportInformePedidosAsync(null, null, null, null, null, null, "Benchmark 120", Path.Combine(ctx.TempDirectory, "bench.pdf"), asPdf: true);
        long exportMs = sw.ElapsedMilliseconds;
        Assert.True(File.Exists(xl) && File.Exists(pdf));
        Assert.True(exportMs < 10_000, $"Exportación combinada XLSX+PDF lenta: {exportMs} ms");
    }
}
