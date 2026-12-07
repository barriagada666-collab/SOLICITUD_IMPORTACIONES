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

/// <summary>
/// Auditor y migrador completo desde Microsoft Access (BDPañol.mdb) hacia SQLite WAL v3,
/// con respaldo automático mediante PowerShell x86 (SysWOW64) cuando solo hay drivers Jet/ACE de 32 bits.
/// </summary>
public sealed class MdbMigrationService(IImportacionesRepository repository) : IMdbImportService
{
    private readonly IImportacionesRepository _repository = repository;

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

    public async Task<MdbAuditReport> AuditMdbAsync(string mdbPath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(mdbPath) || !File.Exists(mdbPath))
        {
            throw new FileNotFoundException("No se encontró el archivo Microsoft Access especificado.", mdbPath);
        }

        Stopwatch sw = Stopwatch.StartNew();
        List<string> warnings = [];
        (Dictionary<string, List<Dictionary<string, object?>>> data, string providerUsed) =
            await ExtractTablesAsync(mdbPath, warnings, ct).ConfigureAwait(false);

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
        if (string.IsNullOrWhiteSpace(mdbPath) || !File.Exists(mdbPath))
        {
            throw new FileNotFoundException("No se encontró el archivo Microsoft Access especificado.", mdbPath);
        }

        Stopwatch sw = Stopwatch.StartNew();
        List<string> warnings = [];
        (Dictionary<string, List<Dictionary<string, object?>>> data, _) =
            await ExtractTablesAsync(mdbPath, warnings, ct).ConfigureAwait(false);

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
                    CostoUnitario = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "COSTO_ITEM", "costo_item"))
                });
            }
        }

        // 5. CONSULTAS_STOCK_ITEM & ITEMS_CONSULTA
        List<ConsultaStockSap> consultas = [];
        if (data.TryGetValue("CONSULTAS_STOCK_ITEM", out List<Dictionary<string, object?>>? rawCons))
        {
            foreach (Dictionary<string, object?> r in rawCons)
            {
                int idc = GetInt(r, "id_consulta");
                if (idc <= 0) continue;
                DateOnly fecha = DomainNormalizer.ParseLegacyDate(GetObj(r, "fecha_consulta"));
                TimeOnly hora = TimeOnly.MinValue;
                object? rawHora = GetObj(r, "hora_consulta");
                if (rawHora is DateTime dtH)
                {
                    hora = TimeOnly.FromDateTime(dtH);
                }
                else if (DateTime.TryParse(rawHora?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedH))
                {
                    hora = TimeOnly.FromDateTime(parsedH);
                }

                consultas.Add(new ConsultaStockSap
                {
                    IdConsulta = idc,
                    FechaConsulta = fecha,
                    HoraConsulta = hora,
                    Estado = string.IsNullOrWhiteSpace(GetStr(r, "estado_consulta")) ? "activa" : GetStr(r, "estado_consulta"),
                    ArchivoOrigen = mdbFileName
                });
            }
        }

        List<ItemConsultaStock> itemsConsulta = [];
        if (data.TryGetValue("ITEMS_CONSULTA", out List<Dictionary<string, object?>>? rawIc))
        {
            foreach (Dictionary<string, object?> r in rawIc)
            {
                int idc = GetInt(r, "id_consulta");
                string sap = GetStr(r, "cod_sap");
                if (idc <= 0 || string.IsNullOrEmpty(sap)) continue;
                itemsConsulta.Add(new ItemConsultaStock
                {
                    IdConsulta = idc,
                    CodSap = sap,
                    Descripcion = GetStr(r, "desc_item"),
                    StockMinimo = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "stk_min")),
                    StockMaximo = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "stk_max")),
                    StockLibre = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "stk_libre")),
                    Observacion = GetStr(r, "obs_item"),
                    CantidadSolicitar = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "cant_solicitar"))
                });
            }
        }

        // 6. COTIZACIONES & DETALLE_COTIZACION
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

                decimal subtotal = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "subtotal"));
                decimal total = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "total"));
                decimal rawDkk = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "DKK_USD_observado", "dkk_usd_observado"));
                decimal rawEur = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "usd_euro_observado"));
                decimal rawClp = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "USD_CLP_observado", "usd_clp_observado"));
                decimal rawTotPesos = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "Total_pesos", "total_pesos"));

                (decimal dkk, decimal eur, decimal clp, decimal totPesos, bool swapped) =
                    DomainNormalizer.NormalizeLegacyOrderRates(total, rawDkk, rawEur, rawClp, rawTotPesos);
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
                    ValorCostoA1 = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "valor_costo_a1")),
                    DescCostoA2 = GetStr(r, "desc_costo_a2"),
                    ValorCostoA2 = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "valor_costo_a2")),
                    DescCostoA3 = GetStr(r, "desc_costo_a3"),
                    ValorCostoA3 = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "valor_costo_a3")),
                    DescCostoA4 = GetStr(r, "desc_costo_a4"),
                    ValorCostoA4 = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "valor_costo_a4")),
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
                    CostoUnitario = DomainNormalizer.ParseFlexibleDecimal(GetObj(r, "COSTO_ITEM", "costo_item")),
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

        MdbMigrationSummary summary = await _repository.ApplyMdbBatchAsync(
            [.. itemsById.Values],
            grupos,
            gruposItem,
            destinos,
            destinosItem,
            costos,
            consultas,
            itemsConsulta,
            [.. cotById.Values],
            [.. pedidosById.Values],
            recepciones,
            anomalias,
            warnings,
            mdbPath,
            usuario,
            ct).ConfigureAwait(false);

        sw.Stop();
        AppLogger.Metric("MdbMigration", "ImportFromMdb", sw.ElapsedMilliseconds, $"archivo={mdbFileName}, pedidos={summary.PedidosImportados}");
        return summary;
    }

    private static async Task<(Dictionary<string, List<Dictionary<string, object?>>> Data, string Provider)> ExtractTablesAsync(
        string mdbPath,
        List<string> warnings,
        CancellationToken ct)
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                return await ExtractNativeOleDbAsync(mdbPath, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is InvalidOperationException or PlatformNotSupportedException or OleDbException)
            {
                warnings.Add($"Extractor OLEDB x64 no disponible ({ex.Message}); usando puente seguro PowerShell 32 bits (SysWOW64).");
            }
        }

        Dictionary<string, List<Dictionary<string, object?>>> x86Data =
            await ExtractViaWow64PowerShellAsync(mdbPath, warnings, ct).ConfigureAwait(false);
        return (x86Data, "SysWOW64-OLEDB-32bit");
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
        Exception? lastError = null;

        foreach (string prov in providers)
        {
            OleDbConnectionStringBuilder csb = new()
            {
                Provider = prov,
                DataSource = mdbPath
            };
            csb["Mode"] = "Read";

            OleDbConnection candidate = new(csb.ConnectionString);
            try
            {
                await candidate.OpenAsync(ct).ConfigureAwait(false);
                conn = candidate;
                usedProvider = prov;
                break;
            }
            catch (Exception ex)
            {
                lastError = ex;
                candidate.Dispose();
            }
        }

        if (conn is null)
        {
            throw new InvalidOperationException(lastError?.Message ?? "Sin proveedor OLEDB nativo.");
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
            $mdbPath = $env:SOL_IMP_MDB_PATH
            $outJson = $env:SOL_IMP_OUT_JSON
            $ext = [System.IO.Path]::GetExtension($mdbPath)
            $providers = if ($ext -ieq '.accdb') { @('Microsoft.ACE.OLEDB.16.0', 'Microsoft.ACE.OLEDB.12.0') } else { @('Microsoft.Jet.OLEDB.4.0', 'Microsoft.ACE.OLEDB.12.0', 'Microsoft.ACE.OLEDB.16.0') }
            $conn = $null; $lastErr = $null; $used = ''
            foreach ($p in $providers) {
                $cand = $null
                try {
                    $b = New-Object System.Data.OleDb.OleDbConnectionStringBuilder
                    $b.Provider = $p
                    $b.DataSource = $mdbPath
                    $b['Mode'] = 'Read'
                    $cand = New-Object System.Data.OleDb.OleDbConnection($b.ConnectionString)
                    $cand.Open()
                    $conn = $cand; $used = $p; break
                } catch {
                    $lastErr = $_
                    if ($cand) { $cand.Dispose() }
                }
            }
            if ($null -eq $conn) { throw "No se pudo abrir MDB con OLEDB 32-bit: $($lastErr.Exception.Message)" }
            try {
                $tables = @('ITEM','COSTOS_ITEM','GRUPOS','GRUPOS_ITEM','DESTINO_ITEM','DESTINOS_ITEM','CONSULTAS_STOCK_ITEM','ITEMS_CONSULTA','COTIZACIONES','DETALLE_COTIZACION','PEDIDOS','DETALLE_PEDIDO','ITEM_RECIBIDOS','PEDIDO_PROFORMA')
                $schema = $conn.GetSchema('Tables')
                $existing = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
                foreach ($r in $schema.Rows) { [void]$existing.Add([string]$r['TABLE_NAME']) }
                $data = @{}
                foreach ($t in $tables) {
                    if (-not $existing.Contains($t)) { continue }
                    $cmd = $conn.CreateCommand()
                    try {
                        $cmd.CommandText = "SELECT * FROM [$t]"
                        $rdr = $cmd.ExecuteReader()
                        try {
                            $rows = New-Object System.Collections.Generic.List[object]
                            while ($rdr.Read()) {
                                $obj = [ordered]@{}
                                for ($i = 0; $i -lt $rdr.FieldCount; $i++) {
                                    $val = $rdr.GetValue($i)
                                    if ($val -is [DBNull]) { $obj[$rdr.GetName($i)] = $null }
                                    elseif ($val -is [DateTime]) { $obj[$rdr.GetName($i)] = $val.ToString('yyyy-MM-dd HH:mm:ss', [System.Globalization.CultureInfo]::InvariantCulture) }
                                    else { $obj[$rdr.GetName($i)] = $val }
                                }
                                $rows.Add($obj)
                            }
                            $data[$t] = $rows
                        } finally {
                            $rdr.Dispose()
                        }
                    } finally {
                        $cmd.Dispose()
                    }
                }
                @{ Provider = $used; Data = $data } | ConvertTo-Json -Depth 6 -Compress | Set-Content -Path $outJson -Encoding UTF8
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
            Task<string> stdOutTask = proc.StandardOutput.ReadToEndAsync(ct);
            Task<string> stdErrTask = proc.StandardError.ReadToEndAsync(ct);

            try
            {
                await Task.WhenAll(stdOutTask, stdErrTask).ConfigureAwait(false);
                await proc.WaitForExitAsync(ct).ConfigureAwait(false);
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

                throw;
            }

            string err = await stdErrTask.ConfigureAwait(false);
            if (proc.ExitCode != 0 || !File.Exists(tempJson))
            {
                throw new InvalidOperationException($"Error en extracción Access x86: {err}");
            }

            string jsonText = await File.ReadAllTextAsync(tempJson, Encoding.UTF8, ct).ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(jsonText);
            if (doc.RootElement.TryGetProperty("Provider", out JsonElement provEl))
            {
                warnings.Add($"Extracción Access ejecutada con éxito vía {provEl.GetString()} (32-bit).");
            }

            Dictionary<string, List<Dictionary<string, object?>>> result = new(StringComparer.OrdinalIgnoreCase);
            if (doc.RootElement.TryGetProperty("Data", out JsonElement dataEl) && dataEl.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty tbl in dataEl.EnumerateObject())
                {
                    List<Dictionary<string, object?>> list = [];
                    if (tbl.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement rowEl in tbl.Value.EnumerateArray())
                        {
                            Dictionary<string, object?> dict = new(StringComparer.OrdinalIgnoreCase);
                            foreach (JsonProperty col in rowEl.EnumerateObject())
                            {
                                dict[col.Name] = col.Value.ValueKind switch
                                {
                                    JsonValueKind.Null or JsonValueKind.Undefined => null,
                                    JsonValueKind.String => col.Value.GetString(),
                                    JsonValueKind.Number => col.Value.TryGetInt64(out long lv) ? lv : col.Value.GetDecimal(),
                                    JsonValueKind.True => true,
                                    JsonValueKind.False => false,
                                    _ => col.Value.ToString()
                                };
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
