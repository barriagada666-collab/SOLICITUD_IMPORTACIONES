using System.Text;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.ValueObjects;
using SolicitudImportaciones.Infrastructure.Import;
using SolicitudImportaciones.Tests.Helpers;
using Xunit;

namespace SolicitudImportaciones.Tests.Integration;

public sealed class AuditRegressionRepositoryAndImportTests
{
    [Fact]
    public async Task ApplyMdbBatchAsyncReimportacionNoEliminaHijosPorCascadeYPreservaPedidoProforma()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        RepuestoItem item = new()
        {
            IdItem = 10,
            CodSap = "10010010",
            CodProveedor = "PROV-10",
            Descripcion = "RODAMIENTO SKF ORIGINAL"
        };
        GrupoItem grupo = new() { IdGrupo = 5, Nombre = "EMBAPLAST" };
        DestinoItem destino = new() { IdDestino = 7, Nombre = "MAQUINA TEST" };
        PedidoImportacion pedido = new()
        {
            IdPedido = "PE-5001",
            Planta = PlantaCodigo.PE,
            FechaPedido = new DateOnly(2026, 5, 10),
            EstadoPedido = EstadoPedido.Activo,
            Tramite = TipoTramite.Repuesto,
            AsuntoProveedor = "SKF S.A.",
            MonedaPrincipal = MonedaCodigo.USD,
            TasaClp = 950m,
            Detalles =
            [
                new DetallePedido
                {
                    IdItem = 10,
                    Posicion = 1,
                    CodSap = "10010010",
                    CodProveedor = "PROV-10",
                    Descripcion = "RODAMIENTO SKF ORIGINAL",
                    Cantidad = 5m,
                    CostoUnitario = 100m,
                    Moneda = MonedaCodigo.USD,
                    Proforma = "PF-01",
                    PathProforma = @"C:\docs\pf01.pdf"
                }
            ]
        };
        pedido.ProformasAdicionales.Add(("PF-EXTRA", @"C:\docs\pf_extra.pdf"));

        RecepcionItem rec = new()
        {
            IdPedido = "PE-5001",
            IdItem = 10,
            NumeroIngreso = 1,
            FechaIngreso = new DateOnly(2026, 5, 15),
            Cantidad = 2m,
            Usuario = "bodeguero",
            Observacion = "GUIA-777"
        };

        await ctx.Repository.ApplyMdbBatchAsync(
            [item],
            [grupo],
            [(5, 10, "10010010")],
            [destino],
            [(10, 7)],
            [],
            [],
            [],
            [],
            [pedido],
            [rec],
            0,
            [],
            "test1.mdb",
            "barriagada");

        // Segunda importación con descripción actualizada (antes INSERT OR REPLACE disparaba ON DELETE CASCADE)
        item.Descripcion = "RODAMIENTO SKF ACTUALIZADO";
        await ctx.Repository.ApplyMdbBatchAsync(
            [item],
            [grupo],
            [(5, 10, "10010010")],
            [destino],
            [(10, 7)],
            [],
            [],
            [],
            [],
            [pedido],
            [rec],
            0,
            [],
            "test2.mdb",
            "barriagada");

        IReadOnlyList<RecepcionItem> recepciones = await ctx.Repository.GetRecepcionesItemAsync("PE-5001", 10);
        RecepcionItem recRow = Assert.Single(recepciones);
        Assert.Equal("bodeguero", recRow.Usuario);
        Assert.Equal("GUIA-777", recRow.Observacion);

        IReadOnlyList<DestinoItem> dests = await ctx.Repository.GetDestinosPorItemAsync(10);
        Assert.Single(dests);

        PedidoImportacion? reloaded = await ctx.Repository.GetPedidoCompletoAsync("PE-5001");
        Assert.NotNull(reloaded);
        Assert.Contains(reloaded.ProformasAdicionales, p => p.Proforma == "PF-EXTRA" && p.PathProforma == @"C:\docs\pf_extra.pdf");
    }

    [Fact]
    public async Task RecepcionesMismoItemDosLineasAsignaFifoYSumaPendientesSinDuplicar()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "10077777",
            CodProveedor = "FIFO-01",
            Descripcion = "SELLO DOBLE LINEA"
        });

        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-FIFO-1",
            Planta = PlantaCodigo.PE,
            FechaPedido = new DateOnly(2026, 6, 1),
            AsuntoProveedor = "PROVEEDOR FIFO",
            MonedaPrincipal = MonedaCodigo.USD,
            TasaClp = 900m,
            Detalles =
            [
                new DetallePedido { IdItem = item.IdItem, Posicion = 1, CodSap = item.CodSap, Descripcion = item.Descripcion, Cantidad = 3m, CostoUnitario = 10m, Moneda = MonedaCodigo.USD },
                new DetallePedido { IdItem = item.IdItem, Posicion = 2, CodSap = item.CodSap, Descripcion = item.Descripcion, Cantidad = 2m, CostoUnitario = 12m, Moneda = MonedaCodigo.USD }
            ]
        }, esNuevo: true);

        await ctx.App.RegisterRecepcionAsync(new RecepcionItem
        {
            IdPedido = "PE-FIFO-1",
            IdItem = item.IdItem,
            FechaIngreso = new DateOnly(2026, 6, 5),
            Cantidad = 4m,
            Observacion = "Ingreso parcial FIFO"
        });

        PedidoImportacion? full = await ctx.App.GetPedidoCompletoAsync("PE-FIFO-1");
        Assert.NotNull(full);
        Assert.Equal(2, full.Detalles.Count);
        Assert.Equal(3m, full.Detalles[0].CantidadRecibida);
        Assert.Equal(EstadoRecepcion.Recibido, full.Detalles[0].EstadoRecepcion);
        Assert.Equal(1m, full.Detalles[1].CantidadRecibida);
        Assert.Equal(EstadoRecepcion.Parcial, full.Detalles[1].EstadoRecepcion);

        IReadOnlyList<ItemPendienteDetalle> pendItem = await ctx.App.GetPedidosPendientesPorItemAsync(item.IdItem);
        ItemPendienteDetalle p = Assert.Single(pendItem);
        Assert.Equal(5m, p.CantidadSolicitada);
        Assert.Equal(4m, p.CantidadRecibida);
        Assert.Equal(1m, p.CantidadPendiente);

        IReadOnlyList<ItemPendienteDetalle> todos = await ctx.Repository.GetTodosPendientesParaInformeAsync();
        ItemPendienteDetalle inf = Assert.Single(todos, x => x.IdPedido == "PE-FIFO-1");
        Assert.Equal(1m, inf.CantidadPendiente);
    }

    [Fact]
    public async Task SapStockExcelReaderCsvConComillasYWindows1252PreservaCampos()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string csvPath = Path.Combine(Path.GetTempPath(), $"p020_win1252_{Guid.NewGuid():N}.csv");
        try
        {
            Encoding win1252 = Encoding.GetEncoding(1252);
            string content =
                "Usuario SAP;USUARIO.PE;;Fecha;06.12.2026\r\n" +
                "Material;Código Proveedor;Texto breve de material;Stock mínimo;Stock máximo;Libre utilización;Observación\r\n" +
                "\"100555\";\"PROV;01\";\"VÁLVULA; ACERO INOXIDABLE Ñ\";10;20;3;\"URGENTE MAÑANA\"\r\n";
            await File.WriteAllTextAsync(csvPath, content, win1252);

            SapStockExcelReader reader = new();
            SapImportPreview preview = await reader.ParseSapFileAsync(csvPath);

            Assert.Equal("USUARIO.PE", preview.UsuarioSap);
            ItemConsultaStock row = Assert.Single(preview.Filas);
            Assert.Equal("100555", row.CodSap);
            Assert.Equal("PROV;01", row.CodProveedor);
            Assert.Equal("VÁLVULA; ACERO INOXIDABLE Ñ", row.Descripcion);
            Assert.Equal("URGENTE MAÑANA", row.Observacion);
            Assert.Equal(10m, row.StockMinimo);
            Assert.Equal(20m, row.StockMaximo);
            Assert.Equal(3m, row.StockLibre);
        }
        finally
        {
            if (File.Exists(csvPath)) File.Delete(csvPath);
        }
    }

    [Fact]
    public async Task SavePedidoAsyncDescuentoNegativoRechazoColisionYDuplicacionAtomicaFuncionan()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "10088811",
            CodProveedor = "DESC-01",
            Descripcion = "BOMBA NEUMATICA"
        });

        PedidoImportacion saved = await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-CONC-1",
            Planta = PlantaCodigo.PE,
            FechaPedido = new DateOnly(2026, 6, 10),
            AsuntoProveedor = "PROVEEDOR DESCUENTO",
            MonedaPrincipal = MonedaCodigo.EURO,
            DescCostoA1 = "Descuento comercial",
            ValorCostoA1 = -150m,
            TasaClp = 1000m,
            Detalles =
            [
                new DetallePedido { IdItem = item.IdItem, Posicion = 1, CodSap = item.CodSap, Descripcion = item.Descripcion, Cantidad = 2m, CostoUnitario = 500m, Moneda = MonedaCodigo.EURO }
            ]
        }, esNuevo: true);

        Assert.Equal(850m, saved.Total);
        Assert.Equal(850000m, saved.TotalPesos);

        PedidoImportacion? reloaded = await ctx.App.GetPedidoCompletoAsync("PE-CONC-1");
        Assert.NotNull(reloaded);
        Assert.Equal(-150m, reloaded.ValorCostoA1);
        Assert.Equal(850m, reloaded.Total);

        // Inserción concurrente con mismo ID explícito y esNuevo: true no debe sobrescribir
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ctx.App.SavePedidoAsync(new PedidoImportacion
            {
                IdPedido = "PE-CONC-1",
                Planta = PlantaCodigo.PE,
                FechaPedido = new DateOnly(2026, 6, 10),
                AsuntoProveedor = "SOBRESCRITURA BLOQUEADA",
                Detalles = [new DetallePedido { IdItem = item.IdItem, Posicion = 1, CodSap = item.CodSap, Cantidad = 1m, CostoUnitario = 10m }]
            }, esNuevo: true));

        // Duplicación paralela asigna IDs secuenciales distintos
        Task<PedidoImportacion> d1 = ctx.App.DuplicatePedidoAsync("PE-CONC-1");
        Task<PedidoImportacion> d2 = ctx.App.DuplicatePedidoAsync("PE-CONC-1");
        PedidoImportacion[] dupResults = await Task.WhenAll(d1, d2);
        Assert.NotEqual(dupResults[0].IdPedido, dupResults[1].IdPedido);

        // Filtrado case-insensitive y sin tildes funciona sobre columna COLLATE NOCASE
        IReadOnlyList<PedidoImportacion> found = await ctx.App.GetPedidosFiltradosAsync(
            PlantaCodigo.PE,
            null,
            null,
            null,
            null,
            "descuento");
        Assert.Contains(found, p => p.IdPedido == "PE-CONC-1");
    }
}
