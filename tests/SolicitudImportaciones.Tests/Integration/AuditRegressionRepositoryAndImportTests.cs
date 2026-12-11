using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Infrastructure.Migration;
using SolicitudImportaciones.Tests.Helpers;
using Xunit;

namespace SolicitudImportaciones.Tests.Integration;

public sealed class AuditRegressionRepositoryAndImportTests
{
    [Fact]
    public async Task ImportFromMdbAsyncRejectsFilesWithoutCoreTablesAndRecordsFailedAttempt()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        string mdbPath = Path.Combine(ctx.TempDirectory, "synthetic-invalid.mdb");
        await File.WriteAllBytesAsync(mdbPath, []);

        Dictionary<string, List<Dictionary<string, object?>>> tables = new(StringComparer.OrdinalIgnoreCase)
        {
            ["UNRELATED_TABLE"] = []
        };
        MdbMigrationService migration = new(
            ctx.Repository,
            (_, _, _) => Task.FromResult((tables, "synthetic-fixture")));

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => migration.ImportFromMdbAsync(mdbPath, "test"));
        Assert.Contains("tablas esenciales", error.Message, StringComparison.OrdinalIgnoreCase);
        ImportHistoryEntry failed = Assert.Single(await ctx.Repository.GetImportHistoryAsync());
        Assert.Equal("FALLIDA", failed.Estado);
        Assert.Equal(0, failed.ImportadosNuevos);
        Assert.Contains("tablas esenciales", failed.Observacion, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ImportFromMdbAsyncRecordsProviderFailureWithoutWritingBusinessRows()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        string mdbPath = Path.Combine(ctx.TempDirectory, "synthetic-provider-error.mdb");
        await File.WriteAllBytesAsync(mdbPath, []);
        MdbMigrationService migration = new(
            ctx.Repository,
            (_, _, _) => throw new InvalidOperationException("OLE DB x86: ISAM no instalable; ACE.OLEDB.16.0 no registrado."));

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => migration.ImportFromMdbAsync(mdbPath, "test"));
        Assert.Contains("ACE.OLEDB.16.0", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Detalle técnico guardado en:", error.Message, StringComparison.Ordinal);
        ImportHistoryEntry failed = Assert.Single(await ctx.Repository.GetImportHistoryAsync());
        Assert.Equal("FALLIDA", failed.Estado);
        Assert.Equal(0, failed.LeidosOrigen);
        Assert.Empty(await ctx.Repository.SearchItemsAsync(CampoBusquedaItem.CodSap, "SYN-", 10));
    }

    [Fact]
    public async Task ImportFromMdbAsyncMapsAndPersistsSyntheticAccessTables()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        string mdbPath = Path.Combine(ctx.TempDirectory, "synthetic-valid.mdb");
        await File.WriteAllBytesAsync(mdbPath, []);
        Dictionary<string, List<Dictionary<string, object?>>> tables = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ITEM"] =
            [
                new() { ["ID_ITEM"] = 7, ["COD_SAP"] = "SYN-007", ["COD_PROVEEDOR"] = "V-007", ["DESC_ITEM"] = "ITEM SINTETICO", ["D_STOCK_UNIDAD"] = 2m, ["DIAS_ENTREGA"] = 3m, ["PRIORIDAD_ITEM"] = 1 }
            ],
            ["COSTOS_ITEM"] =
            [
                new() { ["ID_ITEM"] = 7, ["ID_COSTO"] = 1, ["COD_SAP"] = "SYN-007", ["FECHA"] = new DateTime(2026, 1, 2), ["MONEDA"] = "USD", ["COSTO_ITEM"] = 5m }
            ],
            ["GRUPOS"] =
            [
                new() { ["ID_GRUPO"] = 4, ["DESC_GRUPO"] = "GRUPO SINTETICO" }
            ],
            ["GRUPOS_ITEM"] =
            [
                new() { ["ID_GRUPO"] = 4, ["ID_ITEM"] = 7, ["COD_SAP"] = "SYN-007" }
            ],
            ["DESTINO_ITEM"] =
            [
                new() { ["ID_DESTINO"] = 3, ["DESC_DESTINO"] = "DESTINO SINTETICO" }
            ],
            ["DESTINOS_ITEM"] =
            [
                new() { ["ID_ITEM"] = 7, ["ID_DESTINO"] = 3 }
            ],
            ["COTIZACIONES"] =
            [
                new() { ["ID_COTIZACION"] = 2, ["FECHA_COTIZACION"] = new DateTime(2026, 1, 3), ["PROVEEDOR"] = "PROVEEDOR SINTETICO" }
            ],
            ["DETALLE_COTIZACION"] =
            [
                new() { ["ID_COTIZACION"] = 2, ["ID_ITEM"] = 7, ["COD_SAP"] = "SYN-007", ["COD_PROVEEDOR"] = "V-007", ["DESC_ITEM"] = "ITEM SINTETICO", ["CANTIDAD"] = 2m }
            ],
            ["PEDIDOS"] =
            [
                new() { ["ID_PEDIDO"] = "PE-SYNTH-1", ["PLANTA"] = "PE", ["FECHA_PEDIDO"] = new DateTime(2026, 2, 1), ["ESTADO_PEDIDO"] = "Activo", ["TRAMITE_PEDIDO"] = "Repuesto", ["ASUNTO_PEDIDO"] = "PEDIDO SINTETICO", ["SUBTOTAL"] = 10m, ["TOTAL"] = 10m, ["USD_CLP_OBSERVADO"] = 900m, ["TOTAL_PESOS"] = 9000m }
            ],
            ["DETALLE_PEDIDO"] =
            [
                new() { ["ID_PEDIDO"] = "PE-SYNTH-1", ["ID_ITEM"] = 7, ["POSICION"] = 1, ["CANTIDAD"] = 2m, ["COSTO_ITEM"] = 5m, ["MONEDA"] = "USD", ["ESTADO_RECEPCION"] = "Pendiente", ["PROFORMA"] = "PF-SYN-1", ["PATH_PROFORMA"] = "synthetic.pdf" }
            ],
            ["ITEM_RECIBIDOS"] =
            [
                new() { ["ID_PEDIDO"] = "PE-SYNTH-1", ["ID_ITEM"] = 7, ["N_INGRESO"] = 1, ["FECHA_INGRESO"] = new DateTime(2026, 2, 2), ["CANTIDAD"] = 1m, ["OBSERVACION"] = "INGRESO SINTETICO", ["USUARIO"] = "TEST" }
            ],
            ["PEDIDO_PROFORMA"] =
            [
                new() { ["ID_PEDIDO"] = "PE-SYNTH-1", ["PROFORMA"] = "PF-SYN-2", ["PATH_PROFORMA"] = "synthetic-2.pdf" }
            ]
        };
        foreach (List<Dictionary<string, object?>> rows in tables.Values)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i] = new Dictionary<string, object?>(rows[i], StringComparer.OrdinalIgnoreCase);
            }
        }

        MdbMigrationService migration = new(
            ctx.Repository,
            (_, _, _) => Task.FromResult((tables, "synthetic-fixture")));

        MdbMigrationSummary summary = await migration.ImportFromMdbAsync(mdbPath, "test");

        Assert.Equal(1, summary.ItemsImportados);
        Assert.Equal(1, summary.GruposImportados);
        Assert.Equal(1, summary.DestinosImportados);
        Assert.Equal(1, summary.CostosImportados);
        Assert.Equal(1, summary.CotizacionesImportadas);
        Assert.Equal(1, summary.PedidosImportados);
        Assert.Equal(1, summary.DetallesPedidoImportados);
        Assert.Equal(1, summary.RecepcionesImportadas);
        Assert.Equal(12, summary.FilasLeidasOrigen);
        Assert.Equal(12, summary.FilasImportadas);
        Assert.Equal(0, summary.FilasOmitidas);
        Assert.Empty(summary.Advertencias);
        ImportHistoryEntry successful = Assert.Single(await ctx.Repository.GetImportHistoryAsync());
        Assert.Equal(12, successful.LeidosOrigen);
        Assert.Equal(12, successful.ImportadosNuevos);
        Assert.Equal(0, successful.Omitidos);

        RepuestoItem? item = await ctx.Repository.GetItemByIdAsync(7);
        Assert.Equal("SYN-007", item?.CodSap);
        Assert.Contains(await ctx.Repository.GetGruposAsync(), group => group.Nombre == "GRUPO SINTETICO");
        Assert.Single(await ctx.Repository.GetDestinosPorItemAsync(7));
        Assert.Single(await ctx.Repository.GetCostosPorItemAsync(7));

        Cotizacion? quote = await ctx.Repository.GetCotizacionCompletaAsync(2);
        Assert.NotNull(quote);
        Assert.Equal("PROVEEDOR SINTETICO", quote.Proveedor);
        Assert.Single(quote.Detalles);

        PedidoImportacion? order = await ctx.Repository.GetPedidoCompletoAsync("PE-SYNTH-1");
        Assert.NotNull(order);
        Assert.Equal(2, order.ProformasAdicionales.Count);
        Assert.Equal(2m, order.Detalles.Single().Cantidad);
        Assert.Single(await ctx.Repository.GetRecepcionesItemAsync("PE-SYNTH-1", 7));
    }

    [Fact]
    public async Task ImportFromMdbAsyncCountsOrphanRowsAsOmittedInsteadOfReportingZero()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        string mdbPath = Path.Combine(ctx.TempDirectory, "synthetic-orphan.mdb");
        await File.WriteAllBytesAsync(mdbPath, []);
        Dictionary<string, List<Dictionary<string, object?>>> tables = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ITEM"] = [],
            ["PEDIDOS"] = [],
            ["DETALLE_PEDIDO"] =
            [
                new() { ["ID_PEDIDO"] = "PE-MISSING", ["ID_ITEM"] = 404, ["POSICION"] = 1 }
            ]
        };
        MdbMigrationService migration = new(
            ctx.Repository,
            (_, _, _) => Task.FromResult((tables, "synthetic-fixture")));

        MdbMigrationSummary result = await migration.ImportFromMdbAsync(mdbPath, "test");

        Assert.Equal(1, result.AnomaliasCorregidas);
        Assert.Equal(1, result.FilasLeidasOrigen);
        Assert.Equal(0, result.FilasImportadas);
        Assert.Equal(1, result.FilasOmitidas);
        Assert.Contains(
            result.Advertencias,
            warning => warning.Contains("1 líneas huérfanas en DETALLE_PEDIDO", StringComparison.Ordinal));
        ImportHistoryEntry successful = Assert.Single(await ctx.Repository.GetImportHistoryAsync());
        Assert.Equal("COMPLETADA", successful.Estado);
        Assert.Equal(1, successful.LeidosOrigen);
        Assert.Equal(0, successful.ImportadosNuevos);
        Assert.Equal(1, successful.Omitidos);
    }

    [Fact]
    public async Task ImportFromMdbAsyncReportsReadOnlySnapshotRowsAsOmitted()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        string mdbPath = Path.Combine(ctx.TempDirectory, "synthetic-snapshots.mdb");
        await File.WriteAllBytesAsync(mdbPath, []);
        Dictionary<string, List<Dictionary<string, object?>>> tables = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ITEM"] = [],
            ["PEDIDOS"] = [],
            ["DETALLE_PEDIDO"] = [],
            ["CONSULTAS_STOCK_ITEM"] =
            [
                new() { ["ID_CONSULTA"] = 1 }
            ],
            ["ITEMS_CONSULTA"] =
            [
                new() { ["ID_ITEM"] = 7 }
            ]
        };
        MdbMigrationService migration = new(
            ctx.Repository,
            (_, _, _) => Task.FromResult((tables, "synthetic-fixture")));

        MdbMigrationSummary result = await migration.ImportFromMdbAsync(mdbPath, "test");

        Assert.Equal(2, result.FilasLeidasOrigen);
        Assert.Equal(0, result.FilasImportadas);
        Assert.Equal(2, result.FilasOmitidas);
        Assert.Contains(
            result.Advertencias,
            warning => warning.Contains("2 filas de CONSULTAS_STOCK_ITEM/ITEMS_CONSULTA", StringComparison.Ordinal));
        ImportHistoryEntry successful = Assert.Single(await ctx.Repository.GetImportHistoryAsync());
        Assert.Equal("COMPLETADA", successful.Estado);
        Assert.Equal(2, successful.LeidosOrigen);
        Assert.Equal(2, successful.Omitidos);
    }

    [Fact]
    public async Task ImportFromMdbAsyncRollsBackSqliteBatchAndRecordsFailure()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        string mdbPath = Path.Combine(ctx.TempDirectory, "synthetic-sqlite-failure.mdb");
        await File.WriteAllBytesAsync(mdbPath, []);
        await using (Microsoft.Data.Sqlite.SqliteConnection connection = new($"Data Source={ctx.DatabasePath}"))
        {
            await connection.OpenAsync();
            await using Microsoft.Data.Sqlite.SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                CREATE TRIGGER fail_synthetic_order
                BEFORE INSERT ON pedidos
                BEGIN
                    SELECT RAISE(ABORT, 'synthetic SQLite failure');
                END;
                """;
            await command.ExecuteNonQueryAsync();
        }

        Dictionary<string, List<Dictionary<string, object?>>> tables = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ITEM"] =
            [
                new() { ["ID_ITEM"] = 707, ["COD_SAP"] = "SYN-ROLLBACK", ["DESC_ITEM"] = "ITEM DE PRUEBA" }
            ],
            ["PEDIDOS"] =
            [
                new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["ID_PEDIDO"] = "PE-ROLLBACK",
                    ["PLANTA"] = "PE",
                    ["ASUNTO_PEDIDO"] = "PRUEBA"
                }
            ],
            ["DETALLE_PEDIDO"] = []
        };
        MdbMigrationService migration = new(
            ctx.Repository,
            (_, _, _) => Task.FromResult((tables, "synthetic-fixture")));

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => migration.ImportFromMdbAsync(mdbPath, "test"));

        Assert.Contains("transacción completa se revirtió", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(await ctx.Repository.GetItemByIdAsync(707));
        ImportHistoryEntry failed = Assert.Single(await ctx.Repository.GetImportHistoryAsync());
        Assert.Equal("FALLIDA", failed.Estado);
        Assert.Equal(2, failed.LeidosOrigen);
        Assert.Equal(0, failed.ImportadosNuevos);
    }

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
    }

    [Fact]
    public async Task InformesYModeracionFiltroFechasPrimerDiaMesHastaHoyFunciona()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "100555",
            CodProveedor = "PROV-01",
            Descripcion = "VÁLVULA ACERO INOXIDABLE"
        });

        DateOnly hoy = DateOnly.FromDateTime(DateTime.Today);
        DateOnly primerDiaMes = new(hoy.Year, hoy.Month, 1);
        DateOnly mesAnterior = primerDiaMes.AddDays(-5);

        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-MES-ANT",
            Planta = PlantaCodigo.PE,
            FechaPedido = mesAnterior,
            AsuntoProveedor = "PROV MES ANTERIOR",
            TasaClp = 950m,
            Detalles = [new DetallePedido { IdItem = item.IdItem, Posicion = 1, CodSap = item.CodSap, Descripcion = item.Descripcion, Cantidad = 1m, CostoUnitario = 10m, Moneda = MonedaCodigo.USD }]
        }, esNuevo: true);

        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-MES-ACT",
            Planta = PlantaCodigo.PE,
            FechaPedido = primerDiaMes,
            AsuntoProveedor = "PROV MES ACTUAL",
            TasaClp = 950m,
            Detalles = [new DetallePedido { IdItem = item.IdItem, Posicion = 1, CodSap = item.CodSap, Descripcion = item.Descripcion, Cantidad = 2m, CostoUnitario = 15m, Moneda = MonedaCodigo.USD }]
        }, esNuevo: true);

        IReadOnlyList<PedidoImportacion> delMes = await ctx.App.GetPedidosFiltradosAsync(
            PlantaCodigo.PE,
            desde: primerDiaMes,
            hasta: hoy);

        PedidoImportacion actual = Assert.Single(delMes);
        Assert.Equal("PE-MES-ACT", actual.IdPedido);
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
