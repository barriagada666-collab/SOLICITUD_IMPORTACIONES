using System.Data;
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
        DateTime today = DateTime.Today;
        string mesPrefix = today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        string anioPrefix = today.ToString("yyyy", CultureInfo.InvariantCulture);

        await using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT
                    (SELECT COUNT(*) FROM item),
                    COUNT(CASE WHEN estado_pedido COLLATE NOCASE <> 'anulado' THEN 1 END),
                    COUNT(CASE WHEN planta COLLATE NOCASE = 'PE' AND estado_pedido COLLATE NOCASE <> 'anulado' THEN 1 END),
                    COUNT(CASE WHEN planta COLLATE NOCASE = 'TE' AND estado_pedido COLLATE NOCASE <> 'anulado' THEN 1 END),
                    COUNT(CASE WHEN estado_pedido COLLATE NOCASE = 'anulado' THEN 1 END),
                    (SELECT COUNT(*) FROM detalle_pedido dp INNER JOIN pedidos p2 ON p2.id_pedido = dp.id_pedido WHERE p2.estado_pedido COLLATE NOCASE <> 'anulado' AND dp.estado_recepcion COLLATE NOCASE IN ('pendiente','parcial')),
                    (SELECT COUNT(*) FROM detalle_pedido WHERE estado_recepcion COLLATE NOCASE = 'recibido'),
                    (SELECT COUNT(*) FROM cotizaciones),
                    COALESCE(SUM(CASE WHEN estado_pedido COLLATE NOCASE <> 'anulado' THEN total_pesos ELSE 0 END), 0),
                    COUNT(CASE WHEN estado_pedido COLLATE NOCASE <> 'anulado' AND planta COLLATE NOCASE = 'PE' AND substr(fecha_pedido, 1, 7) = @mes THEN 1 END),
                    COUNT(CASE WHEN estado_pedido COLLATE NOCASE <> 'anulado' AND planta COLLATE NOCASE = 'TE' AND substr(fecha_pedido, 1, 7) = @mes THEN 1 END),
                    COALESCE(SUM(CASE WHEN estado_pedido COLLATE NOCASE <> 'anulado' AND substr(fecha_pedido, 1, 7) = @mes THEN total_pesos ELSE 0 END), 0),
                    COUNT(CASE WHEN estado_pedido COLLATE NOCASE <> 'anulado' AND planta COLLATE NOCASE = 'PE' AND substr(fecha_pedido, 1, 4) = @anio THEN 1 END),
                    COUNT(CASE WHEN estado_pedido COLLATE NOCASE <> 'anulado' AND planta COLLATE NOCASE = 'TE' AND substr(fecha_pedido, 1, 4) = @anio THEN 1 END),
                    COALESCE(SUM(CASE WHEN estado_pedido COLLATE NOCASE <> 'anulado' AND substr(fecha_pedido, 1, 4) = @anio THEN total_pesos ELSE 0 END), 0),
                    COUNT(CASE WHEN estado_pedido COLLATE NOCASE <> 'anulado' AND UPPER(tramite_pedido) LIKE '%URGENTE%' THEN 1 END),
                    COUNT(CASE WHEN estado_pedido COLLATE NOCASE <> 'anulado' AND UPPER(tramite_pedido) NOT LIKE '%URGENTE%' AND UPPER(tramite_pedido) LIKE '%INMEDIATA%' THEN 1 END),
                    COUNT(CASE WHEN estado_pedido COLLATE NOCASE <> 'anulado' AND UPPER(tramite_pedido) NOT LIKE '%URGENTE%' AND UPPER(tramite_pedido) NOT LIKE '%INMEDIATA%' THEN 1 END),
                    COUNT(CASE WHEN estado_pedido COLLATE NOCASE <> 'anulado' AND TRIM(COALESCE(n_pedido_sap, '')) = '' THEN 1 END)
                FROM pedidos;
                """;
            cmd.Parameters.AddWithValue("@mes", mesPrefix);
            cmd.Parameters.AddWithValue("@anio", anioPrefix);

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
                res.MontoTotalPesosActivos = Math.Round(Convert.ToDecimal(rdr.GetDouble(8), CultureInfo.InvariantCulture), 3, MidpointRounding.AwayFromZero);
                res.PedidosMesPe = rdr.GetInt32(9);
                res.PedidosMesTe = rdr.GetInt32(10);
                res.MontoMesClp = Math.Round(Convert.ToDecimal(rdr.GetDouble(11), CultureInfo.InvariantCulture), 3, MidpointRounding.AwayFromZero);
                res.PedidosAnioPe = rdr.GetInt32(12);
                res.PedidosAnioTe = rdr.GetInt32(13);
                res.MontoAnioClp = Math.Round(Convert.ToDecimal(rdr.GetDouble(14), CultureInfo.InvariantCulture), 3, MidpointRounding.AwayFromZero);
                res.TramiteInstalacionInmediataUrgente = rdr.GetInt32(15);
                res.TramiteInstalacionInmediata = rdr.GetInt32(16);
                res.TramiteRepuesto = rdr.GetInt32(17);
                res.PedidosSinSap = rdr.GetInt32(18);
            }
        }

        // Top 3 proveedores por cantidad de solicitudes activas
        await using (SqliteCommand topCmd = conn.CreateCommand())
        {
            topCmd.CommandText = """
                SELECT MAX(TRIM(asunto_pedido)) AS proveedor,
                       COUNT(*) AS cnt,
                       COALESCE(SUM(total_pesos), 0) AS clp
                FROM pedidos
                WHERE estado_pedido COLLATE NOCASE <> 'anulado'
                  AND TRIM(COALESCE(asunto_pedido, '')) <> ''
                GROUP BY UPPER(TRIM(asunto_pedido))
                ORDER BY cnt DESC, clp DESC
                LIMIT 3;
                """;
            List<string> topParts = [];
            await using SqliteDataReader topRdr = await topCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await topRdr.ReadAsync(ct).ConfigureAwait(false))
            {
                string prov = topRdr.GetString(0).Trim();
                int cnt = topRdr.GetInt32(1);
                decimal clp = Math.Round(Convert.ToDecimal(topRdr.GetDouble(2), CultureInfo.InvariantCulture), 3, MidpointRounding.AwayFromZero);
                if (topParts.Count == 0)
                {
                    res.TopProveedorNombre = prov;
                    res.TopProveedorSolicitudes = cnt;
                    res.TopProveedorMontoClp = clp;
                }

                topParts.Add($"{topParts.Count + 1}. {prov} ({cnt})");
            }

            res.TopProveedoresResumen = string.Join(" · ", topParts);
        }

        // Métricas de proformas y archivos adjuntos (excluye placeholders '0' sin ruta)
        await using (SqliteCommand pfCmd = conn.CreateCommand())
        {
            pfCmd.CommandText = """
                SELECT UPPER(d.id_pedido),
                       CASE
                           WHEN TRIM(COALESCE(d.proforma, '')) IN ('', '0') THEN '(ADJUNTO)'
                           ELSE UPPER(TRIM(d.proforma))
                       END AS prof_key,
                       MAX(CASE WHEN TRIM(COALESCE(d.path_proforma, '')) <> '' THEN 1 ELSE 0 END) AS has_file
                FROM detalle_pedido d
                INNER JOIN pedidos p ON p.id_pedido = d.id_pedido
                WHERE p.estado_pedido COLLATE NOCASE <> 'anulado'
                  AND ((TRIM(COALESCE(d.proforma, '')) <> '' AND TRIM(d.proforma) <> '0') OR TRIM(COALESCE(d.path_proforma, '')) <> '')
                GROUP BY UPPER(d.id_pedido), prof_key;
                """;
            HashSet<string> pedIds = new(StringComparer.OrdinalIgnoreCase);
            int totalPf = 0;
            int pfConArchivo = 0;
            await using SqliteDataReader pfRdr = await pfCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await pfRdr.ReadAsync(ct).ConfigureAwait(false))
            {
                totalPf++;
                pedIds.Add(pfRdr.GetString(0));
                if (pfRdr.GetInt32(2) == 1)
                {
                    pfConArchivo++;
                }
            }

            res.TotalProformasDistintas = totalPf;
            res.ProformasConArchivo = pfConArchivo;
            res.PedidosConProforma = pedIds.Count;
        }

        res.PedidosRecientes = [.. await GetPedidosWithConnectionAsync(conn, null, true, null, null, null, null, null, 12, ct).ConfigureAwait(false)];
        return res;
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
                   MAX(COALESCE(NULLIF(dp.cod_sap, ''), i.cod_sap, '')),
                   MAX(COALESCE(NULLIF(dp.cod_proveedor, ''), i.cod_proveedor, '')),
                   MAX(COALESCE(NULLIF(dp.desc_item, ''), i.desc_item, '')),
                   SUM(dp.cantidad) AS cant_solicitada,
                   COALESCE((SELECT SUM(ir.cantidad) FROM item_recibidos ir WHERE ir.id_pedido = dp.id_pedido AND ir.id_item = dp.id_item), 0) AS recibido
            FROM detalle_pedido dp
            INNER JOIN pedidos p ON p.id_pedido = dp.id_pedido
            LEFT JOIN item i ON i.id_item = dp.id_item
            WHERE dp.id_item = @idItem
              AND p.estado_pedido COLLATE NOCASE <> 'anulado'
            GROUP BY p.id_pedido, p.n_pedido_sap, p.fecha_pedido, dp.id_pedido, dp.id_item
            HAVING MAX(CASE WHEN dp.estado_recepcion COLLATE NOCASE IN ('pendiente', 'parcial') THEN 1 ELSE 0 END) = 1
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

    public async Task<IReadOnlyList<RepuestoItem>> SearchItemsAsync(CampoBusquedaItem campo, string? texto, int maxRows = 500, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        return await SearchItemsWithConnectionAsync(conn, campo, texto, maxRows, ct).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<RepuestoItem>> SearchItemsWithConnectionAsync(
        SqliteConnection conn,
        CampoBusquedaItem campo,
        string? texto,
        int maxRows,
        CancellationToken ct)
    {
        int safeLimit = Math.Clamp(maxRows <= 0 ? 500 : maxRows, 1, 5000);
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
            where = $"WHERE {col} LIKE @q COLLATE NOCASE ESCAPE '\\'";
            cmd.Parameters.AddWithValue("@q", $"%{EscapeLikePattern(q)}%");
        }

        cmd.CommandText = $"""
            SELECT id_item, cod_sap, cod_proveedor, desc_item, d_stock_unidad, dias_entrega, prioridad_item, actualizado_en_utc
            FROM item
            {where}
            ORDER BY id_item DESC
            LIMIT @limit;
            """;
        cmd.Parameters.AddWithValue("@limit", safeLimit);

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
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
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
            int affected = await ExecuteTxAsync(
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

            if (affected == 0)
            {
                throw new InvalidOperationException($"No existe el repuesto #{item.IdItem}.");
            }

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
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        string nom = grupo.Nombre.Trim();

        await using (SqliteCommand dupCmd = conn.CreateCommand())
        {
            dupCmd.Transaction = tx;
            dupCmd.CommandText = "SELECT COUNT(*) FROM grupos WHERE desc_grupo = @nom COLLATE NOCASE AND id_grupo <> @id;";
            dupCmd.Parameters.AddWithValue("@nom", nom);
            dupCmd.Parameters.AddWithValue("@id", grupo.IdGrupo);
            long exists = Convert.ToInt64(await dupCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
            if (exists > 0)
            {
                throw new InvalidOperationException($"Ya existe un grupo llamado '{nom}'.");
            }
        }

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
            int affected = await ExecuteTxAsync(conn, tx, "UPDATE grupos SET desc_grupo = @nom WHERE id_grupo = @id;", ct, ("@id", grupo.IdGrupo), ("@nom", nom)).ConfigureAwait(false);
            if (affected == 0)
            {
                throw new InvalidOperationException($"No existe el grupo #{grupo.IdGrupo}.");
            }

            await AddAuditTxAsync(conn, tx, usuario, "ACTUALIZAR_GRUPO", "Grupos", grupo.IdGrupo.ToString(CultureInfo.InvariantCulture), nom, ct).ConfigureAwait(false);
        }

        grupo.Nombre = nom;
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return grupo;
    }

    public async Task DeleteGrupoAsync(int idGrupo, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        int affected = await ExecuteTxAsync(conn, tx, "DELETE FROM grupos WHERE id_grupo = @id;", ct, ("@id", idGrupo)).ConfigureAwait(false);
        if (affected > 0)
        {
            await AddAuditTxAsync(conn, tx, usuario, "ELIMINAR_GRUPO", "Grupos", idGrupo.ToString(CultureInfo.InvariantCulture), "Grupo eliminado", ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task AssignItemsToGrupoAsync(int idGrupo, IEnumerable<int> itemIds, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);

        await using (SqliteCommand chkGrp = conn.CreateCommand())
        {
            chkGrp.Transaction = tx;
            chkGrp.CommandText = "SELECT COUNT(*) FROM grupos WHERE id_grupo = @g;";
            chkGrp.Parameters.AddWithValue("@g", idGrupo);
            if (Convert.ToInt64(await chkGrp.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) == 0)
            {
                throw new InvalidOperationException($"No existe el grupo #{idGrupo}.");
            }
        }

        int inserted = 0;
        await using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT OR IGNORE INTO grupos_item(id_grupo, id_item, cod_sap) SELECT @g, id_item, cod_sap FROM item WHERE id_item = @i;";
            cmd.Parameters.Add("@g", SqliteType.Integer).Value = idGrupo;
            SqliteParameter pItem = cmd.Parameters.Add("@i", SqliteType.Integer);
            cmd.Prepare();

            foreach (int idItem in itemIds.Distinct())
            {
                if (idItem <= 0)
                {
                    continue;
                }

                pItem.Value = idItem;
                inserted += await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }

        if (inserted > 0)
        {
            await AddAuditTxAsync(conn, tx, usuario, "ASIGNAR_GRUPO", "GruposItem", idGrupo.ToString(CultureInfo.InvariantCulture), $"{inserted} ítems nuevos asociados", ct).ConfigureAwait(false);
        }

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
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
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
            int affected = await ExecuteTxAsync(conn, tx, "UPDATE destino_item SET desc_destino = @nom WHERE id_destino = @id;", ct, ("@id", destino.IdDestino), ("@nom", nom)).ConfigureAwait(false);
            if (affected == 0)
            {
                throw new InvalidOperationException($"No existe el destino #{destino.IdDestino}.");
            }

            await AddAuditTxAsync(conn, tx, usuario, "ACTUALIZAR_DESTINO", "DestinoItem", destino.IdDestino.ToString(CultureInfo.InvariantCulture), nom, ct).ConfigureAwait(false);
        }

        destino.Nombre = nom;
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return destino;
    }

    public async Task AssignDestinoToItemAsync(int idItem, int idDestino, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);

        int inserted = await ExecuteTxAsync(
            conn,
            tx,
            """
            INSERT OR IGNORE INTO destinos_item(id_item, id_destino)
            SELECT @i, @d
            WHERE EXISTS (SELECT 1 FROM item WHERE id_item = @i)
              AND EXISTS (SELECT 1 FROM destino_item WHERE id_destino = @d);
            """,
            ct,
            ("@i", idItem),
            ("@d", idDestino)).ConfigureAwait(false);

        if (inserted > 0)
        {
            await AddAuditTxAsync(conn, tx, usuario, "ASIGNAR_DESTINO", "DestinosItem", $"{idItem}:{idDestino}", "Destino asignado a ítem", ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task RemoveDestinoFromItemAsync(int idItem, int idDestino, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        int deleted = await ExecuteTxAsync(conn, tx, "DELETE FROM destinos_item WHERE id_item = @i AND id_destino = @d;", ct, ("@i", idItem), ("@d", idDestino)).ConfigureAwait(false);
        if (deleted > 0)
        {
            await AddAuditTxAsync(conn, tx, usuario, "QUITAR_DESTINO", "DestinosItem", $"{idItem}:{idDestino}", "Destino desvinculado", ct).ConfigureAwait(false);
        }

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
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);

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
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        int deleted = await ExecuteTxAsync(conn, tx, "DELETE FROM costos_item WHERE id_item = @i AND id_costo = @c;", ct, ("@i", idItem), ("@c", idCosto)).ConfigureAwait(false);
        if (deleted > 0)
        {
            await AddAuditTxAsync(conn, tx, usuario, "ELIMINAR_COSTO", "CostosItem", $"{idItem}:{idCosto}", "Registro de costo eliminado", ct).ConfigureAwait(false);
        }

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
