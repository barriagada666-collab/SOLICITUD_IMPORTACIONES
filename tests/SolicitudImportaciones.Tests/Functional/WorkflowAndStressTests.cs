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
}
