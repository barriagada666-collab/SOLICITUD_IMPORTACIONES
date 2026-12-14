using System.Data;
using System.Data.OleDb;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Infrastructure.Migration;

internal delegate Task<(Dictionary<string, List<Dictionary<string, object?>>> Data, string Provider)> MdbTableExtractionDelegate(
    string mdbPath,
    List<string> warnings,
    CancellationToken ct);

/// <summary>
/// Auditor y migrador completo desde Microsoft Access (BDPañol.mdb) hacia SQLite WAL v3,
/// con respaldo automático mediante PowerShell x86 (SysWOW64) cuando solo hay drivers Jet/ACE de 32 bits.
/// </summary>
public sealed class MdbMigrationService : IMdbImportService
{
    private sealed class MigrationAttempt
    {
        public int SourceRowsRead { get; set; }
        public bool PersistenceStarted { get; set; }
    }

    private readonly IImportacionesRepository _repository;
    private readonly MdbTableExtractionDelegate _extractTablesAsync;

    public MdbMigrationService(IImportacionesRepository repository)
        : this(repository, ExtractTablesAsync)
    {
    }

    internal MdbMigrationService(IImportacionesRepository repository, MdbTableExtractionDelegate extractTablesAsync)
    {
        _repository = repository;
        _extractTablesAsync = extractTablesAsync;
    }

    private static readonly string[] TargetTables =
    [
        "ITEM",
        "COSTOS_ITEM",
        "GRUPOS",
        "GRUPOS_ITEM",
        "DESTINO_ITEM",
        "DESTINOS_ITEM",
        "CONSULTAS_STOCK_ITEM",
        "ITEMS_CONSULTA",
        "COTIZACIONES",
        "DETALLE_COTIZACION",
        "PEDIDOS",
        "DETALLE_PEDIDO",
        "ITEM_RECIBIDOS",
        "PEDIDO_PROFORMA"
    ];

    private static readonly string[] RequiredTables = ["ITEM", "PEDIDOS", "DETALLE_PEDIDO"];

    private static readonly string[] ImportTables =
    [
        "ITEM",
        "COSTOS_ITEM",
        "GRUPOS",
        "GRUPOS_ITEM",
        "DESTINO_ITEM",
        "DESTINOS_ITEM",
        "COTIZACIONES",
        "DETALLE_COTIZACION",
        "PEDIDOS",
        "DETALLE_PEDIDO",
        "ITEM_RECIBIDOS",
        "PEDIDO_PROFORMA"
    ];

    [SupportedOSPlatform("windows")]
    internal static string BuildOleDbConnectionString(string provider, string mdbPath)
    {
        OleDbConnectionStringBuilder builder = new()
        {
            Provider = provider,
            DataSource = mdbPath
        };
        builder["Mode"] = "Read";

        const string dataSourceKeyword = "DataSource=";
        string connectionString = builder.ConnectionString;
        int dataSourceIndex = connectionString.IndexOf(dataSourceKeyword, StringComparison.OrdinalIgnoreCase);
        if (dataSourceIndex < 0)
        {
            if (connectionString.Contains("Data Source=", StringComparison.OrdinalIgnoreCase))
            {
                return connectionString;
            }

            throw new InvalidOperationException("No se pudo construir la ruta de datos OLE DB.");
        }

        return connectionString[..dataSourceIndex] +
               "Data Source=" +
               connectionString[(dataSourceIndex + dataSourceKeyword.Length)..];
    }

    public async Task<MdbAuditReport> AuditMdbAsync(string mdbPath, CancellationToken ct = default)
    {
        try
        {
            return await AuditMdbCoreAsync(mdbPath, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            string fileName = string.IsNullOrWhiteSpace(mdbPath) ? "(sin ruta)" : Path.GetFileName(mdbPath);
            string? errorLogPath = AppLogger.Error(
                "AccessAudit",
                "AuditMdb",
                $"Falló la auditoría de '{fileName}'.",
                ex);
            string errorReference = errorLogPath is null
                ? "No se pudo guardar un registro detallado en Logs ni en su carpeta de respaldo."
                : $"Detalle técnico guardado en: {errorLogPath}";
            throw new InvalidOperationException($"No se pudo auditar '{fileName}'. {errorReference}", ex);
        }
    }

    private async Task<MdbAuditReport> AuditMdbCoreAsync(string mdbPath, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(mdbPath) || !File.Exists(mdbPath))
        {
            throw new FileNotFoundException("No se encontró el archivo Microsoft Access especificado.", mdbPath);
        }

        Stopwatch sw = Stopwatch.StartNew();
        List<string> warnings = [];
        (Dictionary<string, List<Dictionary<string, object?>>> data, string providerUsed) =
            await _extractTablesAsync(mdbPath, warnings, ct).ConfigureAwait(false);
        ValidateImportTables(data, warnings);

        MdbAuditReport report = new()
        {
            RutaArchivo = mdbPath,
            ProveedorOleDb = providerUsed
        };

        foreach (string tbl in TargetTables)
        {
            report.ConteoTablas[tbl] = data.TryGetValue(tbl, out List<Dictionary<string, object?>>? rows) ? rows.Count : 0;
        }

        HashSet<string> pedidoIds = new(StringComparer.OrdinalIgnoreCase);
        if (data.TryGetValue("PEDIDOS", out List<Dictionary<string, object?>>? pedidosRows))
        {
            foreach (Dictionary<string, object?> r in pedidosRows)
            {
                string idp = GetStr(r, "Id_Pedido", "id_pedido");
                if (!string.IsNullOrEmpty(idp))
                {
                    pedidoIds.Add(idp);
                }

                string sap = GetStr(r, "n_pedido_sap");
                if (!string.IsNullOrEmpty(sap) && string.IsNullOrEmpty(DomainNormalizer.CleanLegacySapOrder(sap)))
                {
                    report.PedidosConSapHoraCero++;
                }

                decimal tot = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "total"));
                decimal dkk = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "DKK_USD_observado", "dkk_usd_observado"));
                decimal eur = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "usd_euro_observado"));
                decimal clp = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "USD_CLP_observado", "usd_clp_observado"));
                decimal totP = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "Total_pesos", "total_pesos"));
                (_, _, _, _, bool swapped) = DomainNormalizer.NormalizeLegacyOrderRates(tot, dkk, eur, clp, totP);
                if (swapped)
                {
                    report.PedidosConSwapLegacyPesos++;
                }
            }
        }

        if (data.TryGetValue("DETALLE_PEDIDO", out List<Dictionary<string, object?>>? detRows))
        {
            foreach (Dictionary<string, object?> r in detRows)
            {
                string idp = GetStr(r, "id_pedido", "Id_Pedido");
                if (!string.IsNullOrEmpty(idp) && !pedidoIds.Contains(idp))
                {
                    report.DetallePedidosHuerfanos++;
                }
            }
        }

        if (data.TryGetValue("ITEM", out List<Dictionary<string, object?>>? itemRows))
        {
            foreach (Dictionary<string, object?> r in itemRows)
            {
                if (string.IsNullOrWhiteSpace(GetStr(r, "COD_SAP", "cod_sap")))
                {
                    report.ItemsSinCodSap++;
                }
            }
        }

        if (data.TryGetValue("COSTOS_ITEM", out List<Dictionary<string, object?>>? costRows))
        {
            foreach (Dictionary<string, object?> r in costRows)
            {
                if (string.Equals(GetStr(r, "COD_SAP", "cod_sap"), "cod sap", StringComparison.OrdinalIgnoreCase))
                {
                    report.CostosConCodSapLiteralInvalido++;
                }
            }
        }

        if (report.DetallePedidosHuerfanos > 0)
        {
            report.Hallazgos.Add($"Se detectaron {report.DetallePedidosHuerfanos} líneas en DETALLE_PEDIDO sin cabecera en PEDIDOS (se omiten limpiamente preservando integridad FK).");
        }

        if (report.ItemsSinCodSap > 0)
        {
            report.Hallazgos.Add($"Se detectaron {report.ItemsSinCodSap} repuestos en ITEM sin código SAP (se migran conservando ID_ITEM PK).");
        }

        if (report.CostosConCodSapLiteralInvalido > 0)
        {
            report.Hallazgos.Add($"Se detectaron {report.CostosConCodSapLiteralInvalido} costos con texto literal 'cod sap' (se corrige automáticamente contra ITEM).");
        }

        if (report.PedidosConSwapLegacyPesos > 0)
        {
            report.Hallazgos.Add($"Se detectaron {report.PedidosConSwapLegacyPesos} pedidos históricos (2013-2019) con intercambio entre Total_pesos=1 y USD_CLP_observado (se normalizan automáticamente).");
        }

        if (report.PedidosConSapHoraCero > 0)
        {
            report.Hallazgos.Add($"Se detectaron {report.PedidosConSapHoraCero} pedidos con n_pedido_sap nulo/hora cero (se limpian a vacío).");
        }

        foreach (string w in warnings)
        {
            report.Hallazgos.Add(w);
        }

        sw.Stop();
        AppLogger.Metric("MdbMigration", "AuditMdb", sw.ElapsedMilliseconds, $"archivo={Path.GetFileName(mdbPath)}");
        return report;
    }

    public async Task<MdbMigrationSummary> ImportFromMdbAsync(string mdbPath, string usuario, CancellationToken ct = default)
    {
        MigrationAttempt attempt = new();
        try
        {
            return await ImportFromMdbCoreAsync(mdbPath, usuario, attempt, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            string fileName = string.IsNullOrWhiteSpace(mdbPath) ? "(sin ruta)" : Path.GetFileName(mdbPath);
            string rollbackMessage = attempt.PersistenceStarted
                ? "No se confirmaron cambios de datos en SQLite; la transacción completa se revirtió."
                : "La base SQLite no fue modificada.";
            string errorModule = attempt.PersistenceStarted ? "Sqlite" : "AccessImport";
            string errorOperation = attempt.PersistenceStarted ? "ApplyMdbBatch" : "ImportFromMdb";
            string? errorLogPath = AppLogger.Error(
                errorModule,
                errorOperation,
                $"Falló la importación de '{fileName}'. Filas leídas antes del fallo: {attempt.SourceRowsRead}.",
                ex);

            string userMessage = ex is FileNotFoundException or InvalidDataException or InvalidOperationException
                ? ex.Message
                : $"No se pudo completar la importación de '{fileName}'.";
            string historyFailure = string.Empty;
            try
            {
                await _repository.RecordMdbImportFailureAsync(
                    fileName,
                    usuario,
                    attempt.SourceRowsRead,
                    $"{userMessage} {rollbackMessage}",
                    CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception historyException)
            {
                historyFailure = " No se pudo guardar el intento fallido en el historial SQLite.";
                AppLogger.Error("Sqlite", "RecordMdbImportFailure", "No se pudo registrar el fallo de importación en SQLite.", historyException);
            }

            string errorReference = errorLogPath is null
                ? "No se pudo guardar un registro detallado en Logs ni en su carpeta de respaldo."
                : $"Detalle técnico guardado en: {errorLogPath}";
            throw new InvalidOperationException(
                $"{userMessage} {rollbackMessage}{historyFailure} {errorReference}",
                ex);
        }
    }

    private async Task<MdbMigrationSummary> ImportFromMdbCoreAsync(
        string mdbPath,
        string usuario,
        MigrationAttempt attempt,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(mdbPath) || !File.Exists(mdbPath))
        {
            throw new FileNotFoundException("No se encontró el archivo Microsoft Access especificado.", mdbPath);
        }

        Stopwatch sw = Stopwatch.StartNew();
        List<string> warnings = [];
        (Dictionary<string, List<Dictionary<string, object?>>> data, _) =
            await _extractTablesAsync(mdbPath, warnings, ct).ConfigureAwait(false);
        attempt.SourceRowsRead = data.Values.Sum(rows => rows.Count);
        ValidateImportTables(data, warnings);
        int nonMigratedSnapshotRows =
            (data.TryGetValue("CONSULTAS_STOCK_ITEM", out List<Dictionary<string, object?>>? stockQueries) ? stockQueries.Count : 0) +
            (data.TryGetValue("ITEMS_CONSULTA", out List<Dictionary<string, object?>>? queriedItems) ? queriedItems.Count : 0);

        int anomalias = 0;
        string mdbFileName = Path.GetFileName(mdbPath);

        // 1. ITEM
        Dictionary<int, RepuestoItem> itemsById = [];
        if (data.TryGetValue("ITEM", out List<Dictionary<string, object?>>? rawItems))
        {
            foreach (Dictionary<string, object?> r in rawItems)
            {
                int id = GetInt(r, "ID_ITEM", "id_item");
                if (id <= 0) continue;
                itemsById[id] = new RepuestoItem
                {
                    IdItem = id,
                    CodSap = GetStr(r, "COD_SAP", "cod_sap"),
                    CodProveedor = GetStr(r, "COD_PROVEEDOR", "cod_proveedor"),
                    Descripcion = GetStr(r, "DESC_ITEM", "desc_item"),
                    DiasStockUnidad = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "D_STOCK_UNIDAD", "d_stock_unidad")),
                    DiasEntrega = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "DIAS_ENTREGA", "dias_entrega")),
                    Prioridad = GetInt(r, "PRIORIDAD_ITEM", "prioridad_item")
                };
            }
        }

        // 2. GRUPOS & GRUPOS_ITEM
        List<GrupoItem> grupos = [];
        if (data.TryGetValue("GRUPOS", out List<Dictionary<string, object?>>? rawGrupos))
        {
            foreach (Dictionary<string, object?> r in rawGrupos)
            {
                int id = GetInt(r, "id_grupo");
                string nom = GetStr(r, "desc_grupo");
                if (id > 0 && !string.IsNullOrEmpty(nom))
                {
                    grupos.Add(new GrupoItem { IdGrupo = id, Nombre = nom });
                }
            }
        }

        List<(int, int, string)> gruposItem = [];
        if (data.TryGetValue("GRUPOS_ITEM", out List<Dictionary<string, object?>>? rawGi))
        {
            foreach (Dictionary<string, object?> r in rawGi)
            {
                int idg = GetInt(r, "id_grupo");
                int idi = GetInt(r, "ID_ITEM", "id_item");
                string sap = GetStr(r, "cod_sap");
                if (string.IsNullOrEmpty(sap) && itemsById.TryGetValue(idi, out RepuestoItem? it))
                {
                    sap = it.CodSap;
                }

                if (idg > 0 && idi > 0)
                {
                    gruposItem.Add((idg, idi, sap));
                }
            }
        }

        // 3. DESTINO_ITEM & DESTINOS_ITEM
        List<DestinoItem> destinos = [];
        if (data.TryGetValue("DESTINO_ITEM", out List<Dictionary<string, object?>>? rawDest))
        {
            foreach (Dictionary<string, object?> r in rawDest)
            {
                int id = GetInt(r, "id_destino");
                string nom = GetStr(r, "desc_destino");
                if (id > 0 && !string.IsNullOrEmpty(nom))
                {
                    destinos.Add(new DestinoItem { IdDestino = id, Nombre = nom });
                }
            }
        }

        List<(int, int)> destinosItem = [];
        if (data.TryGetValue("DESTINOS_ITEM", out List<Dictionary<string, object?>>? rawDi))
        {
            foreach (Dictionary<string, object?> r in rawDi)
            {
                int idi = GetInt(r, "ID_ITEM", "id_item");
                int idd = GetInt(r, "id_destino");
                if (idi > 0 && idd > 0)
                {
                    destinosItem.Add((idi, idd));
                }
            }
        }

        // 4. COSTOS_ITEM (corrige literal 'cod sap')
        List<CostoItem> costos = [];
        if (data.TryGetValue("COSTOS_ITEM", out List<Dictionary<string, object?>>? rawCost))
        {
            foreach (Dictionary<string, object?> r in rawCost)
            {
                int idi = GetInt(r, "ID_ITEM", "id_item");
                int idc = GetInt(r, "ID_COSTO", "id_costo");
                if (idi <= 0 || idc <= 0) continue;

                string sap = GetStr(r, "COD_SAP", "cod_sap");
                if (string.IsNullOrWhiteSpace(sap) || string.Equals(sap, "cod sap", StringComparison.OrdinalIgnoreCase))
                {
                    anomalias++;
                    sap = itemsById.TryGetValue(idi, out RepuestoItem? it) ? it.CodSap : string.Empty;
                }

                costos.Add(new CostoItem
                {
                    IdItem = idi,
                    IdCosto = idc,
                    CodSap = sap,
                    Fecha = DomainNormalizer.ParseLegacyDate(GetObj(r, "FECHA", "fecha")),
                    Moneda = DomainNormalizer.ParseMoneda(GetStr(r, "MONEDA", "moneda")),
                    CostoUnitario = Math.Round(DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "COSTO_ITEM", "costo_item")), 3, MidpointRounding.AwayFromZero)
                });
            }
        }

        // 5. COTIZACIONES & DETALLE_COTIZACION (omitimos instantáneas heredadas CONSULTAS_STOCK_ITEM / ITEMS_CONSULTA)
        Dictionary<int, Cotizacion> cotById = [];
        if (data.TryGetValue("COTIZACIONES", out List<Dictionary<string, object?>>? rawCot))
        {
            foreach (Dictionary<string, object?> r in rawCot)
            {
                int id = GetInt(r, "id_cotizacion");
                if (id <= 0) continue;
                cotById[id] = new Cotizacion
                {
                    IdCotizacion = id,
                    FechaCotizacion = DomainNormalizer.ParseLegacyDate(GetObj(r, "fecha_cotizacion")),
                    Proveedor = GetStr(r, "proveedor"),
                    Direccion = GetStr(r, "direccion"),
                    Contacto = GetStr(r, "contacto"),
                    CorreoContacto = GetStr(r, "correo_contacto"),
                    FonoFaxContacto = GetStr(r, "fono_fax_contacto"),
                    Observacion = GetStr(r, "observacion")
                };
            }
        }

        if (data.TryGetValue("DETALLE_COTIZACION", out List<Dictionary<string, object?>>? rawDc))
        {
            foreach (Dictionary<string, object?> r in rawDc)
            {
                int idc = GetInt(r, "id_cotizacion");
                int idi = GetInt(r, "id_item");
                if (!cotById.TryGetValue(idc, out Cotizacion? cot) || idi <= 0) continue;
                cot.Detalles.Add(new DetalleCotizacion
                {
                    IdCotizacion = idc,
                    IdItem = idi,
                    Posicion = cot.Detalles.Count + 1,
                    CodSap = GetStr(r, "cod_sap"),
                    CodProveedor = GetStr(r, "cod_proveedor"),
                    Descripcion = GetStr(r, "desc_item"),
                    Cantidad = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "cantidad")),
                    NombreAnexo = GetStr(r, "nombre_anexo"),
                    RutaAnexo = GetStr(r, "ruta_anexo")
                });
            }
        }

        // 7. PEDIDOS & DETALLE_PEDIDO & PEDIDO_PROFORMA
        Dictionary<string, PedidoImportacion> pedidosById = new(StringComparer.OrdinalIgnoreCase);
        if (data.TryGetValue("PEDIDOS", out List<Dictionary<string, object?>>? rawPed))
        {
            foreach (Dictionary<string, object?> r in rawPed)
            {
                string idp = GetStr(r, "Id_Pedido", "id_pedido");
                if (string.IsNullOrEmpty(idp)) continue;

                decimal subtotal = Math.Round(DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "subtotal")), 3, MidpointRounding.AwayFromZero);
                decimal total = Math.Round(DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "total")), 3, MidpointRounding.AwayFromZero);
                decimal rawDkk = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "DKK_USD_observado", "dkk_usd_observado"));
                decimal rawEur = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "usd_euro_observado"));
                decimal rawClp = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "USD_CLP_observado", "usd_clp_observado"));
                decimal rawTotPesos = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "Total_pesos", "total_pesos"));

                (decimal dkk, decimal eur, decimal clp, decimal totPesos, bool swapped) =
                    DomainNormalizer.NormalizeLegacyOrderRates(total, rawDkk, rawEur, rawClp, rawTotPesos);
                totPesos = Math.Round(totPesos, 3, MidpointRounding.AwayFromZero);
                if (swapped)
                {
                    anomalias++;
                }

                string rawSap = GetStr(r, "n_pedido_sap");
                string cleanSap = DomainNormalizer.CleanLegacySapOrder(rawSap);
                if (rawSap != cleanSap)
                {
                    anomalias++;
                }

                pedidosById[idp] = new PedidoImportacion
                {
                    IdPedido = idp,
                    Planta = DomainNormalizer.ParsePlanta(GetStr(r, "planta"), idp),
                    FechaPedido = DomainNormalizer.ParseLegacyDate(GetObj(r, "fecha_pedido"), new DateOnly(2010, 1, 1)),
                    EstadoPedido = DomainNormalizer.ParseEstadoPedido(GetStr(r, "estado_pedido")),
                    Tramite = DomainNormalizer.ParseTramite(GetStr(r, "tramite_pedido")),
                    AsuntoProveedor = GetStr(r, "asunto_pedido"),
                    Subtotal = subtotal,
                    DescCostoA1 = GetStr(r, "desc_costo_a1"),
                    ValorCostoA1 = Math.Round(DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "valor_costo_a1")), 3, MidpointRounding.AwayFromZero),
                    DescCostoA2 = GetStr(r, "desc_costo_a2"),
                    ValorCostoA2 = Math.Round(DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "valor_costo_a2")), 3, MidpointRounding.AwayFromZero),
                    DescCostoA3 = GetStr(r, "desc_costo_a3"),
                    ValorCostoA3 = Math.Round(DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "valor_costo_a3")), 3, MidpointRounding.AwayFromZero),
                    DescCostoA4 = GetStr(r, "desc_costo_a4"),
                    ValorCostoA4 = Math.Round(DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "valor_costo_a4")), 3, MidpointRounding.AwayFromZero),
                    Total = total,
                    TasaDkkLibraUsd = dkk,
                    TasaUsdEuro = eur,
                    TasaClp = clp,
                    TotalPesos = totPesos,
                    IdConsulta = Math.Max(1, GetInt(r, "id_consulta")),
                    NumeroPedidoSap = cleanSap,
                    CreadoPor = mdbFileName
                };
            }
        }

        int orphanDet = 0;
        if (data.TryGetValue("DETALLE_PEDIDO", out List<Dictionary<string, object?>>? rawDet))
        {
            Dictionary<string, HashSet<(int IdItem, int Pos)>> seenKeys = new(StringComparer.OrdinalIgnoreCase);
            foreach (Dictionary<string, object?> r in rawDet)
            {
                string idp = GetStr(r, "id_pedido", "Id_Pedido");
                int idi = GetInt(r, "ID_ITEM", "id_item");
                if (!pedidosById.TryGetValue(idp, out PedidoImportacion? pedido) || idi <= 0 || !itemsById.TryGetValue(idi, out RepuestoItem? itemInfo))
                {
                    orphanDet++;
                    continue;
                }

                if (!seenKeys.TryGetValue(idp, out HashSet<(int IdItem, int Pos)>? keySet))
                {
                    keySet = [];
                    seenKeys[idp] = keySet;
                }

                int pos = GetInt(r, "POSICION", "posicion");
                if (pos <= 0 || !keySet.Add((idi, pos)))
                {
                    pos = Math.Max(1, pedido.Detalles.Count + 1);
                    while (!keySet.Add((idi, pos)))
                    {
                        pos++;
                    }
                }

                MonedaCodigo moneda = DomainNormalizer.ParseMoneda(GetStr(r, "MONEDA", "moneda"));
                string rawFechaRec = GetStr(r, "FECHA_RECEPCION", "fecha_recepcion");
                DateOnly? fechaRec = string.IsNullOrWhiteSpace(rawFechaRec) ? null : DomainNormalizer.ParseLegacyDate(rawFechaRec);

                pedido.Detalles.Add(new DetallePedido
                {
                    IdPedido = idp,
                    IdItem = idi,
                    Posicion = pos,
                    CodSap = itemInfo.CodSap,
                    CodProveedor = itemInfo.CodProveedor,
                    Descripcion = itemInfo.Descripcion,
                    Destino = GetStr(r, "DESTINO_ITEM", "destino_item"),
                    Proforma = GetStr(r, "PROFORMA", "proforma"),
                    PathProforma = GetStr(r, "PATH_PROFORMA", "path_proforma"),
                    Cantidad = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "CANTIDAD", "cantidad")),
                    CostoUnitario = Math.Round(DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "COSTO_ITEM", "costo_item")), 3, MidpointRounding.AwayFromZero),
                    Moneda = moneda,
                    EstadoRecepcion = DomainNormalizer.ParseEstadoRecepcion(GetStr(r, "ESTADO_RECEPCION", "estado_recepcion")),
                    FechaRecepcion = fechaRec
                });

                if (pedido.Detalles.Count == 1)
                {
                    pedido.MonedaPrincipal = moneda;
                }
            }
        }

        int proformasAdicionalesImportadas = 0;
        if (data.TryGetValue("PEDIDO_PROFORMA", out List<Dictionary<string, object?>>? rawProf))
        {
            foreach (Dictionary<string, object?> r in rawProf)
            {
                string idp = GetStr(r, "id_pedido", "Id_Pedido");
                if (!pedidosById.TryGetValue(idp, out PedidoImportacion? pedido)) continue;
                string prof = GetStr(r, "proforma", "PROFORMA", "n_proforma");
                string path = GetStr(r, "path_proforma", "PATH_PROFORMA", "ruta", "archivo");
                if (!string.IsNullOrWhiteSpace(prof) || !string.IsNullOrWhiteSpace(path))
                {
                    pedido.ProformasAdicionales.Add((prof, path));
                    proformasAdicionalesImportadas++;
                }
            }
        }

        if (orphanDet > 0)
        {
            anomalias += orphanDet;
            warnings.Add($"Se omitieron {orphanDet} líneas huérfanas en DETALLE_PEDIDO sin pedido o repuesto padre válido.");
        }

        // 8. ITEM_RECIBIDOS
        List<RecepcionItem> recepciones = [];
        if (data.TryGetValue("ITEM_RECIBIDOS", out List<Dictionary<string, object?>>? rawRec))
        {
            foreach (Dictionary<string, object?> r in rawRec)
            {
                string idp = GetStr(r, "ID_PEDIDO", "id_pedido");
                int idi = GetInt(r, "ID_ITEM", "id_item");
                int ning = GetInt(r, "N_INGRESO", "n_ingreso");
                if (string.IsNullOrEmpty(idp) || idi <= 0 || ning <= 0) continue;
                recepciones.Add(new RecepcionItem
                {
                    IdPedido = idp,
                    IdItem = idi,
                    NumeroIngreso = ning,
                    FechaIngreso = DomainNormalizer.ParseLegacyDate(GetObj(r, "FECHA_INGRESO", "fecha_ingreso")),
                    Cantidad = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "CANTIDAD", "cantidad")),
                    Observacion = GetStr(r, "OBSERVACION", "observacion", "obs"),
                    Usuario = GetStr(r, "USUARIO", "usuario")
                });
            }
        }

        int mappedRows = itemsById.Count + grupos.Count + gruposItem.Count + destinos.Count +
                         destinosItem.Count + costos.Count + cotById.Count +
                         cotById.Values.Sum(cot => cot.Detalles.Count) + pedidosById.Count +
                         pedidosById.Values.Sum(pedido => pedido.Detalles.Count) + recepciones.Count +
                         proformasAdicionalesImportadas;
        if (mappedRows < 0 || mappedRows > attempt.SourceRowsRead)
        {
            throw new InvalidDataException("Los conteos de filas Access mapeadas y leídas son inconsistentes; no se inició la persistencia.");
        }

        int rowsWithoutMappedEntity = attempt.SourceRowsRead - mappedRows;
        if (nonMigratedSnapshotRows > rowsWithoutMappedEntity)
        {
            throw new InvalidDataException("El conteo de tablas snapshot no coincide con las filas Access sin entidad importable.");
        }

        if (nonMigratedSnapshotRows > 0)
        {
            warnings.Add(
                $"Se omitieron {nonMigratedSnapshotRows} filas de CONSULTAS_STOCK_ITEM/ITEMS_CONSULTA; son snapshots y no se migran al modelo SQLite.");
        }

        int unmappedImportRows = rowsWithoutMappedEntity - nonMigratedSnapshotRows;
        if (unmappedImportRows > 0)
        {
            warnings.Add(
                $"Se omitieron {unmappedImportRows} filas de tablas migrables que no pudieron mapearse por registros no válidos o duplicados.");
        }

        attempt.PersistenceStarted = true;
        MdbMigrationSummary summary = await _repository.ApplyMdbBatchAsync(
            [.. itemsById.Values],
            grupos,
            gruposItem,
            destinos,
            destinosItem,
            costos,
            [.. cotById.Values],
            [.. pedidosById.Values],
            recepciones,
            anomalias,
            warnings,
            mdbPath,
            usuario,
            attempt.SourceRowsRead,
            mappedRows,
            ct).ConfigureAwait(false);

        sw.Stop();
        AppLogger.Metric("MdbMigration", "ImportFromMdb", sw.ElapsedMilliseconds, $"archivo={mdbFileName}, pedidos={summary.PedidosImportados}");
        return summary;
    }

    private static void ValidateImportTables(
        Dictionary<string, List<Dictionary<string, object?>>> data,
        List<string> warnings)
    {
        HashSet<string> available = new(data.Keys, StringComparer.OrdinalIgnoreCase);
        string[] missingRequired = RequiredTables.Where(table => !available.Contains(table)).ToArray();
        if (missingRequired.Length > 0)
        {
            throw new InvalidDataException(
                $"El archivo Access no contiene las tablas esenciales {string.Join(", ", missingRequired)}. Compruebe que seleccionó la base BDPañol correcta.");
        }

        foreach (string table in ImportTables)
        {
            if (!RequiredTables.Contains(table, StringComparer.OrdinalIgnoreCase) && !available.Contains(table))
            {
                warnings.Add($"No se encontró la tabla {table}; sus registros no se importaron.");
            }
        }
    }

    private static async Task<(Dictionary<string, List<Dictionary<string, object?>>> Data, string Provider)> ExtractTablesAsync(
        string mdbPath,
        List<string> warnings,
        CancellationToken ct)
    {
        Exception? nativeFailure = null;
        if (OperatingSystem.IsWindows())
        {
            try
            {
                (Dictionary<string, List<Dictionary<string, object?>>> nativeData, string nativeProvider) =
                    await ExtractNativeOleDbAsync(mdbPath, ct).ConfigureAwait(false);
                warnings.Add($"Lector dual x64/x32: extracción en modo solo lectura vía {nativeProvider} (64-bit nativo).");
                return (nativeData, nativeProvider);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                nativeFailure = ex;
                AppLogger.Info($"Lector OLE DB x64 no disponible ({ex.Message}); cambiando a lector 32-bit SysWOW64.");
            }
        }

        try
        {
            Dictionary<string, List<Dictionary<string, object?>>> x86Data =
                await ExtractViaWow64PowerShellAsync(mdbPath, warnings, ct).ConfigureAwait(false);
            return (x86Data, "SysWOW64-OLEDB-32bit");
        }
        catch (Exception x86Failure) when (x86Failure is not OperationCanceledException && nativeFailure is not null)
        {
            throw new InvalidOperationException(
                $"Falló la extracción Access en ambos motores. OLE DB x64: {nativeFailure.Message} Puente OLE DB x86 (SysWOW64): {x86Failure.Message} Compruebe que el proveedor ACE/Jet compatible esté instalado y registrado para la arquitectura usada.",
                new AggregateException(nativeFailure, x86Failure));
        }
    }

    [SupportedOSPlatform("windows")]
    private static async Task<(Dictionary<string, List<Dictionary<string, object?>>> Data, string Provider)> ExtractNativeOleDbAsync(
        string mdbPath,
        CancellationToken ct)
    {
        string[] providers = mdbPath.EndsWith(".accdb", StringComparison.OrdinalIgnoreCase)
            ? ["Microsoft.ACE.OLEDB.16.0", "Microsoft.ACE.OLEDB.12.0"]
            : ["Microsoft.ACE.OLEDB.16.0", "Microsoft.ACE.OLEDB.12.0", "Microsoft.Jet.OLEDB.4.0"];

        OleDbConnection? conn = null;
        string usedProvider = string.Empty;
        List<Exception> providerErrors = [];

        foreach (string prov in providers)
        {
            OleDbConnection candidate = new(BuildOleDbConnectionString(prov, mdbPath));
            try
            {
                await candidate.OpenAsync(ct).ConfigureAwait(false);
                conn = candidate;
                usedProvider = prov;
                break;
            }
            catch (OperationCanceledException)
            {
                candidate.Dispose();
                throw;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                providerErrors.Add(new InvalidOperationException($"{prov}: {ex.Message}", ex));
                candidate.Dispose();
            }
        }

        if (conn is null)
        {
            string providerDetails = providerErrors.Count == 0
                ? "No se pudo iniciar ningún proveedor."
                : string.Join(" | ", providerErrors.Select(error => error.Message));
            throw new InvalidOperationException(
                $"No se pudo abrir Access con OLE DB de 64 bits. Proveedores probados: {providerDetails}",
                providerErrors.Count == 0 ? null : new AggregateException(providerErrors));
        }

        await using (conn)
        {
            DataTable schema = conn.GetOleDbSchemaTable(OleDbSchemaGuid.Tables, null) ?? new DataTable();
            HashSet<string> existing = new(StringComparer.OrdinalIgnoreCase);
            foreach (DataRow row in schema.Rows)
            {
                string? name = Convert.ToString(row["TABLE_NAME"], CultureInfo.InvariantCulture);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    existing.Add(name);
                }
            }

            Dictionary<string, List<Dictionary<string, object?>>> result = new(StringComparer.OrdinalIgnoreCase);
            foreach (string table in TargetTables)
            {
                if (!existing.Contains(table)) continue;
                List<Dictionary<string, object?>> list = [];
                await using OleDbCommand cmd = conn.CreateCommand();
                cmd.CommandText = $"SELECT * FROM [{table}]";
                await using System.Data.Common.DbDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await rdr.ReadAsync(ct).ConfigureAwait(false))
                {
                    Dictionary<string, object?> dict = new(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < rdr.FieldCount; i++)
                    {
                        object v = rdr.GetValue(i);
                        dict[rdr.GetName(i)] = v == DBNull.Value ? null : v;
                    }

                    list.Add(dict);
                }

                result[table] = list;
            }

            return (result, usedProvider);
        }
    }

    private static async Task<Dictionary<string, List<Dictionary<string, object?>>>> ExtractViaWow64PowerShellAsync(
        string mdbPath,
        List<string> warnings,
        CancellationToken ct)
    {
        string ps32 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SysWOW64", "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(ps32))
        {
            throw new PlatformNotSupportedException("No se encontró Windows PowerShell 32 bits (SysWOW64) para leer archivos Access legacy.");
        }

        string tempJson = Path.Combine(Path.GetTempPath(), $"sol_imp_mdb_{Guid.NewGuid():N}.json");
        const string script = """
            $ErrorActionPreference = 'Stop'
            $inv = [System.Globalization.CultureInfo]::InvariantCulture
            function Write-JsonStr([System.IO.TextWriter]$w, [string]$s) {
                $w.Write('"')
                if (-not [string]::IsNullOrEmpty($s)) {
                    for ($k = 0; $k -lt $s.Length; $k++) {
                        $ch = $s[$k]
                        $code = [int]$ch
                        if ($ch -eq '"') { $w.Write('\"') }
                        elseif ($ch -eq '\') { $w.Write('\\') }
                        elseif ($ch -eq "`r") { $w.Write('\r') }
                        elseif ($ch -eq "`n") { $w.Write('\n') }
                        elseif ($ch -eq "`t") { $w.Write('\t') }
                        elseif ($code -lt 32) { $w.Write(('\u{0:x4}' -f $code)) }
                        else { $w.Write($ch) }
                    }
                }
                $w.Write('"')
            }
            function Write-JsonVal([System.IO.TextWriter]$w, $val) {
                if ($null -eq $val -or $val -is [DBNull]) { $w.Write('null'); return }
                if ($val -is [bool]) { $w.Write($(if ($val) { 'true' } else { 'false' })); return }
                if ($val -is [DateTime]) { Write-JsonStr $w $val.ToString('yyyy-MM-dd HH:mm:ss', $inv); return }
                if ($val -is [double]) {
                    if ([double]::IsNaN($val) -or [double]::IsInfinity($val)) { $w.Write('null') }
                    else { $w.Write($val.ToString('R', $inv)) }
                    return
                }
                if ($val -is [float]) {
                    if ([float]::IsNaN($val) -or [float]::IsInfinity($val)) { $w.Write('null') }
                    else { $w.Write($val.ToString('R', $inv)) }
                    return
                }
                if ($val -is [int] -or $val -is [long] -or $val -is [int16] -or $val -is [byte] -or $val -is [decimal]) {
                    $w.Write([System.Convert]::ToString($val, $inv))
                    return
                }
                Write-JsonStr $w ([System.Convert]::ToString($val, $inv))
            }
            $mdbPath = $env:SOL_IMP_MDB_PATH
            $outJson = $env:SOL_IMP_OUT_JSON
            $ext = [System.IO.Path]::GetExtension($mdbPath)
            $providers = if ($ext -ieq '.accdb') { @('Microsoft.ACE.OLEDB.16.0', 'Microsoft.ACE.OLEDB.12.0') } else { @('Microsoft.Jet.OLEDB.4.0', 'Microsoft.ACE.OLEDB.12.0', 'Microsoft.ACE.OLEDB.16.0') }
            $conn = $null; $used = ''
            $providerErrors = New-Object System.Collections.Generic.List[string]
            foreach ($p in $providers) {
                $cand = $null
                try {
                    $b = New-Object System.Data.OleDb.OleDbConnectionStringBuilder
                    $b.Provider = $p
                    $b.DataSource = $mdbPath
                    $b['Mode'] = 'Read'
                    $cs = [regex]::Replace($b.ConnectionString, '(?i)(^|;)\s*DataSource=', '$1Data Source=')
                    $cand = New-Object System.Data.OleDb.OleDbConnection($cs)
                    $cand.Open()
                    $conn = $cand; $used = $p; break
                } catch {
                    $providerErrors.Add("$p : $($_.Exception.Message)")
                    if ($cand) { $cand.Dispose() }
                }
            }
            if ($null -eq $conn) {
                @{ Error = 'No se pudo abrir el archivo Access con OLE DB de 32 bits.'; Providers = @($providers); ProviderErrors = @($providerErrors.ToArray()) } |
                    ConvertTo-Json -Depth 4 -Compress | Set-Content -Path $outJson -Encoding UTF8
                exit 3
            }
            try {
                $tables = @('ITEM','COSTOS_ITEM','GRUPOS','GRUPOS_ITEM','DESTINO_ITEM','DESTINOS_ITEM','CONSULTAS_STOCK_ITEM','ITEMS_CONSULTA','COTIZACIONES','DETALLE_COTIZACION','PEDIDOS','DETALLE_PEDIDO','ITEM_RECIBIDOS','PEDIDO_PROFORMA')
                $schema = $conn.GetSchema('Tables')
                $existing = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
                foreach ($r in $schema.Rows) { [void]$existing.Add([string]$r['TABLE_NAME']) }
                $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
                $sw = New-Object System.IO.StreamWriter($outJson, $false, $utf8NoBom, 65536)
                try {
                    $sw.Write('{"Provider":')
                    Write-JsonStr $sw $used
                    $sw.Write(',"Data":{')
                    $firstTbl = $true
                    foreach ($t in $tables) {
                        if (-not $existing.Contains($t)) { continue }
                        if (-not $firstTbl) { $sw.Write(',') }
                        $firstTbl = $false
                        Write-JsonStr $sw $t
                        $sw.Write(':{"Columns":[')
                        $cmd = $conn.CreateCommand()
                        try {
                            $cmd.CommandText = "SELECT * FROM [$t]"
                            $cmd.CommandTimeout = 120
                            $rdr = $cmd.ExecuteReader()
                            try {
                                $fc = $rdr.FieldCount
                                for ($i = 0; $i -lt $fc; $i++) {
                                    if ($i -gt 0) { $sw.Write(',') }
                                    Write-JsonStr $sw $rdr.GetName($i)
                                }
                                $sw.Write('],"Rows":[')
                                $firstRow = $true
                                while ($rdr.Read()) {
                                    if (-not $firstRow) { $sw.Write(',') }
                                    $firstRow = $false
                                    $sw.Write('[')
                                    for ($i = 0; $i -lt $fc; $i++) {
                                        if ($i -gt 0) { $sw.Write(',') }
                                        Write-JsonVal $sw $rdr.GetValue($i)
                                    }
                                    $sw.Write(']')
                                }
                                $sw.Write(']}')
                            } finally {
                                $rdr.Dispose()
                            }
                        } finally {
                            $cmd.Dispose()
                        }
                    }
                    $sw.Write('}}')
                } finally {
                    $sw.Dispose()
                }
            } catch {
                @{ Error = "Error durante la lectura de tablas Access: $($_.Exception.Message)"; Providers = @($providers); ProviderErrors = @($providerErrors.ToArray()) } |
                    ConvertTo-Json -Depth 4 -Compress | Set-Content -Path $outJson -Encoding UTF8
                exit 4
            } finally {
                $conn.Dispose()
            }
            """;

        string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        ProcessStartInfo psi = new()
        {
            FileName = ps32,
            Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        psi.Environment["SOL_IMP_MDB_PATH"] = mdbPath;
        psi.Environment["SOL_IMP_OUT_JSON"] = tempJson;

        try
        {
            using Process proc = Process.Start(psi) ?? throw new InvalidOperationException("No se pudo iniciar extractor SysWOW64.");
            using CancellationTokenSource timeoutCts = new(TimeSpan.FromMinutes(2));
            using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
            Task<string> stdOutTask = proc.StandardOutput.ReadToEndAsync(linkedCts.Token);
            Task<string> stdErrTask = proc.StandardError.ReadToEndAsync(linkedCts.Token);

            try
            {
                await Task.WhenAll(stdOutTask, stdErrTask).ConfigureAwait(false);
                await proc.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    if (!proc.HasExited)
                    {
                        proc.Kill(entireProcessTree: true);
                    }
                }
                catch (Exception kex)
                {
                    AppLogger.Warn("MdbMigration", "KillProcess", $"No se pudo terminar extractor 32-bit tras cancelación: {kex.Message}");
                }

                if (!ct.IsCancellationRequested)
                {
                    throw new TimeoutException("La extracción de Access excedió el límite de dos minutos.");
                }

                throw;
            }

            string err = await stdErrTask.ConfigureAwait(false);
            if (!File.Exists(tempJson))
            {
                throw new InvalidOperationException($"El extractor Access x86 no produjo un diagnóstico estructurado. Código de salida: {proc.ExitCode}. {err}");
            }

            string jsonText = await File.ReadAllTextAsync(tempJson, Encoding.UTF8, ct).ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(jsonText);
            if (doc.RootElement.TryGetProperty("Error", out JsonElement errorEl))
            {
                string errorMessage = errorEl.GetString() ?? "Error no especificado por el extractor x86.";
                string providerDetails = doc.RootElement.TryGetProperty("ProviderErrors", out JsonElement providerErrorsEl) &&
                                         providerErrorsEl.ValueKind == JsonValueKind.Array
                    ? string.Join(" | ", providerErrorsEl.EnumerateArray().Select(error => error.GetString()).Where(error => !string.IsNullOrWhiteSpace(error)))
                    : string.Empty;
                string providersTried = doc.RootElement.TryGetProperty("Providers", out JsonElement providersEl) &&
                                        providersEl.ValueKind == JsonValueKind.Array
                    ? string.Join(", ", providersEl.EnumerateArray().Select(provider => provider.GetString()).Where(provider => !string.IsNullOrWhiteSpace(provider)))
                    : string.Empty;
                throw new InvalidOperationException(
                    $"{errorMessage} Proveedores x86 evaluados: {providersTried}. {providerDetails} Instale o repare Microsoft Access Database Engine compatible de 32 bits; el instalador de la aplicación no incluye el proveedor OLE DB.");
            }

            if (proc.ExitCode != 0)
            {
                throw new InvalidOperationException($"Error en extracción Access x86 (código {proc.ExitCode}): {err}");
            }

            if (doc.RootElement.TryGetProperty("Provider", out JsonElement provEl))
            {
                warnings.Add($"Lector dual x64/x32: extracción en modo solo lectura vía {provEl.GetString()} (32-bit SysWOW64, sin requerir proveedor x64).");
            }

            static object? ReadJsonValue(JsonElement v) => v.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                JsonValueKind.String => v.GetString(),
                JsonValueKind.Number => v.TryGetInt64(out long lv) ? lv : v.GetDecimal(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => v.ToString()
            };

            Dictionary<string, List<Dictionary<string, object?>>> result = new(StringComparer.OrdinalIgnoreCase);
            if (doc.RootElement.TryGetProperty("Data", out JsonElement dataEl) && dataEl.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty tbl in dataEl.EnumerateObject())
                {
                    List<Dictionary<string, object?>> list = [];
                    if (tbl.Value.ValueKind == JsonValueKind.Object &&
                        tbl.Value.TryGetProperty("Columns", out JsonElement colsEl) &&
                        tbl.Value.TryGetProperty("Rows", out JsonElement rowsEl) &&
                        colsEl.ValueKind == JsonValueKind.Array &&
                        rowsEl.ValueKind == JsonValueKind.Array)
                    {
                        string[] cols = colsEl.EnumerateArray().Select(c => c.GetString() ?? string.Empty).ToArray();
                        foreach (JsonElement rowEl in rowsEl.EnumerateArray())
                        {
                            if (rowEl.ValueKind != JsonValueKind.Array) continue;
                            Dictionary<string, object?> dict = new(cols.Length, StringComparer.OrdinalIgnoreCase);
                            int idx = 0;
                            foreach (JsonElement cellEl in rowEl.EnumerateArray())
                            {
                                if (idx >= cols.Length) break;
                                dict[cols[idx++]] = ReadJsonValue(cellEl);
                            }

                            list.Add(dict);
                        }
                    }
                    else if (tbl.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement rowEl in tbl.Value.EnumerateArray())
                        {
                            Dictionary<string, object?> dict = new(StringComparer.OrdinalIgnoreCase);
                            foreach (JsonProperty col in rowEl.EnumerateObject())
                            {
                                dict[col.Name] = ReadJsonValue(col.Value);
                            }

                            list.Add(dict);
                        }
                    }

                    result[tbl.Name] = list;
                }
            }

            return result;
        }
        finally
        {
            if (File.Exists(tempJson))
            {
                try
                {
                    File.Delete(tempJson);
                }
                catch (Exception dex)
                {
                    AppLogger.Warn("MdbMigration", "TempCleanup", $"No se pudo eliminar archivo temporal '{tempJson}': {dex.Message}");
                }
            }
        }
    }

    private static object? GetObj(Dictionary<string, object?> row, params string[] keys)
    {
        foreach (string k in keys)
        {
            if (row.TryGetValue(k, out object? val) && val is not null)
            {
                return val;
            }
        }

        return null;
    }

    private static string GetStr(Dictionary<string, object?> row, params string[] keys)
    {
        object? o = GetObj(row, keys);
        return o?.ToString()?.Trim() ?? string.Empty;
    }

    private static int GetInt(Dictionary<string, object?> row, params string[] keys)
    {
        object? o = GetObj(row, keys);
        if (o is null) return 0;
        if (o is int i) return i;
        if (o is long l) return (int)Math.Clamp(l, int.MinValue, int.MaxValue);
        if (decimal.TryParse(o.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal d))
        {
            decimal rounded = Math.Round(d, MidpointRounding.AwayFromZero);
            return (int)Math.Clamp(rounded, int.MinValue, int.MaxValue);
        }

        return 0;
    }
}
