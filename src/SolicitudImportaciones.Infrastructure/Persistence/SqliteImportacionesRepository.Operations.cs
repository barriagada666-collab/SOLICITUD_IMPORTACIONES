using System.Globalization;
using Microsoft.Data.Sqlite;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;

namespace SolicitudImportaciones.Infrastructure.Persistence;

public sealed partial class SqliteImportacionesRepository
{
    public async Task<DashboardResumen> GetDashboardResumenAsync(CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        DashboardResumen res = new();

        await using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT
                    (SELECT COUNT(*) FROM item),
                    (SELECT COUNT(*) FROM pedidos WHERE LOWER(estado_pedido) <> 'anulado'),
                    (SELECT COUNT(*) FROM pedidos WHERE UPPER(planta) = 'PE' AND LOWER(estado_pedido) <> 'anulado'),
                    (SELECT COUNT(*) FROM pedidos WHERE UPPER(planta) = 'TE' AND LOWER(estado_pedido) <> 'anulado'),
                    (SELECT COUNT(*) FROM pedidos WHERE LOWER(estado_pedido) = 'anulado'),
                    (SELECT COUNT(*) FROM detalle_pedido dp INNER JOIN pedidos p ON p.id_pedido = dp.id_pedido WHERE LOWER(p.estado_pedido) <> 'anulado' AND LOWER(dp.estado_recepcion) IN ('pendiente','parcial')),
                    (SELECT COUNT(*) FROM detalle_pedido WHERE LOWER(estado_recepcion) = 'recibido'),
                    (SELECT COUNT(*) FROM cotizaciones),
                    (SELECT COALESCE(SUM(total_pesos), 0) FROM pedidos WHERE LOWER(estado_pedido) <> 'anulado');
                """;
            await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                res.TotalItemsMaestro = rdr.GetInt32(0);
                res.TotalPedidosActivos = rdr.GetInt32(1);
                res.PedidosPe = rdr.GetInt32(2);
                res.PedidosTe = rdr.GetInt32(3);
                res.PedidosAnulados = rdr.GetInt32(4);
                res.LineasPendientes = rdr.GetInt32(5);
                res.LineasRecibidas = rdr.GetInt32(6);
                res.TotalCotizaciones = rdr.GetInt32(7);
                res.MontoTotalPesosActivos = Convert.ToDecimal(rdr.GetDouble(8));
            }
        }

        await using (SqliteCommand cmdC = conn.CreateCommand())
        {
            cmdC.CommandText = """
                SELECT id_consulta, fecha_consulta, hora_consulta
                FROM consultas_stock_item
                ORDER BY id_consulta DESC
                LIMIT 1;
                """;
            await using SqliteDataReader rdr = await cmdC.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                res.UltimaConsultaId = rdr.GetInt32(0);
                res.UltimaConsultaFecha = $"{rdr.GetString(1)} {rdr.GetString(2)}".Trim();
            }
        }

        if (res.UltimaConsultaId > 0)
        {
            await using SqliteCommand cmdCrit = conn.CreateCommand();
            cmdCrit.CommandText = """
                SELECT COUNT(*) FROM items_consulta
                WHERE id_consulta = @id AND stk_libre < stk_min;
                """;
            cmdCrit.Parameters.AddWithValue("@id", res.UltimaConsultaId);
            res.ItemsCriticosUltimaConsulta = Convert.ToInt32(await cmdCrit.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }

        res.PedidosRecientes = [.. await GetPedidosAsync(null, true, null, null, null, null, null, 12, ct).ConfigureAwait(false)];
        return res;
    }

    public async Task<IReadOnlyList<ConsultaStockSap>> GetConsultasStockAsync(CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT c.id_consulta, c.fecha_consulta, c.hora_consulta, c.estado_consulta, c.usuario_sap, c.archivo_origen,
                   COALESCE((SELECT COUNT(*) FROM items_consulta ic WHERE ic.id_consulta = c.id_consulta), c.total_registros) AS total_reg
            FROM consultas_stock_item c
            ORDER BY c.id_consulta DESC;
            """;

        List<ConsultaStockSap> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new ConsultaStockSap
            {
                IdConsulta = rdr.GetInt32(0),
                FechaConsulta = DomainNormalizer.ParseLegacyDate(rdr.GetString(1)),
                HoraConsulta = TimeOnly.TryParse(rdr.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly h) ? h : TimeOnly.MinValue,
                Estado = rdr.GetString(3),
                UsuarioSap = rdr.GetString(4),
                ArchivoOrigen = rdr.GetString(5),
                TotalRegistros = rdr.GetInt32(6)
            });
        }

        return list;
    }

    public async Task<IReadOnlyList<ItemConsultaStock>> GetItemsConsultaAsync(
        int idConsulta,
        int? idGrupo = null,
        bool soloPendientes = false,
        bool soloCriticos = false,
        CampoBusquedaItem? campo = null,
        string? texto = null,
        CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();

        List<string> whereClauses = ["ic.id_consulta = @idConsulta"];
        cmd.Parameters.AddWithValue("@idConsulta", idConsulta);

        if (idGrupo.HasValue && idGrupo.Value > 0)
        {
            whereClauses.Add("EXISTS (SELECT 1 FROM grupos_item gi WHERE gi.id_grupo = @idGrupo AND (gi.id_item = i.id_item OR (gi.cod_sap <> '' AND gi.cod_sap = ic.cod_sap COLLATE NOCASE)))");
            cmd.Parameters.AddWithValue("@idGrupo", idGrupo.Value);
        }

        if (soloPendientes)
        {
            whereClauses.Add("COALESCE(pend.cant_pendiente, 0) > 0");
        }

        if (soloCriticos)
        {
            whereClauses.Add("ic.stk_libre < ic.stk_min");
        }

        string q = (texto ?? string.Empty).Trim();
        if (!string.IsNullOrEmpty(q) && campo.HasValue)
        {
            string pattern = $"%{q}%";
            cmd.Parameters.AddWithValue("@q", pattern);
            string colExpr = campo.Value switch
            {
                CampoBusquedaItem.CodSap => "ic.cod_sap",
                CampoBusquedaItem.CodProveedor => "COALESCE(i.cod_proveedor, '')",
                _ => "CASE WHEN COALESCE(i.desc_item, '') <> '' THEN i.desc_item ELSE ic.desc_item END"
            };
            whereClauses.Add($"{colExpr} LIKE @q COLLATE NOCASE");
        }

        string whereSql = string.Join(" AND ", whereClauses);
        cmd.CommandText = $"""
            WITH item_match AS (
                SELECT cod_sap COLLATE NOCASE AS cod_sap_nc,
                       MIN(id_item) AS id_item,
                       MAX(cod_proveedor) AS cod_proveedor,
                       MAX(desc_item) AS desc_item,
                       MAX(d_stock_unidad) AS d_stock_unidad,
                       MAX(dias_entrega) AS dias_entrega,
                       MAX(prioridad_item) AS prioridad_item
                FROM item
                WHERE cod_sap <> ''
                GROUP BY cod_sap COLLATE NOCASE
            ),
            pend_agg AS (
                SELECT dp.id_item,
                       SUM(MAX(0, dp.cantidad - COALESCE(rec.recibido, 0))) AS cant_pendiente
                FROM detalle_pedido dp
                INNER JOIN pedidos p ON p.id_pedido = dp.id_pedido
                LEFT JOIN (
                    SELECT id_pedido, id_item, SUM(cantidad) AS recibido
                    FROM item_recibidos
                    GROUP BY id_pedido, id_item
                ) rec ON rec.id_pedido = dp.id_pedido AND rec.id_item = dp.id_item
                WHERE LOWER(p.estado_pedido) <> 'anulado'
                  AND LOWER(dp.estado_recepcion) IN ('pendiente', 'parcial')
                GROUP BY dp.id_item
            )
            SELECT ic.id_consulta,
                   COALESCE(i.id_item, 0) AS id_item,
                   ic.cod_sap,
                   COALESCE(i.cod_proveedor, '') AS cod_proveedor,
                   CASE WHEN COALESCE(i.desc_item, '') <> '' THEN i.desc_item ELSE ic.desc_item END AS desc_item,
                   ic.stk_min,
                   ic.stk_max,
                   ic.stk_libre,
                   COALESCE(i.d_stock_unidad, 0) AS d_stock_unidad,
                   COALESCE(i.dias_entrega, 0) AS dias_entrega,
                   COALESCE(i.prioridad_item, 0) AS prioridad_item,
                   ic.obs_item,
                   ic.cant_solicitar,
                   COALESCE(pend.cant_pendiente, 0) AS cant_pendiente
            FROM items_consulta ic
            LEFT JOIN item_match i ON i.cod_sap_nc = ic.cod_sap COLLATE NOCASE
            LEFT JOIN pend_agg pend ON pend.id_item = i.id_item
            WHERE {whereSql}
            ORDER BY ic.cant_solicitar DESC, ic.cod_sap ASC;
            """;

        List<ItemConsultaStock> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            decimal cantPend = Convert.ToDecimal(rdr.GetDouble(13));
            string obs = rdr.GetString(11);
            if (string.IsNullOrWhiteSpace(obs) && cantPend > 0m)
            {
                obs = $"{cantPend:0.##} Pendientes";
            }

            list.Add(new ItemConsultaStock
            {
                IdConsulta = rdr.GetInt32(0),
                IdItem = rdr.GetInt32(1),
                CodSap = rdr.GetString(2),
                CodProveedor = rdr.GetString(3),
                Descripcion = rdr.GetString(4),
                StockMinimo = Convert.ToDecimal(rdr.GetDouble(5)),
                StockMaximo = Convert.ToDecimal(rdr.GetDouble(6)),
                StockLibre = Convert.ToDecimal(rdr.GetDouble(7)),
                DiasStockUnidad = Convert.ToDecimal(rdr.GetDouble(8)),
                DiasEntrega = Convert.ToDecimal(rdr.GetDouble(9)),
                Prioridad = rdr.GetInt32(10),
                Observacion = obs,
                CantidadSolicitar = Convert.ToDecimal(rdr.GetDouble(12)),
                CantidadPendiente = cantPend
            });
        }

        // Si el usuario buscó un texto y no hubo coincidencias en la consulta activa, buscar en el maestro general (como hacía consulta_like1 en VBA)
        if (list.Count == 0 && !string.IsNullOrEmpty(q) && campo.HasValue && !soloCriticos && !soloPendientes && (!idGrupo.HasValue || idGrupo.Value <= 0))
        {
            IReadOnlyList<RepuestoItem> fallback = await SearchItemsAsync(campo.Value, q, 300, ct).ConfigureAwait(false);
            foreach (RepuestoItem f in fallback)
            {
                list.Add(new ItemConsultaStock
                {
                    IdConsulta = 0,
                    IdItem = f.IdItem,
                    CodSap = f.CodSap,
                    CodProveedor = f.CodProveedor,
                    Descripcion = f.Descripcion,
                    DiasStockUnidad = f.DiasStockUnidad,
                    DiasEntrega = f.DiasEntrega,
                    Prioridad = f.Prioridad,
                    Observacion = "No presente en consulta SAP seleccionada"
                });
            }
        }

        return list;
    }

    public async Task<IReadOnlyList<ItemPendienteDetalle>> GetPedidosPendientesPorItemAsync(int idItem, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT p.id_pedido,
                   p.n_pedido_sap,
                   p.fecha_pedido,
                   dp.id_item,
                   COALESCE(NULLIF(dp.cod_sap, ''), i.cod_sap, ''),
                   COALESCE(NULLIF(dp.cod_proveedor, ''), i.cod_proveedor, ''),
                   COALESCE(NULLIF(dp.desc_item, ''), i.desc_item, ''),
                   dp.cantidad,
                   COALESCE((SELECT SUM(ir.cantidad) FROM item_recibidos ir WHERE ir.id_pedido = dp.id_pedido AND ir.id_item = dp.id_item), 0) AS recibido
            FROM detalle_pedido dp
            INNER JOIN pedidos p ON p.id_pedido = dp.id_pedido
            LEFT JOIN item i ON i.id_item = dp.id_item
            WHERE dp.id_item = @idItem
              AND LOWER(p.estado_pedido) <> 'anulado'
              AND LOWER(dp.estado_recepcion) IN ('pendiente', 'parcial')
            ORDER BY p.fecha_pedido DESC, p.id_pedido DESC;
            """;
        cmd.Parameters.AddWithValue("@idItem", idItem);

        List<ItemPendienteDetalle> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new ItemPendienteDetalle
            {
                IdPedido = rdr.GetString(0),
                NumeroPedidoSap = rdr.GetString(1),
                FechaPedido = DomainNormalizer.ParseLegacyDate(rdr.GetString(2)),
                IdItem = rdr.GetInt32(3),
                CodSap = rdr.GetString(4),
                CodProveedor = rdr.GetString(5),
                Descripcion = rdr.GetString(6),
                CantidadSolicitada = Convert.ToDecimal(rdr.GetDouble(7)),
                CantidadRecibida = Convert.ToDecimal(rdr.GetDouble(8))
            });
        }

        return list;
    }

    public async Task<IReadOnlyList<ItemPendienteDetalle>> GetTodosPendientesParaInformeAsync(int? idGrupo = null, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        string grpJoin = idGrupo.HasValue && idGrupo.Value > 0
            ? "INNER JOIN grupos_item gi ON gi.id_item = dp.id_item AND gi.id_grupo = @idGrupo"
            : string.Empty;
        if (idGrupo.HasValue && idGrupo.Value > 0)
        {
            cmd.Parameters.AddWithValue("@idGrupo", idGrupo.Value);
        }

        cmd.CommandText = $"""
            SELECT p.id_pedido,
                   p.n_pedido_sap,
                   p.fecha_pedido,
                   dp.id_item,
                   COALESCE(NULLIF(dp.cod_sap, ''), i.cod_sap, ''),
                   COALESCE(NULLIF(dp.cod_proveedor, ''), i.cod_proveedor, ''),
                   COALESCE(NULLIF(dp.desc_item, ''), i.desc_item, ''),
                   dp.cantidad,
                   COALESCE(rec.recibido, 0)
            FROM detalle_pedido dp
            INNER JOIN pedidos p ON p.id_pedido = dp.id_pedido
            LEFT JOIN item i ON i.id_item = dp.id_item
            {grpJoin}
            LEFT JOIN (
                SELECT id_pedido, id_item, SUM(cantidad) AS recibido
                FROM item_recibidos
                GROUP BY id_pedido, id_item
            ) rec ON rec.id_pedido = dp.id_pedido AND rec.id_item = dp.id_item
            WHERE LOWER(p.estado_pedido) <> 'anulado'
              AND LOWER(dp.estado_recepcion) IN ('pendiente', 'parcial')
            ORDER BY i.cod_sap ASC, p.fecha_pedido DESC;
            """;

        List<ItemPendienteDetalle> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new ItemPendienteDetalle
            {
                IdPedido = rdr.GetString(0),
                NumeroPedidoSap = rdr.GetString(1),
                FechaPedido = DomainNormalizer.ParseLegacyDate(rdr.GetString(2)),
                IdItem = rdr.GetInt32(3),
                CodSap = rdr.GetString(4),
                CodProveedor = rdr.GetString(5),
                Descripcion = rdr.GetString(6),
                CantidadSolicitada = Convert.ToDecimal(rdr.GetDouble(7)),
                CantidadRecibida = Convert.ToDecimal(rdr.GetDouble(8))
            });
        }

        return list;
    }

    public async Task<int> SaveConsultaSapAsync(ConsultaStockSap cabecera, IReadOnlyList<ItemConsultaStock> filas, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction();

        int nextId;
        await using (SqliteCommand maxCmd = conn.CreateCommand())
        {
            maxCmd.Transaction = tx;
            maxCmd.CommandText = "SELECT COALESCE(MAX(id_consulta), 0) + 1 FROM consultas_stock_item;";
            nextId = Convert.ToInt32(await maxCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }

        await ExecuteTxAsync(
            conn,
            tx,
            """
            INSERT INTO consultas_stock_item(id_consulta, fecha_consulta, hora_consulta, estado_consulta, usuario_sap, archivo_origen, total_registros)
            VALUES(@id, @f, @h, @est, @usr, @ori, @tot);
            """,
            ct,
            ("@id", nextId),
            ("@f", cabecera.FechaConsulta.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("@h", cabecera.HoraConsulta.ToString("HH:mm:ss", CultureInfo.InvariantCulture)),
            ("@est", cabecera.Estado),
            ("@usr", cabecera.UsuarioSap),
            ("@ori", cabecera.ArchivoOrigen),
            ("@tot", filas.Count)).ConfigureAwait(false);

        int maxItemId;
        await using (SqliteCommand maxItCmd = conn.CreateCommand())
        {
            maxItCmd.Transaction = tx;
            maxItCmd.CommandText = "SELECT COALESCE(MAX(id_item), 0) FROM item;";
            maxItemId = Convert.ToInt32(await maxItCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }

        HashSet<string> existingSap = new(StringComparer.OrdinalIgnoreCase);
        await using (SqliteCommand sapCmd = conn.CreateCommand())
        {
            sapCmd.Transaction = tx;
            sapCmd.CommandText = "SELECT cod_sap FROM item WHERE cod_sap <> '';";
            await using SqliteDataReader rdr = await sapCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                existingSap.Add(rdr.GetString(0));
            }
        }

        await using SqliteCommand insRow = conn.CreateCommand();
        insRow.Transaction = tx;
        insRow.CommandText = """
            INSERT OR REPLACE INTO items_consulta(id_consulta, cod_sap, desc_item, stk_min, stk_max, stk_libre, obs_item, cant_solicitar)
            VALUES(@idc, @sap, @desc, @min, @max, @lib, @obs, @sol);
            """;
        insRow.Parameters.Add("@idc", SqliteType.Integer);
        insRow.Parameters.Add("@sap", SqliteType.Text);
        insRow.Parameters.Add("@desc", SqliteType.Text);
        insRow.Parameters.Add("@min", SqliteType.Real);
        insRow.Parameters.Add("@max", SqliteType.Real);
        insRow.Parameters.Add("@lib", SqliteType.Real);
        insRow.Parameters.Add("@obs", SqliteType.Text);
        insRow.Parameters.Add("@sol", SqliteType.Real);
        insRow.Prepare();

        await using SqliteCommand insNewItem = conn.CreateCommand();
        insNewItem.Transaction = tx;
        insNewItem.CommandText = """
            INSERT INTO item(id_item, cod_sap, cod_proveedor, desc_item, d_stock_unidad, dias_entrega, prioridad_item, actualizado_en_utc)
            VALUES(@id, @sap, '', @desc, 0, 0, 0, @ts);
            """;
        insNewItem.Parameters.Add("@id", SqliteType.Integer);
        insNewItem.Parameters.Add("@sap", SqliteType.Text);
        insNewItem.Parameters.Add("@desc", SqliteType.Text);
        insNewItem.Parameters.Add("@ts", SqliteType.Text);
        insNewItem.Prepare();

        string nowUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        int newItemsCreated = 0;

        foreach (ItemConsultaStock row in filas)
        {
            string sap = row.CodSap.Trim();
            if (string.IsNullOrEmpty(sap))
            {
                continue;
            }

            insRow.Parameters["@idc"].Value = nextId;
            insRow.Parameters["@sap"].Value = sap;
            insRow.Parameters["@desc"].Value = row.Descripcion;
            insRow.Parameters["@min"].Value = (double)row.StockMinimo;
            insRow.Parameters["@max"].Value = (double)row.StockMaximo;
            insRow.Parameters["@lib"].Value = (double)row.StockLibre;
            insRow.Parameters["@obs"].Value = row.Observacion;
            insRow.Parameters["@sol"].Value = (double)row.CantidadSolicitar;
            await insRow.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

            if (!existingSap.Contains(sap))
            {
                maxItemId++;
                existingSap.Add(sap);
                newItemsCreated++;
                insNewItem.Parameters["@id"].Value = maxItemId;
                insNewItem.Parameters["@sap"].Value = sap;
                insNewItem.Parameters["@desc"].Value = row.Descripcion;
                insNewItem.Parameters["@ts"].Value = nowUtc;
                await insNewItem.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }

        await ExecuteTxAsync(
            conn,
            tx,
            """
            INSERT INTO import_history(timestamp_utc, usuario, tipo_origen, origen_detalle, destino_detalle, leidos_origen, importados_nuevos, omitidos, estado, observacion)
            VALUES(@ts, @usr, 'SAP P020', @ori, @dst, @leidos, @imp, 0, 'COMPLETADA', @obs);
            """,
            ct,
            ("@ts", nowUtc),
            ("@usr", usuario),
            ("@ori", cabecera.ArchivoOrigen),
            ("@dst", $"Consulta #{nextId}"),
            ("@leidos", filas.Count),
            ("@imp", newItemsCreated),
            ("@obs", $"Consulta SAP importada con {filas.Count} líneas y {newItemsCreated} repuestos nuevos en maestro.")).ConfigureAwait(false);

        await AddAuditTxAsync(conn, tx, usuario, "IMPORTAR_SAP", "ConsultasStock", nextId.ToString(CultureInfo.InvariantCulture), $"Archivo: {cabecera.ArchivoOrigen}, Filas: {filas.Count}", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return nextId;
    }

    public async Task<IReadOnlyList<RepuestoItem>> SearchItemsAsync(CampoBusquedaItem campo, string? texto, int maxRows = 500, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        string q = (texto ?? string.Empty).Trim();
        string where = string.Empty;
        if (!string.IsNullOrEmpty(q))
        {
            string col = campo switch
            {
                CampoBusquedaItem.CodSap => "cod_sap",
                CampoBusquedaItem.CodProveedor => "cod_proveedor",
                _ => "desc_item"
            };
            where = $"WHERE {col} LIKE @q COLLATE NOCASE";
            cmd.Parameters.AddWithValue("@q", $"%{q}%");
        }

        cmd.CommandText = $"""
            SELECT id_item, cod_sap, cod_proveedor, desc_item, d_stock_unidad, dias_entrega, prioridad_item, actualizado_en_utc
            FROM item
            {where}
            ORDER BY id_item DESC
            LIMIT @limit;
            """;
        cmd.Parameters.AddWithValue("@limit", maxRows);

        List<RepuestoItem> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(ReadRepuesto(rdr));
        }

        return list;
    }

    public async Task<RepuestoItem?> GetItemByIdAsync(int idItem, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id_item, cod_sap, cod_proveedor, desc_item, d_stock_unidad, dias_entrega, prioridad_item, actualizado_en_utc FROM item WHERE id_item = @id;";
        cmd.Parameters.AddWithValue("@id", idItem);
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        return await rdr.ReadAsync(ct).ConfigureAwait(false) ? ReadRepuesto(rdr) : null;
    }

    public async Task<RepuestoItem> SaveItemAsync(RepuestoItem item, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction();
        string now = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

        if (item.IdItem <= 0)
        {
            await using SqliteCommand maxCmd = conn.CreateCommand();
            maxCmd.Transaction = tx;
            maxCmd.CommandText = "SELECT COALESCE(MAX(id_item), 0) + 1 FROM item;";
            item.IdItem = Convert.ToInt32(await maxCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);

            await ExecuteTxAsync(
                conn,
                tx,
                """
                INSERT INTO item(id_item, cod_sap, cod_proveedor, desc_item, d_stock_unidad, dias_entrega, prioridad_item, actualizado_en_utc)
                VALUES(@id, @sap, @prov, @desc, @dsu, @de, @pri, @ts);
                """,
                ct,
                ("@id", item.IdItem),
                ("@sap", item.CodSap.Trim()),
                ("@prov", item.CodProveedor.Trim()),
                ("@desc", item.Descripcion.Trim()),
                ("@dsu", (double)item.DiasStockUnidad),
                ("@de", (double)item.DiasEntrega),
                ("@pri", item.Prioridad),
                ("@ts", now)).ConfigureAwait(false);

            await AddAuditTxAsync(conn, tx, usuario, "CREAR_ITEM", "Item", item.IdItem.ToString(CultureInfo.InvariantCulture), $"{item.CodSap} - {item.Descripcion}", ct).ConfigureAwait(false);
        }
        else
        {
            await ExecuteTxAsync(
                conn,
                tx,
                """
                UPDATE item
                SET cod_sap = @sap,
                    cod_proveedor = @prov,
                    desc_item = @desc,
                    d_stock_unidad = @dsu,
                    dias_entrega = @de,
                    prioridad_item = @pri,
                    actualizado_en_utc = @ts
                WHERE id_item = @id;
                """,
                ct,
                ("@id", item.IdItem),
                ("@sap", item.CodSap.Trim()),
                ("@prov", item.CodProveedor.Trim()),
                ("@desc", item.Descripcion.Trim()),
                ("@dsu", (double)item.DiasStockUnidad),
                ("@de", (double)item.DiasEntrega),
                ("@pri", item.Prioridad),
                ("@ts", now)).ConfigureAwait(false);

            await AddAuditTxAsync(conn, tx, usuario, "ACTUALIZAR_ITEM", "Item", item.IdItem.ToString(CultureInfo.InvariantCulture), $"{item.CodSap} - {item.Descripcion}", ct).ConfigureAwait(false);
        }

        item.ActualizadoEnUtc = now;
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return item;
    }

    public async Task<IReadOnlyList<GrupoItem>> GetGruposAsync(CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT g.id_grupo, g.desc_grupo, COUNT(gi.id_item) AS cnt
            FROM grupos g
            LEFT JOIN grupos_item gi ON gi.id_grupo = g.id_grupo
            GROUP BY g.id_grupo, g.desc_grupo
            ORDER BY g.desc_grupo ASC;
            """;
        List<GrupoItem> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new GrupoItem { IdGrupo = rdr.GetInt32(0), Nombre = rdr.GetString(1), CantidadItems = rdr.GetInt32(2) });
        }

        return list;
    }

    public async Task<GrupoItem> SaveGrupoAsync(GrupoItem grupo, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction();
        string nom = grupo.Nombre.Trim();
        if (grupo.IdGrupo <= 0)
        {
            await using SqliteCommand maxCmd = conn.CreateCommand();
            maxCmd.Transaction = tx;
            maxCmd.CommandText = "SELECT COALESCE(MAX(id_grupo), 0) + 1 FROM grupos;";
            grupo.IdGrupo = Convert.ToInt32(await maxCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);

            await ExecuteTxAsync(conn, tx, "INSERT INTO grupos(id_grupo, desc_grupo) VALUES(@id, @nom);", ct, ("@id", grupo.IdGrupo), ("@nom", nom)).ConfigureAwait(false);
            await AddAuditTxAsync(conn, tx, usuario, "CREAR_GRUPO", "Grupos", grupo.IdGrupo.ToString(CultureInfo.InvariantCulture), nom, ct).ConfigureAwait(false);
        }
        else
        {
            await ExecuteTxAsync(conn, tx, "UPDATE grupos SET desc_grupo = @nom WHERE id_grupo = @id;", ct, ("@id", grupo.IdGrupo), ("@nom", nom)).ConfigureAwait(false);
            await AddAuditTxAsync(conn, tx, usuario, "ACTUALIZAR_GRUPO", "Grupos", grupo.IdGrupo.ToString(CultureInfo.InvariantCulture), nom, ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return grupo;
    }

    public async Task DeleteGrupoAsync(int idGrupo, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction();
        await ExecuteTxAsync(conn, tx, "DELETE FROM grupos WHERE id_grupo = @id;", ct, ("@id", idGrupo)).ConfigureAwait(false);
        await AddAuditTxAsync(conn, tx, usuario, "ELIMINAR_GRUPO", "Grupos", idGrupo.ToString(CultureInfo.InvariantCulture), "Grupo eliminado", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task AssignItemsToGrupoAsync(int idGrupo, IEnumerable<int> itemIds, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction();
        int count = 0;
        foreach (int idItem in itemIds.Distinct())
        {
            if (idItem <= 0)
            {
                continue;
            }

            await ExecuteTxAsync(
                conn,
                tx,
                "INSERT OR IGNORE INTO grupos_item(id_grupo, id_item, cod_sap) SELECT @g, id_item, cod_sap FROM item WHERE id_item = @i;",
                ct,
                ("@g", idGrupo),
                ("@i", idItem)).ConfigureAwait(false);
            count++;
        }

        await AddAuditTxAsync(conn, tx, usuario, "ASIGNAR_GRUPO", "GruposItem", idGrupo.ToString(CultureInfo.InvariantCulture), $"{count} ítems asociados", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DestinoItem>> GetDestinosCatalogoAsync(CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT d.id_destino, d.desc_destino, COUNT(di.id_item) AS cnt
            FROM destino_item d
            LEFT JOIN destinos_item di ON di.id_destino = d.id_destino
            GROUP BY d.id_destino, d.desc_destino
            ORDER BY d.desc_destino ASC;
            """;
        List<DestinoItem> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new DestinoItem { IdDestino = rdr.GetInt32(0), Nombre = rdr.GetString(1), CantidadItems = rdr.GetInt32(2) });
        }

        return list;
    }

    public async Task<IReadOnlyList<DestinoItem>> GetDestinosPorItemAsync(int idItem, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT d.id_destino, d.desc_destino
            FROM destino_item d
            INNER JOIN destinos_item di ON di.id_destino = d.id_destino
            WHERE di.id_item = @id
            ORDER BY d.desc_destino ASC;
            """;
        cmd.Parameters.AddWithValue("@id", idItem);

        List<DestinoItem> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new DestinoItem { IdDestino = rdr.GetInt32(0), Nombre = rdr.GetString(1) });
        }

        return list;
    }

    public async Task<DestinoItem> SaveDestinoAsync(DestinoItem destino, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction();
        string nom = destino.Nombre.Trim();
        if (destino.IdDestino <= 0)
        {
            await using SqliteCommand maxCmd = conn.CreateCommand();
            maxCmd.Transaction = tx;
            maxCmd.CommandText = "SELECT COALESCE(MAX(id_destino), 0) + 1 FROM destino_item;";
            destino.IdDestino = Convert.ToInt32(await maxCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);

            await ExecuteTxAsync(conn, tx, "INSERT INTO destino_item(id_destino, desc_destino) VALUES(@id, @nom);", ct, ("@id", destino.IdDestino), ("@nom", nom)).ConfigureAwait(false);
            await AddAuditTxAsync(conn, tx, usuario, "CREAR_DESTINO", "DestinoItem", destino.IdDestino.ToString(CultureInfo.InvariantCulture), nom, ct).ConfigureAwait(false);
        }
        else
        {
            await ExecuteTxAsync(conn, tx, "UPDATE destino_item SET desc_destino = @nom WHERE id_destino = @id;", ct, ("@id", destino.IdDestino), ("@nom", nom)).ConfigureAwait(false);
            await AddAuditTxAsync(conn, tx, usuario, "ACTUALIZAR_DESTINO", "DestinoItem", destino.IdDestino.ToString(CultureInfo.InvariantCulture), nom, ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return destino;
    }

    public async Task AssignDestinoToItemAsync(int idItem, int idDestino, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction();
        await ExecuteTxAsync(conn, tx, "INSERT OR IGNORE INTO destinos_item(id_item, id_destino) VALUES(@i, @d);", ct, ("@i", idItem), ("@d", idDestino)).ConfigureAwait(false);
        await AddAuditTxAsync(conn, tx, usuario, "ASIGNAR_DESTINO", "DestinosItem", $"{idItem}:{idDestino}", "Destino asignado a ítem", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task RemoveDestinoFromItemAsync(int idItem, int idDestino, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction();
        await ExecuteTxAsync(conn, tx, "DELETE FROM destinos_item WHERE id_item = @i AND id_destino = @d;", ct, ("@i", idItem), ("@d", idDestino)).ConfigureAwait(false);
        await AddAuditTxAsync(conn, tx, usuario, "QUITAR_DESTINO", "DestinosItem", $"{idItem}:{idDestino}", "Destino desvinculado", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CostoItem>> GetCostosPorItemAsync(int idItem, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT c.id_item, c.id_costo, COALESCE(NULLIF(c.cod_sap, ''), i.cod_sap, ''), c.fecha, c.moneda, c.costo_item
            FROM costos_item c
            LEFT JOIN item i ON i.id_item = c.id_item
            WHERE c.id_item = @id
            ORDER BY c.id_costo DESC;
            """;
        cmd.Parameters.AddWithValue("@id", idItem);

        List<CostoItem> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new CostoItem
            {
                IdItem = rdr.GetInt32(0),
                IdCosto = rdr.GetInt32(1),
                CodSap = rdr.GetString(2),
                Fecha = DomainNormalizer.ParseLegacyDate(rdr.GetString(3)),
                Moneda = DomainNormalizer.ParseMoneda(rdr.GetString(4)),
                CostoUnitario = Convert.ToDecimal(rdr.GetDouble(5))
            });
        }

        return list;
    }

    public async Task<CostoItem> AddCostoItemAsync(CostoItem costo, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction();

        await using (SqliteCommand maxCmd = conn.CreateCommand())
        {
            maxCmd.Transaction = tx;
            maxCmd.CommandText = "SELECT COALESCE(MAX(id_costo), 0) + 1 FROM costos_item WHERE id_item = @id;";
            maxCmd.Parameters.AddWithValue("@id", costo.IdItem);
            costo.IdCosto = Convert.ToInt32(await maxCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }

        // Resuelve siempre el COD_SAP real desde ITEM (evita el bug histórico literal "cod sap" de VBA)
        string realSap = costo.CodSap.Trim();
        if (string.IsNullOrEmpty(realSap) || string.Equals(realSap, "cod sap", StringComparison.OrdinalIgnoreCase))
        {
            await using SqliteCommand sapCmd = conn.CreateCommand();
            sapCmd.Transaction = tx;
            sapCmd.CommandText = "SELECT cod_sap FROM item WHERE id_item = @id;";
            sapCmd.Parameters.AddWithValue("@id", costo.IdItem);
            realSap = Convert.ToString(await sapCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) ?? string.Empty;
        }

        costo.CodSap = realSap;
        await ExecuteTxAsync(
            conn,
            tx,
            "INSERT INTO costos_item(id_item, id_costo, cod_sap, fecha, moneda, costo_item) VALUES(@id, @idc, @sap, @fec, @mon, @val);",
            ct,
            ("@id", costo.IdItem),
            ("@idc", costo.IdCosto),
            ("@sap", realSap),
            ("@fec", costo.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("@mon", costo.Moneda.ToString()),
            ("@val", (double)costo.CostoUnitario)).ConfigureAwait(false);

        await AddAuditTxAsync(conn, tx, usuario, "AGREGAR_COSTO", "CostosItem", $"{costo.IdItem}:{costo.IdCosto}", $"{costo.Moneda} {costo.CostoUnitario:N4}", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return costo;
    }

    public async Task DeleteCostoItemAsync(int idItem, int idCosto, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction();
        await ExecuteTxAsync(conn, tx, "DELETE FROM costos_item WHERE id_item = @i AND id_costo = @c;", ct, ("@i", idItem), ("@c", idCosto)).ConfigureAwait(false);
        await AddAuditTxAsync(conn, tx, usuario, "ELIMINAR_COSTO", "CostosItem", $"{idItem}:{idCosto}", "Registro de costo eliminado", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    private static RepuestoItem ReadRepuesto(SqliteDataReader rdr) => new()
    {
        IdItem = rdr.GetInt32(0),
        CodSap = rdr.GetString(1),
        CodProveedor = rdr.GetString(2),
        Descripcion = rdr.GetString(3),
        DiasStockUnidad = Convert.ToDecimal(rdr.GetDouble(4)),
        DiasEntrega = Convert.ToDecimal(rdr.GetDouble(5)),
        Prioridad = rdr.GetInt32(6),
        ActualizadoEnUtc = rdr.GetString(7)
    };
}
