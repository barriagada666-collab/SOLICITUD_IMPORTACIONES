using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Infrastructure.Persistence;

public sealed partial class SqliteImportacionesRepository
{
    public async Task<IReadOnlyList<Cotizacion>> GetCotizacionesAsync(CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id_cotizacion, fecha_cotizacion, proveedor, direccion, contacto, correo_contacto, fono_fax_contacto, observacion
            FROM cotizaciones
            ORDER BY id_cotizacion DESC;
            """;

        List<Cotizacion> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new Cotizacion
            {
                IdCotizacion = rdr.GetInt32(0),
                FechaCotizacion = DomainNormalizer.ParseLegacyDate(rdr.GetString(1)),
                Proveedor = rdr.GetString(2),
                Direccion = rdr.GetString(3),
                Contacto = rdr.GetString(4),
                CorreoContacto = rdr.GetString(5),
                FonoFaxContacto = rdr.GetString(6),
                Observacion = rdr.GetString(7)
            });
        }

        return list;
    }

    public async Task<Cotizacion?> GetCotizacionCompletaAsync(int idCotizacion, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id_cotizacion, fecha_cotizacion, proveedor, direccion, contacto, correo_contacto, fono_fax_contacto, observacion
            FROM cotizaciones WHERE id_cotizacion = @id;
            """;
        cmd.Parameters.AddWithValue("@id", idCotizacion);

        Cotizacion? cot = null;
        await using (SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
        {
            if (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                cot = new Cotizacion
                {
                    IdCotizacion = rdr.GetInt32(0),
                    FechaCotizacion = DomainNormalizer.ParseLegacyDate(rdr.GetString(1)),
                    Proveedor = rdr.GetString(2),
                    Direccion = rdr.GetString(3),
                    Contacto = rdr.GetString(4),
                    CorreoContacto = rdr.GetString(5),
                    FonoFaxContacto = rdr.GetString(6),
                    Observacion = rdr.GetString(7)
                };
            }
        }

        if (cot is null)
        {
            return null;
        }

        await using SqliteCommand detCmd = conn.CreateCommand();
        detCmd.CommandText = """
            SELECT dc.id_cotizacion, dc.id_item, dc.posicion,
                   COALESCE(NULLIF(dc.cod_sap, ''), i.cod_sap, ''),
                   COALESCE(NULLIF(dc.cod_proveedor, ''), i.cod_proveedor, ''),
                   COALESCE(NULLIF(dc.desc_item, ''), i.desc_item, ''),
                   dc.cantidad, dc.nombre_anexo, dc.ruta_anexo
            FROM detalle_cotizacion dc
            LEFT JOIN item i ON i.id_item = dc.id_item
            WHERE dc.id_cotizacion = @id
            ORDER BY dc.posicion ASC, dc.id_item ASC;
            """;
        detCmd.Parameters.AddWithValue("@id", idCotizacion);

        await using SqliteDataReader dr = await detCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await dr.ReadAsync(ct).ConfigureAwait(false))
        {
            cot.Detalles.Add(new DetalleCotizacion
            {
                IdCotizacion = dr.GetInt32(0),
                IdItem = dr.GetInt32(1),
                Posicion = dr.GetInt32(2),
                CodSap = dr.GetString(3),
                CodProveedor = dr.GetString(4),
                Descripcion = dr.GetString(5),
                Cantidad = Convert.ToDecimal(dr.GetDouble(6)),
                NombreAnexo = dr.GetString(7),
                RutaAnexo = dr.GetString(8)
            });
        }

        return cot;
    }

    public async Task<int> GetNextCotizacionIdAsync(CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(MAX(id_cotizacion), 0) + 1 FROM cotizaciones;";
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
    }

    public Task<Cotizacion> SaveCotizacionAsync(Cotizacion cotizacion, string usuario, CancellationToken ct = default) =>
        SaveCotizacionAsync(cotizacion, usuario, syncCatalogItems: false, ct: ct);

    public async Task<Cotizacion> SaveCotizacionAsync(Cotizacion cotizacion, string usuario, bool syncCatalogItems, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);

        bool esNuevo = cotizacion.IdCotizacion <= 0;
        if (esNuevo)
        {
            await using SqliteCommand maxCmd = conn.CreateCommand();
            maxCmd.Transaction = tx;
            maxCmd.CommandText = "SELECT COALESCE(MAX(id_cotizacion), 0) + 1 FROM cotizaciones;";
            cotizacion.IdCotizacion = Convert.ToInt32(await maxCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }

        await ExecuteTxAsync(
            conn,
            tx,
            """
            INSERT INTO cotizaciones(id_cotizacion, fecha_cotizacion, proveedor, direccion, contacto, correo_contacto, fono_fax_contacto, observacion)
            VALUES(@id, @fec, @prov, @dir, @con, @cor, @fon, @obs)
            ON CONFLICT(id_cotizacion) DO UPDATE SET
                fecha_cotizacion = excluded.fecha_cotizacion,
                proveedor = excluded.proveedor,
                direccion = excluded.direccion,
                contacto = excluded.contacto,
                correo_contacto = excluded.correo_contacto,
                fono_fax_contacto = excluded.fono_fax_contacto,
                observacion = excluded.observacion;
            """,
            ct,
            ("@id", cotizacion.IdCotizacion),
            ("@fec", cotizacion.FechaCotizacion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("@prov", cotizacion.Proveedor.Trim()),
            ("@dir", cotizacion.Direccion.Trim()),
            ("@con", cotizacion.Contacto.Trim()),
            ("@cor", cotizacion.CorreoContacto.Trim()),
            ("@fon", cotizacion.FonoFaxContacto.Trim()),
            ("@obs", cotizacion.Observacion.Trim())).ConfigureAwait(false);

        await ExecuteTxAsync(conn, tx, "DELETE FROM detalle_cotizacion WHERE id_cotizacion = @id;", ct, ("@id", cotizacion.IdCotizacion)).ConfigureAwait(false);

        await using (SqliteCommand insDet = conn.CreateCommand())
        {
            insDet.Transaction = tx;
            insDet.CommandText = """
                INSERT INTO detalle_cotizacion(id_cotizacion, id_item, posicion, cod_sap, cod_proveedor, desc_item, cantidad, nombre_anexo, ruta_anexo)
                VALUES(@idc, @idi, @pos, @sap, @prov, @desc, @cant, @na, @ra);
                """;
            insDet.Parameters.Add("@idc", SqliteType.Integer).Value = cotizacion.IdCotizacion;
            SqliteParameter pIdi = insDet.Parameters.Add("@idi", SqliteType.Integer);
            SqliteParameter pPos = insDet.Parameters.Add("@pos", SqliteType.Integer);
            SqliteParameter pSap = insDet.Parameters.Add("@sap", SqliteType.Text);
            SqliteParameter pProv = insDet.Parameters.Add("@prov", SqliteType.Text);
            SqliteParameter pDesc = insDet.Parameters.Add("@desc", SqliteType.Text);
            SqliteParameter pCant = insDet.Parameters.Add("@cant", SqliteType.Real);
            SqliteParameter pNa = insDet.Parameters.Add("@na", SqliteType.Text);
            SqliteParameter pRa = insDet.Parameters.Add("@ra", SqliteType.Text);
            insDet.Prepare();

            int pos = 1;
            foreach (DetalleCotizacion det in cotizacion.Detalles)
            {
                det.IdCotizacion = cotizacion.IdCotizacion;
                det.Posicion = pos++;
                pIdi.Value = det.IdItem;
                pPos.Value = det.Posicion;
                pSap.Value = det.CodSap.Trim();
                pProv.Value = det.CodProveedor.Trim();
                pDesc.Value = det.Descripcion.Trim();
                pCant.Value = (double)det.Cantidad;
                pNa.Value = det.NombreAnexo.Trim();
                pRa.Value = det.RutaAnexo.Trim();
                await insDet.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }

        if (syncCatalogItems)
        {
            string cotNow = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            await SyncCatalogItemsTxAsync(
                conn,
                tx,
                cotizacion.Detalles.Select(d => (d.IdItem, d.CodSap, d.CodProveedor, d.Descripcion)),
                cotNow,
                usuario,
                ct).ConfigureAwait(false);
        }

        await AddAuditTxAsync(conn, tx, usuario, esNuevo ? "CREAR_COTIZACION" : "ACTUALIZAR_COTIZACION", "Cotizaciones", cotizacion.IdCotizacion.ToString(CultureInfo.InvariantCulture), $"{cotizacion.Proveedor} ({cotizacion.Detalles.Count} ítems)", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return cotizacion;
    }

    public async Task DeleteCotizacionAsync(int idCotizacion, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        int affected = await ExecuteTxAsync(conn, tx, "DELETE FROM cotizaciones WHERE id_cotizacion = @id;", ct, ("@id", idCotizacion)).ConfigureAwait(false);
        if (affected > 0)
        {
            await AddAuditTxAsync(conn, tx, usuario, "ELIMINAR_COTIZACION", "Cotizaciones", idCotizacion.ToString(CultureInfo.InvariantCulture), "Cotización eliminada", ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<PedidoImportacion>> GetPedidosAsync(
        PlantaCodigo? planta = null,
        bool incluirAnulados = true,
        string? filtro = null,
        EstadoPedido? estado = null,
        TipoTramite? tramite = null,
        DateOnly? desde = null,
        DateOnly? hasta = null,
        int? limit = null,
        CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        return await GetPedidosWithConnectionAsync(conn, planta, incluirAnulados, filtro, estado, tramite, desde, hasta, limit, ct).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<PedidoImportacion>> GetPedidosWithConnectionAsync(
        SqliteConnection conn,
        PlantaCodigo? planta,
        bool incluirAnulados,
        string? filtro,
        EstadoPedido? estado,
        TipoTramite? tramite,
        DateOnly? desde,
        DateOnly? hasta,
        int? limit,
        CancellationToken ct)
    {
        await using SqliteCommand cmd = conn.CreateCommand();

        List<string> where = [];
        if (planta.HasValue)
        {
            where.Add("p.planta COLLATE NOCASE = @pl");
            cmd.Parameters.AddWithValue("@pl", planta.Value.ToString());
        }

        if (!incluirAnulados)
        {
            where.Add("p.estado_pedido COLLATE NOCASE <> 'anulado'");
        }

        if (estado.HasValue)
        {
            switch (estado.Value)
            {
                case EstadoPedido.Anulado:
                    where.Add("p.estado_pedido COLLATE NOCASE = 'anulado'");
                    break;
                case EstadoPedido.Completado:
                    where.Add("p.estado_pedido COLLATE NOCASE IN ('completado', 'recibido')");
                    break;
                case EstadoPedido.Pendiente:
                    where.Add("p.estado_pedido COLLATE NOCASE = 'pendiente'");
                    break;
                default:
                    where.Add("p.estado_pedido COLLATE NOCASE NOT IN ('anulado', 'completado', 'recibido', 'pendiente')");
                    break;
            }
        }

        if (tramite.HasValue)
        {
            switch (tramite.Value)
            {
                case TipoTramite.InstalacionInmediataUrgente:
                    where.Add("p.tramite_pedido LIKE '%URGENTE%' COLLATE NOCASE");
                    break;
                case TipoTramite.InstalacionInmediata:
                    where.Add("(p.tramite_pedido COLLATE NOCASE = 'INSTALACION INMEDIATA' OR p.tramite_pedido COLLATE NOCASE = 'INSTALACIÓN INMEDIATA')");
                    break;
                default:
                    where.Add("p.tramite_pedido COLLATE NOCASE = @tra");
                    cmd.Parameters.AddWithValue("@tra", DomainNormalizer.ToDisplayText(tramite.Value));
                    break;
            }
        }

        if (desde.HasValue)
        {
            where.Add("p.fecha_pedido >= @desde");
            cmd.Parameters.AddWithValue("@desde", desde.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        if (hasta.HasValue)
        {
            where.Add("p.fecha_pedido <= @hasta");
            cmd.Parameters.AddWithValue("@hasta", hasta.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        string q = (filtro ?? string.Empty).Trim();
        if (!string.IsNullOrEmpty(q))
        {
            where.Add("(p.id_pedido LIKE @q COLLATE NOCASE ESCAPE '\\' OR p.asunto_pedido LIKE @q COLLATE NOCASE ESCAPE '\\' OR p.n_pedido_sap LIKE @q COLLATE NOCASE ESCAPE '\\' OR p.creado_por LIKE @q COLLATE NOCASE ESCAPE '\\')");
            cmd.Parameters.AddWithValue("@q", $"%{EscapeLikePattern(q)}%");
        }

        string whereSql = where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : string.Empty;
        string limitSql = limit.HasValue && limit.Value > 0 ? "LIMIT @lim" : string.Empty;
        if (!string.IsNullOrEmpty(limitSql))
        {
            cmd.Parameters.AddWithValue("@lim", limit!.Value);
        }

        cmd.CommandText = $"""
            SELECT p.id_pedido, p.planta, p.fecha_pedido, p.estado_pedido, p.tramite_pedido, p.asunto_pedido, p.moneda_principal,
                   p.subtotal, p.desc_costo_a1, p.valor_costo_a1, p.desc_costo_a2, p.valor_costo_a2, p.desc_costo_a3, p.valor_costo_a3, p.desc_costo_a4, p.valor_costo_a4,
                   p.total, p.dkk_usd_observado, p.usd_euro_observado, p.usd_clp_observado, p.total_pesos, p.id_consulta, p.n_pedido_sap, p.creado_por, p.actualizado_en_utc,
                   p.de_remitentes, p.para_destinatario, p.cc_destinatario,
                   COALESCE(agg.cant_lineas, 0) AS cant_lineas,
                   COALESCE(agg.recibidas, 0) AS recibidas
            FROM pedidos p
            LEFT JOIN (
                SELECT id_pedido,
                       COUNT(*) AS cant_lineas,
                       SUM(CASE WHEN estado_recepcion COLLATE NOCASE = 'recibido' THEN 1 ELSE 0 END) AS recibidas
                FROM detalle_pedido
                GROUP BY id_pedido
            ) agg ON agg.id_pedido = p.id_pedido
            {whereSql}
            ORDER BY p.fecha_pedido DESC, p.id_pedido DESC
            {limitSql};
            """;

        List<PedidoImportacion> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            PedidoImportacion item = ReadPedidoHeader(rdr);
            item.CantidadLineas = rdr.GetInt32(28);
            item.LineasRecibidas = rdr.GetInt32(29);
            list.Add(item);
        }

        return list;
    }

    public async Task<PedidoImportacion?> GetPedidoCompletoAsync(string idPedido, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id_pedido, planta, fecha_pedido, estado_pedido, tramite_pedido, asunto_pedido, moneda_principal,
                   subtotal, desc_costo_a1, valor_costo_a1, desc_costo_a2, valor_costo_a2, desc_costo_a3, valor_costo_a3, desc_costo_a4, valor_costo_a4,
                   total, dkk_usd_observado, usd_euro_observado, usd_clp_observado, total_pesos, id_consulta, n_pedido_sap, creado_por, actualizado_en_utc,
                   de_remitentes, para_destinatario, cc_destinatario
            FROM pedidos WHERE id_pedido = @id;
            """;
        cmd.Parameters.AddWithValue("@id", idPedido);

        PedidoImportacion? pedido = null;
        await using (SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
        {
            if (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                pedido = ReadPedidoHeader(rdr);
            }
        }

        if (pedido is null)
        {
            return null;
        }

        Dictionary<int, decimal> receivedByItem = [];
        await using (SqliteCommand recCmd = conn.CreateCommand())
        {
            recCmd.CommandText = "SELECT id_item, COALESCE(SUM(cantidad), 0) FROM item_recibidos WHERE id_pedido = @id GROUP BY id_item;";
            recCmd.Parameters.AddWithValue("@id", idPedido);
            await using SqliteDataReader rdrRec = await recCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdrRec.ReadAsync(ct).ConfigureAwait(false))
            {
                receivedByItem[rdrRec.GetInt32(0)] = Convert.ToDecimal(rdrRec.GetDouble(1));
            }
        }

        await using SqliteCommand detCmd = conn.CreateCommand();
        detCmd.CommandText = """
            SELECT dp.id_pedido, dp.id_item, dp.posicion,
                   COALESCE(NULLIF(dp.cod_sap, ''), i.cod_sap, ''),
                   COALESCE(NULLIF(dp.cod_proveedor, ''), i.cod_proveedor, ''),
                   COALESCE(NULLIF(dp.desc_item, ''), i.desc_item, ''),
                   dp.destino_item, dp.proforma, dp.path_proforma,
                   dp.cantidad, dp.costo_item, dp.moneda, dp.estado_recepcion, dp.fecha_recepcion
            FROM detalle_pedido dp
            LEFT JOIN item i ON i.id_item = dp.id_item
            WHERE dp.id_pedido = @id
            ORDER BY dp.posicion ASC;
            """;
        detCmd.Parameters.AddWithValue("@id", idPedido);

        await using SqliteDataReader dr = await detCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await dr.ReadAsync(ct).ConfigureAwait(false))
        {
            string fRec = dr.GetString(13);
            pedido.Detalles.Add(new DetallePedido
            {
                IdPedido = dr.GetString(0),
                IdItem = dr.GetInt32(1),
                Posicion = dr.GetInt32(2),
                CodSap = dr.GetString(3),
                CodProveedor = dr.GetString(4),
                Descripcion = dr.GetString(5),
                Destino = dr.GetString(6),
                Proforma = dr.GetString(7),
                PathProforma = dr.GetString(8),
                Cantidad = Convert.ToDecimal(dr.GetDouble(9)),
                CostoUnitario = Convert.ToDecimal(dr.GetDouble(10)),
                Moneda = DomainNormalizer.ParseMoneda(dr.GetString(11)),
                EstadoRecepcion = DomainNormalizer.ParseEstadoRecepcion(dr.GetString(12)),
                FechaRecepcion = string.IsNullOrWhiteSpace(fRec) ? null : DomainNormalizer.ParseLegacyDate(fRec)
            });
        }

        // Distribuir lo recibido en item_recibidos secuencialmente por posición (sin duplicar si hay múltiples líneas del mismo IdItem)
        Dictionary<int, int> lastIdxByItem = [];
        for (int i = 0; i < pedido.Detalles.Count; i++)
        {
            lastIdxByItem[pedido.Detalles[i].IdItem] = i;
        }

        for (int i = 0; i < pedido.Detalles.Count; i++)
        {
            DetallePedido d = pedido.Detalles[i];
            if (!receivedByItem.TryGetValue(d.IdItem, out decimal rem) || rem <= 0m)
            {
                d.CantidadRecibida = 0m;
                continue;
            }

            decimal allocated = i == lastIdxByItem[d.IdItem] ? rem : Math.Min(d.Cantidad, rem);
            d.CantidadRecibida = allocated;
            receivedByItem[d.IdItem] = Math.Max(0m, rem - allocated);
        }

        await using (SqliteCommand profCmd = conn.CreateCommand())
        {
            profCmd.CommandText = "SELECT proforma, path_proforma FROM pedido_proforma WHERE id_pedido = @id ORDER BY id;";
            profCmd.Parameters.AddWithValue("@id", idPedido);
            await using SqliteDataReader rdrProf = await profCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdrProf.ReadAsync(ct).ConfigureAwait(false))
            {
                pedido.ProformasAdicionales.Add((rdrProf.GetString(0), rdrProf.GetString(1)));
            }
        }

        return pedido;
    }

    public async Task<string> GetNextPedidoIdAsync(PlantaCodigo planta, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        return await GenerateNextOrderIdAsync(conn, null, planta, ct).ConfigureAwait(false);
    }

    private static async Task<string> GenerateNextOrderIdAsync(SqliteConnection conn, SqliteTransaction? tx, PlantaCodigo planta, CancellationToken ct)
    {
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT id_pedido FROM pedidos WHERE id_pedido LIKE @pref COLLATE NOCASE ESCAPE '\\';";
        cmd.Parameters.AddWithValue("@pref", $"{planta}-%");
        List<string> ids = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            ids.Add(rdr.GetString(0));
        }

        return DomainNormalizer.BuildNextOrderId(planta, ids);
    }

    public Task<PedidoImportacion> SavePedidoAsync(PedidoImportacion pedido, bool esNuevo, string usuario, CancellationToken ct = default) =>
        SavePedidoAsync(pedido, esNuevo, usuario, syncCatalogItems: false, ct: ct);

    public async Task<PedidoImportacion> SavePedidoAsync(PedidoImportacion pedido, bool esNuevo, string usuario, bool syncCatalogItems, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);

        if (esNuevo)
        {
            if (string.IsNullOrWhiteSpace(pedido.IdPedido))
            {
                pedido.IdPedido = await GenerateNextOrderIdAsync(conn, tx, pedido.Planta, ct).ConfigureAwait(false);
            }
            else
            {
                await using SqliteCommand existsCmd = conn.CreateCommand();
                existsCmd.Transaction = tx;
                existsCmd.CommandText = "SELECT COUNT(*) FROM pedidos WHERE id_pedido = @id;";
                existsCmd.Parameters.AddWithValue("@id", pedido.IdPedido.Trim());
                if (Convert.ToInt64(await existsCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) > 0)
                {
                    throw new InvalidOperationException($"Ya existe una solicitud registrada con el N° '{pedido.IdPedido.Trim()}'.");
                }
            }
        }

        string idPedidoNorm = pedido.IdPedido.Trim();
        pedido.IdPedido = idPedidoNorm;
        string now = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        pedido.ActualizadoEnUtc = now;

        if (!esNuevo)
        {
            await using SqliteCommand origCmd = conn.CreateCommand();
            origCmd.Transaction = tx;
            origCmd.CommandText = "SELECT creado_por FROM pedidos WHERE id_pedido = @id;";
            origCmd.Parameters.AddWithValue("@id", idPedidoNorm);
            object? origCreator = await origCmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
            if (origCreator is not null and not DBNull)
            {
                pedido.CreadoPor = Convert.ToString(origCreator, CultureInfo.InvariantCulture) ?? pedido.CreadoPor;
            }
        }
        else if (string.IsNullOrWhiteSpace(pedido.CreadoPor))
        {
            pedido.CreadoPor = usuario;
        }

        await ExecuteTxAsync(
            conn,
            tx,
            """
            INSERT INTO pedidos(
                id_pedido, planta, fecha_pedido, estado_pedido, tramite_pedido, asunto_pedido, moneda_principal,
                subtotal, desc_costo_a1, valor_costo_a1, desc_costo_a2, valor_costo_a2, desc_costo_a3, valor_costo_a3, desc_costo_a4, valor_costo_a4,
                total, dkk_usd_observado, usd_euro_observado, usd_clp_observado, total_pesos, id_consulta, n_pedido_sap, creado_por, actualizado_en_utc,
                de_remitentes, para_destinatario, cc_destinatario)
            VALUES(
                @id, @pl, @fec, @est, @tra, @asu, @mon,
                @sub, @da1, @va1, @da2, @va2, @da3, @va3, @da4, @va4,
                @tot, @dkk, @eur, @clp, @totp, @idc, @sap, @usr, @ts,
                @derem, @para, @cc)
            ON CONFLICT(id_pedido) DO UPDATE SET
                planta = excluded.planta,
                fecha_pedido = excluded.fecha_pedido,
                estado_pedido = excluded.estado_pedido,
                tramite_pedido = excluded.tramite_pedido,
                asunto_pedido = excluded.asunto_pedido,
                moneda_principal = excluded.moneda_principal,
                subtotal = excluded.subtotal,
                desc_costo_a1 = excluded.desc_costo_a1,
                valor_costo_a1 = excluded.valor_costo_a1,
                desc_costo_a2 = excluded.desc_costo_a2,
                valor_costo_a2 = excluded.valor_costo_a2,
                desc_costo_a3 = excluded.desc_costo_a3,
                valor_costo_a3 = excluded.valor_costo_a3,
                desc_costo_a4 = excluded.desc_costo_a4,
                valor_costo_a4 = excluded.valor_costo_a4,
                total = excluded.total,
                dkk_usd_observado = excluded.dkk_usd_observado,
                usd_euro_observado = excluded.usd_euro_observado,
                usd_clp_observado = excluded.usd_clp_observado,
                total_pesos = excluded.total_pesos,
                n_pedido_sap = excluded.n_pedido_sap,
                actualizado_en_utc = excluded.actualizado_en_utc,
                de_remitentes = excluded.de_remitentes,
                para_destinatario = excluded.para_destinatario,
                cc_destinatario = excluded.cc_destinatario;
            """,
            ct,
            ("@id", idPedidoNorm),
            ("@pl", pedido.Planta.ToString()),
            ("@fec", pedido.FechaPedido.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("@est", ToDbEstadoPedido(pedido.EstadoPedido)),
            ("@tra", DomainNormalizer.ToDisplayText(pedido.Tramite)),
            ("@asu", pedido.AsuntoProveedor.Trim()),
            ("@mon", pedido.MonedaPrincipal.ToString()),
            ("@sub", (double)pedido.Subtotal),
            ("@da1", pedido.DescCostoA1.Trim()),
            ("@va1", (double)pedido.ValorCostoA1),
            ("@da2", pedido.DescCostoA2.Trim()),
            ("@va2", (double)pedido.ValorCostoA2),
            ("@da3", pedido.DescCostoA3.Trim()),
            ("@va3", (double)pedido.ValorCostoA3),
            ("@da4", pedido.DescCostoA4.Trim()),
            ("@va4", (double)pedido.ValorCostoA4),
            ("@tot", (double)pedido.Total),
            ("@dkk", (double)pedido.TasaDkkLibraUsd),
            ("@eur", (double)pedido.TasaUsdEuro),
            ("@clp", (double)pedido.TasaClp),
            ("@totp", (double)pedido.TotalPesos),
            ("@idc", pedido.IdConsulta),
            ("@sap", pedido.NumeroPedidoSap.Trim()),
            ("@usr", pedido.CreadoPor),
            ("@ts", now),
            ("@derem", pedido.DeRemitentes.Trim()),
            ("@para", pedido.ParaDestinatario.Trim()),
            ("@cc", pedido.CcDestinatario.Trim())).ConfigureAwait(false);

        // Protege ítems ya recepcionados contra eliminación o reducción por debajo de lo ingresado
        Dictionary<int, decimal> receivedByItem = [];
        await using (SqliteCommand recCmd = conn.CreateCommand())
        {
            recCmd.Transaction = tx;
            recCmd.CommandText = "SELECT id_item, SUM(cantidad) FROM item_recibidos WHERE id_pedido = @id GROUP BY id_item;";
            recCmd.Parameters.AddWithValue("@id", idPedidoNorm);
            await using SqliteDataReader rdr = await recCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                receivedByItem[rdr.GetInt32(0)] = Convert.ToDecimal(rdr.GetDouble(1));
            }
        }

        Dictionary<int, decimal> newSumByItem = pedido.Detalles
            .GroupBy(d => d.IdItem)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Cantidad));

        foreach (KeyValuePair<int, decimal> kv in receivedByItem)
        {
            if (kv.Value <= 0m) continue;
            if (!newSumByItem.TryGetValue(kv.Key, out decimal solicitedTotal))
            {
                throw new InvalidOperationException($"No es posible quitar el ítem #{kv.Key} porque registra recepciones físicas en bodega ({kv.Value:0.##}).");
            }

            if (solicitedTotal + 0.0001m < kv.Value)
            {
                throw new InvalidOperationException($"No es posible reducir la cantidad del ítem #{kv.Key} a {solicitedTotal:0.##} porque ya registra {kv.Value:0.##} recibidos en bodega.");
            }
        }

        await ExecuteTxAsync(conn, tx, "DELETE FROM detalle_pedido WHERE id_pedido = @id;", ct, ("@id", idPedidoNorm)).ConfigureAwait(false);
        await ExecuteTxAsync(conn, tx, "DELETE FROM pedido_proforma WHERE id_pedido = @id;", ct, ("@id", idPedidoNorm)).ConfigureAwait(false);

        Dictionary<int, decimal> remainingToAllocate = new(receivedByItem);
        HashSet<(string Proforma, string Path)> proformasSeen = [];

        await using (SqliteCommand insDet = conn.CreateCommand())
        {
            insDet.Transaction = tx;
            insDet.CommandText = """
                INSERT INTO detalle_pedido(id_pedido, id_item, posicion, cod_sap, cod_proveedor, desc_item, destino_item, proforma, path_proforma, cantidad, costo_item, moneda, estado_recepcion, fecha_recepcion)
                VALUES(@idp, @idi, @pos, @sap, @prov, @desc, @dest, @prof, @path, @cant, @cost, @mon, @est, @frec);
                """;
            SqliteParameter pIdp = insDet.Parameters.Add("@idp", SqliteType.Text);
            SqliteParameter pIdi = insDet.Parameters.Add("@idi", SqliteType.Integer);
            SqliteParameter pPos = insDet.Parameters.Add("@pos", SqliteType.Integer);
            SqliteParameter pSap = insDet.Parameters.Add("@sap", SqliteType.Text);
            SqliteParameter pProv = insDet.Parameters.Add("@prov", SqliteType.Text);
            SqliteParameter pDesc = insDet.Parameters.Add("@desc", SqliteType.Text);
            SqliteParameter pDest = insDet.Parameters.Add("@dest", SqliteType.Text);
            SqliteParameter pProf = insDet.Parameters.Add("@prof", SqliteType.Text);
            SqliteParameter pPath = insDet.Parameters.Add("@path", SqliteType.Text);
            SqliteParameter pCant = insDet.Parameters.Add("@cant", SqliteType.Real);
            SqliteParameter pCost = insDet.Parameters.Add("@cost", SqliteType.Real);
            SqliteParameter pMon = insDet.Parameters.Add("@mon", SqliteType.Text);
            SqliteParameter pEst = insDet.Parameters.Add("@est", SqliteType.Text);
            SqliteParameter pFrec = insDet.Parameters.Add("@frec", SqliteType.Text);
            insDet.Prepare();

            await using SqliteCommand insProf = conn.CreateCommand();
            insProf.Transaction = tx;
            insProf.CommandText = "INSERT INTO pedido_proforma(id_pedido, proforma, path_proforma) VALUES(@idp, @p, @pa);";
            SqliteParameter ppIdp = insProf.Parameters.Add("@idp", SqliteType.Text);
            SqliteParameter ppP = insProf.Parameters.Add("@p", SqliteType.Text);
            SqliteParameter ppPa = insProf.Parameters.Add("@pa", SqliteType.Text);
            insProf.Prepare();

            int pos = 1;
            foreach (DetallePedido det in pedido.Detalles)
            {
                det.IdPedido = idPedidoNorm;
                det.Posicion = pos++;

                decimal rem = remainingToAllocate.GetValueOrDefault(det.IdItem);
                decimal lineRec = Math.Min(det.Cantidad, rem);
                if (rem > 0m)
                {
                    remainingToAllocate[det.IdItem] = Math.Max(0m, rem - lineRec);
                }

                EstadoRecepcion estadoRec;
                if (pedido.EstadoPedido == EstadoPedido.Anulado)
                {
                    estadoRec = EstadoRecepcion.Anulado;
                }
                else if (lineRec > 0m)
                {
                    estadoRec = lineRec + 0.0001m >= det.Cantidad ? EstadoRecepcion.Recibido : EstadoRecepcion.Parcial;
                }
                else if (det.EstadoRecepcion == EstadoRecepcion.Recibido)
                {
                    // Conserva estado manual previo cuando no había ingresos en item_recibidos
                    estadoRec = EstadoRecepcion.Recibido;
                }
                else
                {
                    estadoRec = EstadoRecepcion.Pendiente;
                }

                det.EstadoRecepcion = estadoRec;
                pIdp.Value = idPedidoNorm;
                pIdi.Value = det.IdItem;
                pPos.Value = det.Posicion;
                pSap.Value = det.CodSap.Trim();
                pProv.Value = det.CodProveedor.Trim();
                pDesc.Value = det.Descripcion.Trim();
                pDest.Value = det.Destino.Trim();
                pProf.Value = det.Proforma.Trim();
                pPath.Value = det.PathProforma.Trim();
                pCant.Value = (double)det.Cantidad;
                pCost.Value = (double)det.CostoUnitario;
                pMon.Value = det.Moneda.ToString();
                pEst.Value = estadoRec.ToString();
                pFrec.Value = det.FechaRecepcion?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;
                await insDet.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

                if (!string.IsNullOrWhiteSpace(det.Proforma) || !string.IsNullOrWhiteSpace(det.PathProforma))
                {
                    (string, string) key = (det.Proforma.Trim(), det.PathProforma.Trim());
                    if (proformasSeen.Add(key))
                    {
                        ppIdp.Value = idPedidoNorm;
                        ppP.Value = key.Item1;
                        ppPa.Value = key.Item2;
                        await insProf.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                    }
                }
            }

            foreach ((string prof, string path) in pedido.ProformasAdicionales)
            {
                string cleanProf = prof?.Trim() ?? string.Empty;
                string cleanPath = path?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(cleanProf) && string.IsNullOrWhiteSpace(cleanPath))
                {
                    continue;
                }

                if (proformasSeen.Add((cleanProf, cleanPath)))
                {
                    ppIdp.Value = idPedidoNorm;
                    ppP.Value = cleanProf;
                    ppPa.Value = cleanPath;
                    await insProf.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                }
            }
        }

        if (syncCatalogItems)
        {
            await SyncCatalogItemsTxAsync(
                conn,
                tx,
                pedido.Detalles.Select(d => (d.IdItem, d.CodSap, d.CodProveedor, d.Descripcion)),
                now,
                usuario,
                ct).ConfigureAwait(false);
        }

        await AddAuditTxAsync(conn, tx, usuario, esNuevo ? "CREAR_PEDIDO" : "ACTUALIZAR_PEDIDO", "Pedidos", idPedidoNorm, $"{pedido.Planta} | {pedido.AsuntoProveedor} | {pedido.MonedaPrincipal} {pedido.Total:N3}", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return pedido;
    }

    public async Task UpdateEstadoPedidoAsync(string idPedido, EstadoPedido nuevoEstado, string motivo, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        string dbEstado = ToDbEstadoPedido(nuevoEstado);
        string todayStr = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        int updated = await ExecuteTxAsync(
            conn,
            tx,
            "UPDATE pedidos SET estado_pedido = @est, actualizado_en_utc = @ts WHERE id_pedido = @id;",
            ct,
            ("@id", idPedido),
            ("@est", dbEstado),
            ("@ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture))).ConfigureAwait(false);

        if (updated == 0)
        {
            throw new InvalidOperationException($"No existe la solicitud '{idPedido}'.");
        }

        if (nuevoEstado == EstadoPedido.Anulado)
        {
            await ExecuteTxAsync(conn, tx, "UPDATE detalle_pedido SET estado_recepcion = 'anulado' WHERE id_pedido = @id;", ct, ("@id", idPedido)).ConfigureAwait(false);
        }
        else if (nuevoEstado == EstadoPedido.Completado)
        {
            await ExecuteTxAsync(
                conn,
                tx,
                "UPDATE detalle_pedido SET estado_recepcion = 'Recibido', fecha_recepcion = CASE WHEN COALESCE(fecha_recepcion, '') = '' THEN @hoy ELSE fecha_recepcion END WHERE id_pedido = @id;",
                ct,
                ("@id", idPedido),
                ("@hoy", todayStr)).ConfigureAwait(false);
        }
        else
        {
            await RecalculateDetalleRecepcionEstadosTxAsync(conn, tx, idPedido, ct).ConfigureAwait(false);
        }

        string detalleAudit = string.IsNullOrWhiteSpace(motivo) ? $"Estado -> {nuevoEstado}" : $"Estado -> {nuevoEstado} ({motivo.Trim()})";
        await AddAuditTxAsync(conn, tx, usuario, "MODERAR_ESTADO_PEDIDO", "Pedidos", idPedido, detalleAudit, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task AnularPedidoAsync(string idPedido, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        int affected = await ExecuteTxAsync(conn, tx, "UPDATE pedidos SET estado_pedido = 'anulado', actualizado_en_utc = @ts WHERE id_pedido = @id;", ct, ("@id", idPedido), ("@ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture))).ConfigureAwait(false);
        if (affected == 0)
        {
            throw new InvalidOperationException($"No existe la solicitud '{idPedido}'.");
        }

        await ExecuteTxAsync(conn, tx, "UPDATE detalle_pedido SET estado_recepcion = 'anulado' WHERE id_pedido = @id;", ct, ("@id", idPedido)).ConfigureAwait(false);
        await AddAuditTxAsync(conn, tx, usuario, "ANULAR_PEDIDO", "Pedidos", idPedido, "Pedido anulado", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task DeletePedidoControladoAsync(string idPedido, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);

        await using (SqliteCommand chk = conn.CreateCommand())
        {
            chk.Transaction = tx;
            chk.CommandText = "SELECT COUNT(*) FROM item_recibidos WHERE id_pedido = @id;";
            chk.Parameters.AddWithValue("@id", idPedido);
            long recCount = Convert.ToInt64(await chk.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
            if (recCount > 0)
            {
                throw new InvalidOperationException($"No se puede eliminar la solicitud '{idPedido}' porque posee {recCount} recepciones en bodega. Utilice 'Anular Pedido' en su lugar.");
            }
        }

        int deleted = await ExecuteTxAsync(conn, tx, "DELETE FROM pedidos WHERE id_pedido = @id;", ct, ("@id", idPedido)).ConfigureAwait(false);
        if (deleted > 0)
        {
            await AddAuditTxAsync(conn, tx, usuario, "ELIMINAR_PEDIDO", "Pedidos", idPedido, "Solicitud eliminada sin recepciones", ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdateNumeroPedidoSapAsync(string idPedido, string numeroPedidoSap, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        int updated = await ExecuteTxAsync(
            conn,
            tx,
            "UPDATE pedidos SET n_pedido_sap = @sap, actualizado_en_utc = @ts WHERE id_pedido = @id;",
            ct,
            ("@id", idPedido),
            ("@sap", numeroPedidoSap.Trim()),
            ("@ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture))).ConfigureAwait(false);

        if (updated == 0)
        {
            throw new InvalidOperationException($"No existe la solicitud '{idPedido}'.");
        }

        await AddAuditTxAsync(conn, tx, usuario, "ASIGNAR_SAP_PO", "Pedidos", idPedido, $"SAP PO={numeroPedidoSap.Trim()}", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<RecepcionItem>> GetRecepcionesItemAsync(string idPedido, int idItem, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id_pedido, id_item, n_ingreso, fecha_ingreso, cantidad, observacion, usuario
            FROM item_recibidos
            WHERE id_pedido = @idp AND id_item = @idi
            ORDER BY n_ingreso ASC;
            """;
        cmd.Parameters.AddWithValue("@idp", idPedido);
        cmd.Parameters.AddWithValue("@idi", idItem);

        List<RecepcionItem> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new RecepcionItem
            {
                IdPedido = rdr.GetString(0),
                IdItem = rdr.GetInt32(1),
                NumeroIngreso = rdr.GetInt32(2),
                FechaIngreso = DomainNormalizer.ParseLegacyDate(rdr.GetString(3)),
                Cantidad = Convert.ToDecimal(rdr.GetDouble(4)),
                Observacion = rdr.GetString(5),
                Usuario = rdr.GetString(6)
            });
        }

        return list;
    }

    public async Task RegisterRecepcionAsync(RecepcionItem recepcion, CancellationToken ct = default)
    {
        if (recepcion.Cantidad <= 0m)
        {
            throw new ArgumentException("La cantidad recibida debe ser mayor a cero.");
        }

        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);

        await using (SqliteCommand pedCmd = conn.CreateCommand())
        {
            pedCmd.Transaction = tx;
            pedCmd.CommandText = "SELECT estado_pedido FROM pedidos WHERE id_pedido = @idp;";
            pedCmd.Parameters.AddWithValue("@idp", recepcion.IdPedido);
            object? rawEst = await pedCmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
            if (rawEst is null or DBNull)
            {
                throw new InvalidOperationException($"No existe la solicitud '{recepcion.IdPedido}'.");
            }

            if (DomainNormalizer.ParseEstadoPedido(Convert.ToString(rawEst, CultureInfo.InvariantCulture)) == EstadoPedido.Anulado)
            {
                throw new InvalidOperationException("No se pueden registrar recepciones físicas en una solicitud ANULADA.");
            }
        }

        decimal solicitado;
        await using (SqliteCommand solCmd = conn.CreateCommand())
        {
            solCmd.Transaction = tx;
            solCmd.CommandText = "SELECT COALESCE(SUM(cantidad), 0) FROM detalle_pedido WHERE id_pedido = @idp AND id_item = @idi;";
            solCmd.Parameters.AddWithValue("@idp", recepcion.IdPedido);
            solCmd.Parameters.AddWithValue("@idi", recepcion.IdItem);
            solicitado = Convert.ToDecimal(await solCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }

        if (solicitado <= 0m)
        {
            throw new InvalidOperationException("El ítem indicado no pertenece a la solicitud seleccionada.");
        }

        decimal recibidoPrevio;
        await using (SqliteCommand recCmd = conn.CreateCommand())
        {
            recCmd.Transaction = tx;
            recCmd.CommandText = "SELECT COALESCE(SUM(cantidad), 0) FROM item_recibidos WHERE id_pedido = @idp AND id_item = @idi;";
            recCmd.Parameters.AddWithValue("@idp", recepcion.IdPedido);
            recCmd.Parameters.AddWithValue("@idi", recepcion.IdItem);
            recibidoPrevio = Convert.ToDecimal(await recCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }

        if (recibidoPrevio + recepcion.Cantidad > solicitado + 0.0001m)
        {
            throw new InvalidOperationException($"La cantidad ingresada ({recepcion.Cantidad:0.##}) supera lo pendiente ({solicitado - recibidoPrevio:0.##}).");
        }

        int nextIngreso;
        await using (SqliteCommand maxCmd = conn.CreateCommand())
        {
            maxCmd.Transaction = tx;
            maxCmd.CommandText = "SELECT COALESCE(MAX(n_ingreso), 0) + 1 FROM item_recibidos WHERE id_pedido = @idp AND id_item = @idi;";
            maxCmd.Parameters.AddWithValue("@idp", recepcion.IdPedido);
            maxCmd.Parameters.AddWithValue("@idi", recepcion.IdItem);
            nextIngreso = Convert.ToInt32(await maxCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }

        recepcion.NumeroIngreso = nextIngreso;
        await ExecuteTxAsync(
            conn,
            tx,
            """
            INSERT INTO item_recibidos(id_pedido, id_item, n_ingreso, fecha_ingreso, cantidad, observacion, usuario)
            VALUES(@idp, @idi, @ing, @fec, @cant, @obs, @usr);
            """,
            ct,
            ("@idp", recepcion.IdPedido),
            ("@idi", recepcion.IdItem),
            ("@ing", nextIngreso),
            ("@fec", recepcion.FechaIngreso.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("@cant", (double)recepcion.Cantidad),
            ("@obs", recepcion.Observacion.Trim()),
            ("@usr", recepcion.Usuario)).ConfigureAwait(false);

        await RecalculateDetalleRecepcionEstadosTxAsync(conn, tx, recepcion.IdPedido, ct, recepcion.IdItem).ConfigureAwait(false);

        decimal nuevoTotal = recibidoPrevio + recepcion.Cantidad;
        EstadoRecepcion nuevoEstado = nuevoTotal + 0.0001m >= solicitado ? EstadoRecepcion.Recibido : EstadoRecepcion.Parcial;
        await AddAuditTxAsync(conn, tx, recepcion.Usuario, "RECEPCION_ITEM", "ItemRecibidos", $"{recepcion.IdPedido}:{recepcion.IdItem}", $"Ingreso #{nextIngreso} (+{recepcion.Cantidad:0.##}, estado {nuevoEstado})", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task DeleteRecepcionAsync(string idPedido, int idItem, int numeroIngreso, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);

        int deleted = await ExecuteTxAsync(
            conn,
            tx,
            "DELETE FROM item_recibidos WHERE id_pedido = @idp AND id_item = @idi AND n_ingreso = @ing;",
            ct,
            ("@idp", idPedido),
            ("@idi", idItem),
            ("@ing", numeroIngreso)).ConfigureAwait(false);

        if (deleted == 0)
        {
            throw new InvalidOperationException($"No se encontró el ingreso #{numeroIngreso} para el ítem #{idItem}.");
        }

        await RecalculateDetalleRecepcionEstadosTxAsync(conn, tx, idPedido, ct, idItem).ConfigureAwait(false);

        await AddAuditTxAsync(conn, tx, usuario, "ELIMINAR_RECEPCION", "ItemRecibidos", $"{idPedido}:{idItem}#{numeroIngreso}", "Estado recalculado por FIFO", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task SetEstadoRecepcionManualAsync(string idPedido, int idItem, EstadoRecepcion estado, DateOnly fecha, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        string fecStr = estado == EstadoRecepcion.Recibido ? fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : string.Empty;
        int affected = await ExecuteTxAsync(
            conn,
            tx,
            "UPDATE detalle_pedido SET estado_recepcion = @est, fecha_recepcion = @fec WHERE id_pedido = @idp AND id_item = @idi;",
            ct,
            ("@est", estado == EstadoRecepcion.Anulado ? "anulado" : estado.ToString()),
            ("@fec", fecStr),
            ("@idp", idPedido),
            ("@idi", idItem)).ConfigureAwait(false);

        if (affected == 0)
        {
            throw new InvalidOperationException($"No existe la línea del ítem #{idItem} en la solicitud '{idPedido}'.");
        }

        await AddAuditTxAsync(conn, tx, usuario, "CAMBIO_ESTADO_RECEPCION", "DetallePedido", $"{idPedido}:{idItem}", $"Estado -> {estado}", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    private static async Task RecalculateDetalleRecepcionEstadosTxAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        string idPedido,
        CancellationToken ct,
        int? idItemFilter = null)
    {
        string? pedEstadoStr;
        await using (SqliteCommand pedCmd = conn.CreateCommand())
        {
            pedCmd.Transaction = tx;
            pedCmd.CommandText = "SELECT estado_pedido FROM pedidos WHERE id_pedido = @idp;";
            pedCmd.Parameters.AddWithValue("@idp", idPedido);
            pedEstadoStr = Convert.ToString(await pedCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }

        bool isAnulado = DomainNormalizer.ParseEstadoPedido(pedEstadoStr) == EstadoPedido.Anulado;
        if (isAnulado)
        {
            if (idItemFilter.HasValue)
            {
                await ExecuteTxAsync(
                    conn,
                    tx,
                    "UPDATE detalle_pedido SET estado_recepcion = 'anulado', fecha_recepcion = '' WHERE id_pedido = @idp AND id_item = @idi;",
                    ct,
                    ("@idp", idPedido),
                    ("@idi", idItemFilter.Value)).ConfigureAwait(false);
            }
            else
            {
                await ExecuteTxAsync(
                    conn,
                    tx,
                    "UPDATE detalle_pedido SET estado_recepcion = 'anulado', fecha_recepcion = '' WHERE id_pedido = @idp;",
                    ct,
                    ("@idp", idPedido)).ConfigureAwait(false);
            }

            return;
        }

        Dictionary<int, (decimal Recibido, string MaxFecha)> receivedStats = [];
        await using (SqliteCommand recCmd = conn.CreateCommand())
        {
            recCmd.Transaction = tx;
            recCmd.CommandText = idItemFilter.HasValue
                ? "SELECT id_item, COALESCE(SUM(cantidad), 0), COALESCE(MAX(fecha_ingreso), '') FROM item_recibidos WHERE id_pedido = @idp AND id_item = @idi GROUP BY id_item;"
                : "SELECT id_item, COALESCE(SUM(cantidad), 0), COALESCE(MAX(fecha_ingreso), '') FROM item_recibidos WHERE id_pedido = @idp GROUP BY id_item;";
            recCmd.Parameters.AddWithValue("@idp", idPedido);
            if (idItemFilter.HasValue)
            {
                recCmd.Parameters.AddWithValue("@idi", idItemFilter.Value);
            }

            await using SqliteDataReader rdr = await recCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                receivedStats[rdr.GetInt32(0)] = (Convert.ToDecimal(rdr.GetDouble(1)), rdr.GetString(2));
            }
        }

        List<(int Posicion, int IdItem, decimal Cantidad)> lines = [];
        await using (SqliteCommand detCmd = conn.CreateCommand())
        {
            detCmd.Transaction = tx;
            detCmd.CommandText = idItemFilter.HasValue
                ? "SELECT posicion, id_item, cantidad FROM detalle_pedido WHERE id_pedido = @idp AND id_item = @idi ORDER BY posicion ASC;"
                : "SELECT posicion, id_item, cantidad FROM detalle_pedido WHERE id_pedido = @idp ORDER BY posicion ASC;";
            detCmd.Parameters.AddWithValue("@idp", idPedido);
            if (idItemFilter.HasValue)
            {
                detCmd.Parameters.AddWithValue("@idi", idItemFilter.Value);
            }

            await using SqliteDataReader rdr = await detCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                lines.Add((rdr.GetInt32(0), rdr.GetInt32(1), Convert.ToDecimal(rdr.GetDouble(2))));
            }
        }

        Dictionary<int, decimal> remainingByItem = receivedStats.ToDictionary(kv => kv.Key, kv => kv.Value.Recibido);
        await using SqliteCommand updCmd = conn.CreateCommand();
        updCmd.Transaction = tx;
        updCmd.CommandText = "UPDATE detalle_pedido SET estado_recepcion = @est, fecha_recepcion = @fec WHERE id_pedido = @idp AND posicion = @pos;";
        SqliteParameter pEst = updCmd.Parameters.Add("@est", SqliteType.Text);
        SqliteParameter pFec = updCmd.Parameters.Add("@fec", SqliteType.Text);
        SqliteParameter pIdp = updCmd.Parameters.Add("@idp", SqliteType.Text);
        SqliteParameter pPos = updCmd.Parameters.Add("@pos", SqliteType.Integer);
        updCmd.Prepare();

        foreach ((int pos, int idItem, decimal cant) in lines)
        {
            decimal rem = remainingByItem.GetValueOrDefault(idItem);
            decimal lineRec = rem > 0m ? Math.Min(cant, rem) : 0m;
            if (rem > 0m)
            {
                remainingByItem[idItem] = Math.Max(0m, rem - lineRec);
            }

            EstadoRecepcion est = lineRec <= 0m
                ? EstadoRecepcion.Pendiente
                : lineRec + 0.0001m >= cant && cant > 0m
                    ? EstadoRecepcion.Recibido
                    : EstadoRecepcion.Parcial;
            string maxFecha = receivedStats.TryGetValue(idItem, out (decimal Recibido, string MaxFecha) st) ? st.MaxFecha : string.Empty;

            pEst.Value = est.ToString();
            pFec.Value = est == EstadoRecepcion.Recibido ? maxFecha : string.Empty;
            pIdp.Value = idPedido;
            pPos.Value = pos;
            await updCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<PlantaConfiguracion>> GetPlantasConfigAsync(CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT planta, nombre_planta, gerente_planta, cargo_gerente, subgerente_mantencion, cargo_subgerente, destinatario_para, destinatario_cc FROM plantas_config ORDER BY planta;";

        List<PlantaConfiguracion> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new PlantaConfiguracion
            {
                Planta = DomainNormalizer.ParsePlanta(rdr.GetString(0)),
                NombrePlanta = rdr.GetString(1),
                GerentePlanta = rdr.GetString(2),
                CargoGerente = rdr.GetString(3),
                SubGerenteMantencion = rdr.GetString(4),
                CargoSubGerente = rdr.GetString(5),
                DestinatarioPara = rdr.GetString(6),
                DestinatarioCc = rdr.GetString(7)
            });
        }

        return list;
    }

    public async Task SavePlantaConfigAsync(PlantaConfiguracion config, string usuario, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        await ExecuteTxAsync(
            conn,
            tx,
            """
            INSERT INTO plantas_config(planta, nombre_planta, gerente_planta, cargo_gerente, subgerente_mantencion, cargo_subgerente, destinatario_para, destinatario_cc)
            VALUES(@pl, @np, @gp, @cg, @sg, @cs, @pa, @cc)
            ON CONFLICT(planta) DO UPDATE SET
                nombre_planta = excluded.nombre_planta,
                gerente_planta = excluded.gerente_planta,
                cargo_gerente = excluded.cargo_gerente,
                subgerente_mantencion = excluded.subgerente_mantencion,
                cargo_subgerente = excluded.cargo_subgerente,
                destinatario_para = excluded.destinatario_para,
                destinatario_cc = excluded.destinatario_cc;
            """,
            ct,
            ("@pl", config.Planta.ToString()),
            ("@np", config.NombrePlanta.Trim()),
            ("@gp", config.GerentePlanta.Trim()),
            ("@cg", config.CargoGerente.Trim()),
            ("@sg", config.SubGerenteMantencion.Trim()),
            ("@cs", config.CargoSubGerente.Trim()),
            ("@pa", config.DestinatarioPara.Trim()),
            ("@cc", config.DestinatarioCc.Trim())).ConfigureAwait(false);
        await AddAuditTxAsync(conn, tx, usuario, "CONFIG_PLANTA", "PlantasConfig", config.Planta.ToString(), $"{config.GerentePlanta} / Para: {config.DestinatarioPara}", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    private static async Task VerifyMdbBatchIntegrityAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        CancellationToken ct)
    {
        await using (SqliteCommand check = conn.CreateCommand())
        {
            check.Transaction = tx;
            check.CommandText = "PRAGMA quick_check;";
            await using SqliteDataReader reader = await check.ExecuteReaderAsync(ct).ConfigureAwait(false);
            int errors = 0;
            bool confirmedOk = false;
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                if (string.Equals(reader.GetString(0), "ok", StringComparison.OrdinalIgnoreCase))
                {
                    confirmedOk = true;
                }
                else
                {
                    errors++;
                }
            }

            if (!confirmedOk || errors > 0)
            {
                throw new InvalidDataException($"La verificación SQLite quick_check no confirmó 'ok' y detectó {errors} errores.");
            }
        }

        await using (SqliteCommand check = conn.CreateCommand())
        {
            check.Transaction = tx;
            check.CommandText = "PRAGMA foreign_key_check;";
            await using SqliteDataReader reader = await check.ExecuteReaderAsync(ct).ConfigureAwait(false);
            int violations = 0;
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                violations++;
            }

            if (violations > 0)
            {
                throw new InvalidDataException($"La verificación SQLite foreign_key_check detectó {violations} relaciones inválidas.");
            }
        }
    }

    public async Task<MdbMigrationSummary> ApplyMdbBatchAsync(
        IReadOnlyList<RepuestoItem> items,
        IReadOnlyList<GrupoItem> grupos,
        IReadOnlyList<(int IdGrupo, int IdItem, string CodSap)> gruposItem,
        IReadOnlyList<DestinoItem> destinos,
        IReadOnlyList<(int IdItem, int IdDestino)> destinosItem,
        IReadOnlyList<CostoItem> costos,
        IReadOnlyList<Cotizacion> cotizaciones,
        IReadOnlyList<PedidoImportacion> pedidos,
        IReadOnlyList<RecepcionItem> recepciones,
        int anomaliasCorregidas,
        IReadOnlyList<string> advertencias,
        string rutaOrigen,
        string usuario,
        int filasLeidasOrigen = -1,
        int filasMapeadasImportables = -1,
        CancellationToken ct = default)
    {
        Stopwatch sw = Stopwatch.StartNew();
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);

        string nowUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        int filasOmitidasPorRelaciones = 0;
        HashSet<int> validItems = [];
        Dictionary<int, int> grupoIdMap = [];
        HashSet<int> validDestinos = [];
        HashSet<string> validPedidos = new(StringComparer.OrdinalIgnoreCase);

        // Cargar grupos existentes por nombre para evitar violación UNIQUE(desc_grupo) en re-importaciones
        Dictionary<string, int> existingGruposByName = new(StringComparer.OrdinalIgnoreCase);
        await using (SqliteCommand grpScan = conn.CreateCommand())
        {
            grpScan.Transaction = tx;
            grpScan.CommandText = "SELECT id_grupo, desc_grupo FROM grupos;";
            await using SqliteDataReader rdr = await grpScan.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                existingGruposByName[rdr.GetString(1).Trim()] = rdr.GetInt32(0);
            }
        }

        // Cargar items y pedidos preexistentes en BD para integridad en migraciones incrementales
        await using (SqliteCommand itemScan = conn.CreateCommand())
        {
            itemScan.Transaction = tx;
            itemScan.CommandText = "SELECT id_item FROM item;";
            await using SqliteDataReader rdr = await itemScan.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                validItems.Add(rdr.GetInt32(0));
            }
        }

        await using (SqliteCommand destScan = conn.CreateCommand())
        {
            destScan.Transaction = tx;
            destScan.CommandText = "SELECT id_destino FROM destino_item;";
            await using SqliteDataReader rdr = await destScan.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                validDestinos.Add(rdr.GetInt32(0));
            }
        }

        await using (SqliteCommand pedScan = conn.CreateCommand())
        {
            pedScan.Transaction = tx;
            pedScan.CommandText = "SELECT id_pedido FROM pedidos;";
            await using SqliteDataReader rdr = await pedScan.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                validPedidos.Add(rdr.GetString(0));
            }
        }

        // UPSERT en tablas padre (evita DELETE implícito de INSERT OR REPLACE y disparos de ON DELETE CASCADE)
        await using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO item(id_item, cod_sap, cod_proveedor, desc_item, d_stock_unidad, dias_entrega, prioridad_item, actualizado_en_utc)
                VALUES(@id, @sap, @prov, @desc, @dsu, @de, @pri, @ts)
                ON CONFLICT(id_item) DO UPDATE SET
                    cod_sap = excluded.cod_sap,
                    cod_proveedor = excluded.cod_proveedor,
                    desc_item = excluded.desc_item,
                    d_stock_unidad = excluded.d_stock_unidad,
                    dias_entrega = excluded.dias_entrega,
                    prioridad_item = excluded.prioridad_item,
                    actualizado_en_utc = excluded.actualizado_en_utc;
                """;
            cmd.Parameters.Add("@id", SqliteType.Integer);
            cmd.Parameters.Add("@sap", SqliteType.Text);
            cmd.Parameters.Add("@prov", SqliteType.Text);
            cmd.Parameters.Add("@desc", SqliteType.Text);
            cmd.Parameters.Add("@dsu", SqliteType.Real);
            cmd.Parameters.Add("@de", SqliteType.Real);
            cmd.Parameters.Add("@pri", SqliteType.Integer);
            cmd.Parameters.Add("@ts", SqliteType.Text);
            cmd.Prepare();

            foreach (RepuestoItem it in items)
            {
                validItems.Add(it.IdItem);
                cmd.Parameters["@id"].Value = it.IdItem;
                cmd.Parameters["@sap"].Value = it.CodSap;
                cmd.Parameters["@prov"].Value = it.CodProveedor;
                cmd.Parameters["@desc"].Value = it.Descripcion;
                cmd.Parameters["@dsu"].Value = (double)it.DiasStockUnidad;
                cmd.Parameters["@de"].Value = (double)it.DiasEntrega;
                cmd.Parameters["@pri"].Value = it.Prioridad;
                cmd.Parameters["@ts"].Value = nowUtc;
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }

        await using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO grupos(id_grupo, desc_grupo) VALUES(@id, @nom)
                ON CONFLICT(id_grupo) DO UPDATE SET desc_grupo = excluded.desc_grupo;
                """;
            cmd.Parameters.Add("@id", SqliteType.Integer);
            cmd.Parameters.Add("@nom", SqliteType.Text);
            cmd.Prepare();

            foreach (GrupoItem g in grupos)
            {
                string gName = g.Nombre.Trim();
                if (existingGruposByName.TryGetValue(gName, out int existingId) && existingId != g.IdGrupo)
                {
                    grupoIdMap[g.IdGrupo] = existingId;
                    continue;
                }

                existingGruposByName[gName] = g.IdGrupo;
                grupoIdMap[g.IdGrupo] = g.IdGrupo;
                cmd.Parameters["@id"].Value = g.IdGrupo;
                cmd.Parameters["@nom"].Value = gName;
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }

        await using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO grupos_item(id_grupo, id_item, cod_sap) VALUES(@g, @i, @s)
                ON CONFLICT(id_grupo, id_item) DO UPDATE SET cod_sap = excluded.cod_sap;
                """;
            cmd.Parameters.Add("@g", SqliteType.Integer);
            cmd.Parameters.Add("@i", SqliteType.Integer);
            cmd.Parameters.Add("@s", SqliteType.Text);
            cmd.Prepare();
            foreach ((int g, int i, string sap) in gruposItem)
            {
                if (!grupoIdMap.TryGetValue(g, out int realGroupId) || !validItems.Contains(i))
                {
                    filasOmitidasPorRelaciones++;
                    continue;
                }
                cmd.Parameters["@g"].Value = realGroupId;
                cmd.Parameters["@i"].Value = i;
                cmd.Parameters["@s"].Value = sap;
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }

        await using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO destino_item(id_destino, desc_destino) VALUES(@id, @nom)
                ON CONFLICT(id_destino) DO UPDATE SET desc_destino = excluded.desc_destino;
                """;
            cmd.Parameters.Add("@id", SqliteType.Integer);
            cmd.Parameters.Add("@nom", SqliteType.Text);
            cmd.Prepare();
            foreach (DestinoItem d in destinos)
            {
                validDestinos.Add(d.IdDestino);
                cmd.Parameters["@id"].Value = d.IdDestino;
                cmd.Parameters["@nom"].Value = d.Nombre;
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }

        await using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT OR IGNORE INTO destinos_item(id_item, id_destino) VALUES(@i, @d);";
            cmd.Parameters.Add("@i", SqliteType.Integer);
            cmd.Parameters.Add("@d", SqliteType.Integer);
            cmd.Prepare();
            foreach ((int i, int d) in destinosItem)
            {
                if (!validItems.Contains(i) || !validDestinos.Contains(d))
                {
                    filasOmitidasPorRelaciones++;
                    continue;
                }
                cmd.Parameters["@i"].Value = i;
                cmd.Parameters["@d"].Value = d;
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }

        int costosImp = 0;
        await using (SqliteCommand cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO costos_item(id_item, id_costo, cod_sap, fecha, moneda, costo_item) VALUES(@i, @c, @s, @f, @m, @v)
                ON CONFLICT(id_item, id_costo) DO UPDATE SET
                    cod_sap = excluded.cod_sap,
                    fecha = excluded.fecha,
                    moneda = excluded.moneda,
                    costo_item = excluded.costo_item;
                """;
            cmd.Parameters.Add("@i", SqliteType.Integer);
            cmd.Parameters.Add("@c", SqliteType.Integer);
            cmd.Parameters.Add("@s", SqliteType.Text);
            cmd.Parameters.Add("@f", SqliteType.Text);
            cmd.Parameters.Add("@m", SqliteType.Text);
            cmd.Parameters.Add("@v", SqliteType.Real);
            cmd.Prepare();
            foreach (CostoItem c in costos)
            {
                if (!validItems.Contains(c.IdItem))
                {
                    filasOmitidasPorRelaciones++;
                    continue;
                }
                cmd.Parameters["@i"].Value = c.IdItem;
                cmd.Parameters["@c"].Value = c.IdCosto;
                cmd.Parameters["@s"].Value = c.CodSap;
                cmd.Parameters["@f"].Value = c.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                cmd.Parameters["@m"].Value = c.Moneda.ToString();
                cmd.Parameters["@v"].Value = (double)c.CostoUnitario;
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                costosImp++;
            }
        }

        await using (SqliteCommand cmdCot = conn.CreateCommand())
        {
            cmdCot.Transaction = tx;
            cmdCot.CommandText = """
                INSERT INTO cotizaciones(id_cotizacion, fecha_cotizacion, proveedor, direccion, contacto, correo_contacto, fono_fax_contacto, observacion)
                VALUES(@id, @f, @p, @d, @c, @co, @fo, @o)
                ON CONFLICT(id_cotizacion) DO UPDATE SET
                    fecha_cotizacion = excluded.fecha_cotizacion,
                    proveedor = excluded.proveedor,
                    direccion = excluded.direccion,
                    contacto = excluded.contacto,
                    correo_contacto = excluded.correo_contacto,
                    fono_fax_contacto = excluded.fono_fax_contacto,
                    observacion = excluded.observacion;
                """;
            cmdCot.Parameters.Add("@id", SqliteType.Integer);
            cmdCot.Parameters.Add("@f", SqliteType.Text);
            cmdCot.Parameters.Add("@p", SqliteType.Text);
            cmdCot.Parameters.Add("@d", SqliteType.Text);
            cmdCot.Parameters.Add("@c", SqliteType.Text);
            cmdCot.Parameters.Add("@co", SqliteType.Text);
            cmdCot.Parameters.Add("@fo", SqliteType.Text);
            cmdCot.Parameters.Add("@o", SqliteType.Text);
            cmdCot.Prepare();

            await using SqliteCommand cmdDc = conn.CreateCommand();
            cmdDc.Transaction = tx;
            cmdDc.CommandText = """
                INSERT INTO detalle_cotizacion(id_cotizacion, id_item, posicion, cod_sap, cod_proveedor, desc_item, cantidad, nombre_anexo, ruta_anexo)
                VALUES(@idc, @idi, @pos, @sap, @prov, @desc, @cant, @na, @ra)
                ON CONFLICT(id_cotizacion, posicion) DO UPDATE SET
                    id_item = excluded.id_item,
                    cod_sap = excluded.cod_sap,
                    cod_proveedor = excluded.cod_proveedor,
                    desc_item = excluded.desc_item,
                    cantidad = excluded.cantidad,
                    nombre_anexo = excluded.nombre_anexo,
                    ruta_anexo = excluded.ruta_anexo;
                """;
            cmdDc.Parameters.Add("@idc", SqliteType.Integer);
            cmdDc.Parameters.Add("@idi", SqliteType.Integer);
            cmdDc.Parameters.Add("@pos", SqliteType.Integer);
            cmdDc.Parameters.Add("@sap", SqliteType.Text);
            cmdDc.Parameters.Add("@prov", SqliteType.Text);
            cmdDc.Parameters.Add("@desc", SqliteType.Text);
            cmdDc.Parameters.Add("@cant", SqliteType.Real);
            cmdDc.Parameters.Add("@na", SqliteType.Text);
            cmdDc.Parameters.Add("@ra", SqliteType.Text);
            cmdDc.Prepare();

            foreach (Cotizacion cot in cotizaciones)
            {
                cmdCot.Parameters["@id"].Value = cot.IdCotizacion;
                cmdCot.Parameters["@f"].Value = cot.FechaCotizacion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                cmdCot.Parameters["@p"].Value = cot.Proveedor;
                cmdCot.Parameters["@d"].Value = cot.Direccion;
                cmdCot.Parameters["@c"].Value = cot.Contacto;
                cmdCot.Parameters["@co"].Value = cot.CorreoContacto;
                cmdCot.Parameters["@fo"].Value = cot.FonoFaxContacto;
                cmdCot.Parameters["@o"].Value = cot.Observacion;
                await cmdCot.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

                int pos = 1;
                foreach (DetalleCotizacion dc in cot.Detalles)
                {
                    if (!validItems.Contains(dc.IdItem))
                    {
                        filasOmitidasPorRelaciones++;
                        continue;
                    }
                    cmdDc.Parameters["@idc"].Value = cot.IdCotizacion;
                    cmdDc.Parameters["@idi"].Value = dc.IdItem;
                    cmdDc.Parameters["@pos"].Value = pos++;
                    cmdDc.Parameters["@sap"].Value = dc.CodSap;
                    cmdDc.Parameters["@prov"].Value = dc.CodProveedor;
                    cmdDc.Parameters["@desc"].Value = dc.Descripcion;
                    cmdDc.Parameters["@cant"].Value = (double)dc.Cantidad;
                    cmdDc.Parameters["@na"].Value = dc.NombreAnexo;
                    cmdDc.Parameters["@ra"].Value = dc.RutaAnexo;
                    await cmdDc.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                }
            }
        }

        int detImp = 0;
        int missingItemDet = 0;
        await using (SqliteCommand cmdPed = conn.CreateCommand())
        {
            cmdPed.Transaction = tx;
            cmdPed.CommandText = """
                INSERT INTO pedidos(
                    id_pedido, planta, fecha_pedido, estado_pedido, tramite_pedido, asunto_pedido, moneda_principal,
                    subtotal, desc_costo_a1, valor_costo_a1, desc_costo_a2, valor_costo_a2, desc_costo_a3, valor_costo_a3, desc_costo_a4, valor_costo_a4,
                    total, dkk_usd_observado, usd_euro_observado, usd_clp_observado, total_pesos, id_consulta, n_pedido_sap, creado_por, actualizado_en_utc)
                VALUES(
                    @id, @pl, @fec, @est, @tra, @asu, @mon,
                    @sub, @da1, @va1, @da2, @va2, @da3, @va3, @da4, @va4,
                    @tot, @dkk, @eur, @clp, @totp, @idc, @sap, @usr, @ts)
                ON CONFLICT(id_pedido) DO UPDATE SET
                    planta = excluded.planta,
                    fecha_pedido = excluded.fecha_pedido,
                    estado_pedido = excluded.estado_pedido,
                    tramite_pedido = excluded.tramite_pedido,
                    asunto_pedido = excluded.asunto_pedido,
                    moneda_principal = excluded.moneda_principal,
                    subtotal = excluded.subtotal,
                    desc_costo_a1 = excluded.desc_costo_a1,
                    valor_costo_a1 = excluded.valor_costo_a1,
                    desc_costo_a2 = excluded.desc_costo_a2,
                    valor_costo_a2 = excluded.valor_costo_a2,
                    desc_costo_a3 = excluded.desc_costo_a3,
                    valor_costo_a3 = excluded.valor_costo_a3,
                    desc_costo_a4 = excluded.desc_costo_a4,
                    valor_costo_a4 = excluded.valor_costo_a4,
                    total = excluded.total,
                    dkk_usd_observado = excluded.dkk_usd_observado,
                    usd_euro_observado = excluded.usd_euro_observado,
                    usd_clp_observado = excluded.usd_clp_observado,
                    total_pesos = excluded.total_pesos,
                    id_consulta = excluded.id_consulta,
                    n_pedido_sap = excluded.n_pedido_sap,
                    actualizado_en_utc = excluded.actualizado_en_utc;
                """;
            cmdPed.Parameters.Add("@id", SqliteType.Text);
            cmdPed.Parameters.Add("@pl", SqliteType.Text);
            cmdPed.Parameters.Add("@fec", SqliteType.Text);
            cmdPed.Parameters.Add("@est", SqliteType.Text);
            cmdPed.Parameters.Add("@tra", SqliteType.Text);
            cmdPed.Parameters.Add("@asu", SqliteType.Text);
            cmdPed.Parameters.Add("@mon", SqliteType.Text);
            cmdPed.Parameters.Add("@sub", SqliteType.Real);
            cmdPed.Parameters.Add("@da1", SqliteType.Text);
            cmdPed.Parameters.Add("@va1", SqliteType.Real);
            cmdPed.Parameters.Add("@da2", SqliteType.Text);
            cmdPed.Parameters.Add("@va2", SqliteType.Real);
            cmdPed.Parameters.Add("@da3", SqliteType.Text);
            cmdPed.Parameters.Add("@va3", SqliteType.Real);
            cmdPed.Parameters.Add("@da4", SqliteType.Text);
            cmdPed.Parameters.Add("@va4", SqliteType.Real);
            cmdPed.Parameters.Add("@tot", SqliteType.Real);
            cmdPed.Parameters.Add("@dkk", SqliteType.Real);
            cmdPed.Parameters.Add("@eur", SqliteType.Real);
            cmdPed.Parameters.Add("@clp", SqliteType.Real);
            cmdPed.Parameters.Add("@totp", SqliteType.Real);
            cmdPed.Parameters.Add("@idc", SqliteType.Integer);
            cmdPed.Parameters.Add("@sap", SqliteType.Text);
            cmdPed.Parameters.Add("@usr", SqliteType.Text);
            cmdPed.Parameters.Add("@ts", SqliteType.Text);
            cmdPed.Prepare();

            await using SqliteCommand cmdDet = conn.CreateCommand();
            cmdDet.Transaction = tx;
            cmdDet.CommandText = """
                INSERT INTO detalle_pedido(id_pedido, id_item, posicion, cod_sap, cod_proveedor, desc_item, destino_item, proforma, path_proforma, cantidad, costo_item, moneda, estado_recepcion, fecha_recepcion)
                VALUES(@idp, @idi, @pos, @sap, @prov, @desc, @dest, @prof, @path, @cant, @cost, @mon, @est, @frec)
                ON CONFLICT(id_pedido, id_item, posicion) DO UPDATE SET
                    cod_sap = excluded.cod_sap,
                    cod_proveedor = excluded.cod_proveedor,
                    desc_item = excluded.desc_item,
                    destino_item = excluded.destino_item,
                    proforma = excluded.proforma,
                    path_proforma = excluded.path_proforma,
                    cantidad = excluded.cantidad,
                    costo_item = excluded.costo_item,
                    moneda = excluded.moneda,
                    estado_recepcion = excluded.estado_recepcion,
                    fecha_recepcion = excluded.fecha_recepcion;
                """;
            cmdDet.Parameters.Add("@idp", SqliteType.Text);
            cmdDet.Parameters.Add("@idi", SqliteType.Integer);
            cmdDet.Parameters.Add("@pos", SqliteType.Integer);
            cmdDet.Parameters.Add("@sap", SqliteType.Text);
            cmdDet.Parameters.Add("@prov", SqliteType.Text);
            cmdDet.Parameters.Add("@desc", SqliteType.Text);
            cmdDet.Parameters.Add("@dest", SqliteType.Text);
            cmdDet.Parameters.Add("@prof", SqliteType.Text);
            cmdDet.Parameters.Add("@path", SqliteType.Text);
            cmdDet.Parameters.Add("@cant", SqliteType.Real);
            cmdDet.Parameters.Add("@cost", SqliteType.Real);
            cmdDet.Parameters.Add("@mon", SqliteType.Text);
            cmdDet.Parameters.Add("@est", SqliteType.Text);
            cmdDet.Parameters.Add("@frec", SqliteType.Text);
            cmdDet.Prepare();

            await using SqliteCommand cmdProf = conn.CreateCommand();
            cmdProf.Transaction = tx;
            cmdProf.CommandText = "INSERT INTO pedido_proforma(id_pedido, proforma, path_proforma) VALUES(@idp, @p, @pa);";
            cmdProf.Parameters.Add("@idp", SqliteType.Text);
            cmdProf.Parameters.Add("@p", SqliteType.Text);
            cmdProf.Parameters.Add("@pa", SqliteType.Text);
            cmdProf.Prepare();

            foreach (PedidoImportacion p in pedidos)
            {
                validPedidos.Add(p.IdPedido);
                cmdPed.Parameters["@id"].Value = p.IdPedido;
                cmdPed.Parameters["@pl"].Value = p.Planta.ToString();
                cmdPed.Parameters["@fec"].Value = p.FechaPedido.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                cmdPed.Parameters["@est"].Value = ToDbEstadoPedido(p.EstadoPedido);
                cmdPed.Parameters["@tra"].Value = DomainNormalizer.ToDisplayText(p.Tramite);
                cmdPed.Parameters["@asu"].Value = p.AsuntoProveedor;
                cmdPed.Parameters["@mon"].Value = p.MonedaPrincipal.ToString();
                cmdPed.Parameters["@sub"].Value = (double)p.Subtotal;
                cmdPed.Parameters["@da1"].Value = p.DescCostoA1;
                cmdPed.Parameters["@va1"].Value = (double)p.ValorCostoA1;
                cmdPed.Parameters["@da2"].Value = p.DescCostoA2;
                cmdPed.Parameters["@va2"].Value = (double)p.ValorCostoA2;
                cmdPed.Parameters["@da3"].Value = p.DescCostoA3;
                cmdPed.Parameters["@va3"].Value = (double)p.ValorCostoA3;
                cmdPed.Parameters["@da4"].Value = p.DescCostoA4;
                cmdPed.Parameters["@va4"].Value = (double)p.ValorCostoA4;
                cmdPed.Parameters["@tot"].Value = (double)p.Total;
                cmdPed.Parameters["@dkk"].Value = (double)p.TasaDkkLibraUsd;
                cmdPed.Parameters["@eur"].Value = (double)p.TasaUsdEuro;
                cmdPed.Parameters["@clp"].Value = (double)p.TasaClp;
                cmdPed.Parameters["@totp"].Value = (double)p.TotalPesos;
                cmdPed.Parameters["@idc"].Value = p.IdConsulta;
                cmdPed.Parameters["@sap"].Value = p.NumeroPedidoSap;
                cmdPed.Parameters["@usr"].Value = string.IsNullOrWhiteSpace(p.CreadoPor) ? usuario : p.CreadoPor;
                cmdPed.Parameters["@ts"].Value = nowUtc;
                await cmdPed.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

                HashSet<(string Proforma, string Path)> proformasPedido = [];
                foreach (DetallePedido d in p.Detalles)
                {
                    if (!validItems.Contains(d.IdItem))
                    {
                        missingItemDet++;
                        filasOmitidasPorRelaciones++;
                        continue;
                    }

                    cmdDet.Parameters["@idp"].Value = p.IdPedido;
                    cmdDet.Parameters["@idi"].Value = d.IdItem;
                    cmdDet.Parameters["@pos"].Value = d.Posicion;
                    cmdDet.Parameters["@sap"].Value = d.CodSap;
                    cmdDet.Parameters["@prov"].Value = d.CodProveedor;
                    cmdDet.Parameters["@desc"].Value = d.Descripcion;
                    cmdDet.Parameters["@dest"].Value = d.Destino;
                    cmdDet.Parameters["@prof"].Value = d.Proforma;
                    cmdDet.Parameters["@path"].Value = d.PathProforma;
                    cmdDet.Parameters["@cant"].Value = (double)d.Cantidad;
                    cmdDet.Parameters["@cost"].Value = (double)d.CostoUnitario;
                    cmdDet.Parameters["@mon"].Value = d.Moneda.ToString();
                    cmdDet.Parameters["@est"].Value = d.EstadoRecepcion == EstadoRecepcion.Anulado ? "anulado" : d.EstadoRecepcion.ToString();
                    cmdDet.Parameters["@frec"].Value = d.FechaRecepcion?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;
                    await cmdDet.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                    detImp++;

                    if (!string.IsNullOrWhiteSpace(d.Proforma) || !string.IsNullOrWhiteSpace(d.PathProforma))
                    {
                        proformasPedido.Add((d.Proforma.Trim(), d.PathProforma.Trim()));
                    }
                }

                foreach ((string prof, string path) in p.ProformasAdicionales)
                {
                    if (!string.IsNullOrWhiteSpace(prof) || !string.IsNullOrWhiteSpace(path))
                    {
                        proformasPedido.Add((prof.Trim(), path.Trim()));
                    }
                }

                if (proformasPedido.Count > 0)
                {
                    await ExecuteTxAsync(conn, tx, "DELETE FROM pedido_proforma WHERE id_pedido = @id;", ct, ("@id", p.IdPedido)).ConfigureAwait(false);
                    foreach ((string prof, string path) in proformasPedido)
                    {
                        cmdProf.Parameters["@idp"].Value = p.IdPedido;
                        cmdProf.Parameters["@p"].Value = prof;
                        cmdProf.Parameters["@pa"].Value = path;
                        await cmdProf.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                    }
                }
            }
        }

        int recImp = 0;
        int orphanRec = 0;
        await using (SqliteCommand cmdRec = conn.CreateCommand())
        {
            cmdRec.Transaction = tx;
            cmdRec.CommandText = """
                INSERT INTO item_recibidos(id_pedido, id_item, n_ingreso, fecha_ingreso, cantidad, observacion, usuario)
                VALUES(@idp, @idi, @ing, @fec, @cant, @obs, @usr)
                ON CONFLICT(id_pedido, id_item, n_ingreso) DO UPDATE SET
                    fecha_ingreso = excluded.fecha_ingreso,
                    cantidad = excluded.cantidad,
                    observacion = excluded.observacion,
                    usuario = excluded.usuario;
                """;
            cmdRec.Parameters.Add("@idp", SqliteType.Text);
            cmdRec.Parameters.Add("@idi", SqliteType.Integer);
            cmdRec.Parameters.Add("@ing", SqliteType.Integer);
            cmdRec.Parameters.Add("@fec", SqliteType.Text);
            cmdRec.Parameters.Add("@cant", SqliteType.Real);
            cmdRec.Parameters.Add("@obs", SqliteType.Text);
            cmdRec.Parameters.Add("@usr", SqliteType.Text);
            cmdRec.Prepare();
            foreach (RecepcionItem r in recepciones)
            {
                if (!validPedidos.Contains(r.IdPedido) || !validItems.Contains(r.IdItem))
                {
                    orphanRec++;
                    filasOmitidasPorRelaciones++;
                    continue;
                }

                cmdRec.Parameters["@idp"].Value = r.IdPedido;
                cmdRec.Parameters["@idi"].Value = r.IdItem;
                cmdRec.Parameters["@ing"].Value = r.NumeroIngreso;
                cmdRec.Parameters["@fec"].Value = r.FechaIngreso.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                cmdRec.Parameters["@cant"].Value = (double)r.Cantidad;
                cmdRec.Parameters["@obs"].Value = r.Observacion;
                cmdRec.Parameters["@usr"].Value = string.IsNullOrWhiteSpace(r.Usuario) ? usuario : r.Usuario;
                await cmdRec.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                recImp++;
            }
        }

        List<string> allWarnings = [.. advertencias];
        if (missingItemDet > 0)
        {
            allWarnings.Add($"Se omitieron {missingItemDet} líneas en DETALLE_PEDIDO cuyo ID_ITEM no existe en ITEM.");
        }

        if (orphanRec > 0)
        {
            allWarnings.Add($"Se omitieron {orphanRec} recepciones huérfanas sin pedido o ítem válido en destino.");
        }

        if (filasOmitidasPorRelaciones > 0)
        {
            allWarnings.Add($"Se omitieron filas por relaciones padre faltantes o inválidas: {filasOmitidasPorRelaciones}.");
        }

        int rowsRead = filasLeidasOrigen >= 0
            ? filasLeidasOrigen
            : items.Count + grupos.Count + gruposItem.Count + destinos.Count + destinosItem.Count +
              costos.Count + cotizaciones.Count + cotizaciones.Sum(c => c.Detalles.Count) +
              pedidos.Count + pedidos.Sum(p => p.Detalles.Count) + recepciones.Count +
              pedidos.Sum(p => p.ProformasAdicionales.Count);
        int mappedRows = filasMapeadasImportables >= 0 ? filasMapeadasImportables : rowsRead;
        if (rowsRead < 0 || mappedRows < 0 || mappedRows > rowsRead ||
            filasOmitidasPorRelaciones < 0 || filasOmitidasPorRelaciones > mappedRows)
        {
            throw new InvalidDataException("Los conteos de filas Access mapeadas y leídas son inconsistentes; se revirtió la importación.");
        }

        int rowsImported = mappedRows - filasOmitidasPorRelaciones;
        int rowsOmitted = rowsRead - rowsImported;
        if (rowsImported + rowsOmitted != rowsRead)
        {
            throw new InvalidDataException("Los conteos de filas importadas y omitidas no coinciden con las filas Access leídas; se revirtió la importación.");
        }

        await VerifyMdbBatchIntegrityAsync(conn, tx, ct).ConfigureAwait(false);

        await ExecuteTxAsync(
            conn,
            tx,
            """
            INSERT INTO import_history(timestamp_utc, usuario, tipo_origen, origen_detalle, destino_detalle, leidos_origen, importados_nuevos, omitidos, estado, observacion)
            VALUES(@ts, @usr, 'Access MDB', @ori, @dst, @leidos, @imp, @omi, 'COMPLETADA', @obs);
            """,
            ct,
            ("@ts", nowUtc),
            ("@usr", usuario),
            ("@ori", rutaOrigen),
            ("@dst", DatabasePath),
            ("@leidos", rowsRead),
            ("@imp", rowsImported),
            ("@omi", rowsOmitted),
            ("@obs", $"Migración completa Access -> SQLite WAL v3. Anomalías saneadas: {anomaliasCorregidas}. Filas omitidas: {rowsOmitted}.")).ConfigureAwait(false);

        await AddAuditTxAsync(conn, tx, usuario, "MIGRAR_MDB", "AccessMDB", Path.GetFileName(rutaOrigen), $"Ítems={items.Count}, Pedidos={pedidos.Count}, Detalles={detImp}, Recepciones={recImp}, Anomalías={anomaliasCorregidas}", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        sw.Stop();
        AppLogger.Metric("Database", "ApplyMdbBatch", sw.ElapsedMilliseconds, $"items={items.Count}, pedidos={pedidos.Count}, det={detImp}");

        return new MdbMigrationSummary
        {
            FilasLeidasOrigen = rowsRead,
            FilasImportadas = rowsImported,
            FilasOmitidas = rowsOmitted,
            ItemsImportados = items.Count,
            GruposImportados = grupos.Count,
            DestinosImportados = destinos.Count,
            CostosImportados = costosImp,
            CotizacionesImportadas = cotizaciones.Count,
            PedidosImportados = pedidos.Count,
            DetallesPedidoImportados = detImp,
            RecepcionesImportadas = recImp,
            AnomaliasCorregidas = anomaliasCorregidas + missingItemDet + orphanRec,
            Advertencias = allWarnings
        };
    }

    public async Task RecordMdbImportFailureAsync(
        string rutaOrigen,
        string usuario,
        int filasLeidasOrigen,
        string observacion,
        CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        string detail = observacion.Length <= 2000 ? observacion : observacion[..2000];
        await ExecuteTxAsync(
            conn,
            tx,
            """
            INSERT INTO import_history(timestamp_utc, usuario, tipo_origen, origen_detalle, destino_detalle, leidos_origen, importados_nuevos, omitidos, estado, observacion)
            VALUES(@ts, @usr, 'Access MDB', @ori, @dst, @leidos, 0, 0, 'FALLIDA', @obs);
            """,
            ct,
            ("@ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)),
            ("@usr", usuario),
            ("@ori", rutaOrigen),
            ("@dst", DatabasePath),
            ("@leidos", Math.Max(0, filasLeidasOrigen)),
            ("@obs", detail)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    // IAuthRepository
    public async Task<Usuario?> GetUsuarioByUsernameAsync(string username, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        return await GetUsuarioByUsernameWithConnectionAsync(conn, username, ct).ConfigureAwait(false);
    }

    private static async Task<Usuario?> GetUsuarioByUsernameWithConnectionAsync(SqliteConnection conn, string username, CancellationToken ct)
    {
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT u.id, u.nombre_usuario, u.nombre_completo, u.perfil_id, rp.nombre,
                   u.password_hash, u.password_salt, u.activo, u.debe_cambiar_clave,
                   u.intentos_fallidos, u.bloqueado_hasta_utc, rp.permisos_json, u.creado_en_utc, u.ultimo_acceso_utc
            FROM usuarios u
            INNER JOIN role_profiles rp ON rp.id = u.perfil_id
            WHERE u.nombre_usuario COLLATE NOCASE = @u;
            """;
        cmd.Parameters.AddWithValue("@u", username.Trim());

        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        return await rdr.ReadAsync(ct).ConfigureAwait(false) ? ReadUsuario(rdr) : null;
    }

    public async Task<IReadOnlyList<Usuario>> GetUsuariosAsync(CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT u.id, u.nombre_usuario, u.nombre_completo, u.perfil_id, rp.nombre,
                   u.password_hash, u.password_salt, u.activo, u.debe_cambiar_clave,
                   u.intentos_fallidos, u.bloqueado_hasta_utc, rp.permisos_json, u.creado_en_utc, u.ultimo_acceso_utc
            FROM usuarios u
            INNER JOIN role_profiles rp ON rp.id = u.perfil_id
            ORDER BY u.id ASC;
            """;

        List<Usuario> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(ReadUsuario(rdr));
        }

        return list;
    }

    public async Task<Usuario> CreateInitialAdminAsync(
        string username,
        string fullName,
        string password,
        CancellationToken ct = default)
    {
        string normalizedUsername = username.Trim();
        string normalizedFullName = fullName.Trim();
        if (normalizedUsername.Length is < 3 or > 64)
        {
            throw new ArgumentException("El usuario debe tener entre 3 y 64 caracteres.", nameof(username));
        }

        if (normalizedFullName.Length is < 2 or > 160)
        {
            throw new ArgumentException("Ingrese un nombre completo de entre 2 y 160 caracteres.", nameof(fullName));
        }

        (bool validPassword, string passwordMessage) = PasswordSecurity.ValidateComplexity(password);
        if (!validPassword)
        {
            throw new ArgumentException(passwordMessage, nameof(password));
        }

        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);

        await using (SqliteCommand countUsers = conn.CreateCommand())
        {
            countUsers.Transaction = tx;
            countUsers.CommandText = "SELECT COUNT(*) FROM usuarios;";
            if (Convert.ToInt64(await countUsers.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) != 0)
            {
                throw new InvalidOperationException("El administrador inicial ya fue creado; inicie sesión para administrar usuarios.");
            }
        }

        await using (SqliteCommand checkAdminProfile = conn.CreateCommand())
        {
            checkAdminProfile.Transaction = tx;
            checkAdminProfile.CommandText = "SELECT COUNT(*) FROM role_profiles WHERE id = 1 AND nombre = 'Administrador' COLLATE NOCASE;";
            if (Convert.ToInt64(await checkAdminProfile.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) != 1)
            {
                throw new InvalidOperationException("No se encontró el perfil de sistema Administrador; no se creó ningún usuario.");
            }
        }

        (string hash, string salt) = PasswordSecurity.HashPassword(password);
        string now = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        await ExecuteTxAsync(
            conn,
            tx,
            "INSERT INTO usuarios(nombre_usuario, nombre_completo, perfil_id, password_hash, password_salt, activo, debe_cambiar_clave, intentos_fallidos, creado_en_utc) VALUES(@u, @n, 1, @h, @s, 1, 0, 0, @ts);",
            ct,
            ("@u", normalizedUsername),
            ("@n", normalizedFullName),
            ("@h", hash),
            ("@s", salt),
            ("@ts", now)).ConfigureAwait(false);
        await AddAuditTxAsync(conn, tx, normalizedUsername, "CONFIGURAR_ADMIN_INICIAL", "Usuarios", normalizedUsername, "Primer administrador creado mediante el asistente de alta inicial.", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);

        return await GetUsuarioByUsernameWithConnectionAsync(conn, normalizedUsername, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException("El administrador se creó, pero no se pudo volver a leer desde la base de datos.");
    }

    public async Task<Usuario> SaveUsuarioAsync(Usuario usuario, string? plainPassword, string actor, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        string now = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        string normUser = usuario.NombreUsuario.Trim();

        if (usuario.Id <= 0)
        {
            await using (SqliteCommand chkDup = conn.CreateCommand())
            {
                chkDup.Transaction = tx;
                chkDup.CommandText = "SELECT COUNT(*) FROM usuarios WHERE nombre_usuario = @u COLLATE NOCASE;";
                chkDup.Parameters.AddWithValue("@u", normUser);
                if (Convert.ToInt64(await chkDup.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) > 0)
                {
                    throw new InvalidOperationException($"Ya existe una cuenta con el usuario '{normUser}'.");
                }
            }

            (string hash, string salt) = PasswordSecurity.HashPassword(plainPassword!);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO usuarios(nombre_usuario, nombre_completo, perfil_id, password_hash, password_salt, activo, debe_cambiar_clave, intentos_fallidos, creado_en_utc)
                VALUES(@u, @nc, @pid, @h, @s, @act, @dcc, 0, @ts);
                SELECT last_insert_rowid();
                """;
            cmd.Parameters.AddWithValue("@u", normUser);
            cmd.Parameters.AddWithValue("@nc", usuario.NombreCompleto.Trim());
            cmd.Parameters.AddWithValue("@pid", usuario.PerfilId);
            cmd.Parameters.AddWithValue("@h", hash);
            cmd.Parameters.AddWithValue("@s", salt);
            cmd.Parameters.AddWithValue("@act", usuario.Activo ? 1 : 0);
            cmd.Parameters.AddWithValue("@dcc", usuario.DebeCambiarClave ? 1 : 0);
            cmd.Parameters.AddWithValue("@ts", now);
            usuario.Id = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
            await AddAuditTxAsync(conn, tx, actor, "CREAR_USUARIO", "Usuarios", normUser, $"PerfilId={usuario.PerfilId}", ct).ConfigureAwait(false);
        }
        else
        {
            string existingUser = string.Empty;
            int existingPerfilId = 0;
            bool existingActivo = false;
            await using (SqliteCommand cur = conn.CreateCommand())
            {
                cur.Transaction = tx;
                cur.CommandText = "SELECT nombre_usuario, perfil_id, activo FROM usuarios WHERE id = @id;";
                cur.Parameters.AddWithValue("@id", usuario.Id);
                await using SqliteDataReader rdr = await cur.ExecuteReaderAsync(ct).ConfigureAwait(false);
                if (!await rdr.ReadAsync(ct).ConfigureAwait(false))
                {
                    throw new InvalidOperationException($"No existe el usuario #{usuario.Id}.");
                }

                existingUser = rdr.GetString(0);
                existingPerfilId = rdr.GetInt32(1);
                existingActivo = rdr.GetInt32(2) == 1;
            }

            if (string.Equals(existingUser, actor, StringComparison.OrdinalIgnoreCase) && !usuario.Activo)
            {
                throw new InvalidOperationException("No puede desactivar su propia cuenta con sesión iniciada.");
            }

            if (existingPerfilId == 1 && existingActivo && (usuario.PerfilId != 1 || !usuario.Activo))
            {
                await using SqliteCommand admCnt = conn.CreateCommand();
                admCnt.Transaction = tx;
                admCnt.CommandText = "SELECT COUNT(*) FROM usuarios WHERE perfil_id = 1 AND activo = 1 AND id != @id;";
                admCnt.Parameters.AddWithValue("@id", usuario.Id);
                if (Convert.ToInt64(await admCnt.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) == 0)
                {
                    throw new InvalidOperationException("Debe permanecer al menos un Administrador activo en el sistema.");
                }
            }

            await using (SqliteCommand chkDup = conn.CreateCommand())
            {
                chkDup.Transaction = tx;
                chkDup.CommandText = "SELECT COUNT(*) FROM usuarios WHERE nombre_usuario = @u COLLATE NOCASE AND id != @id;";
                chkDup.Parameters.AddWithValue("@u", normUser);
                chkDup.Parameters.AddWithValue("@id", usuario.Id);
                if (Convert.ToInt64(await chkDup.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) > 0)
                {
                    throw new InvalidOperationException($"Ya existe otra cuenta con el usuario '{normUser}'.");
                }
            }

            int affected = await ExecuteTxAsync(
                conn,
                tx,
                """
                UPDATE usuarios
                SET nombre_usuario = @u, nombre_completo = @nc, perfil_id = @pid, activo = @act, debe_cambiar_clave = @dcc, intentos_fallidos = 0, bloqueado_hasta_utc = NULL
                WHERE id = @id;
                """,
                ct,
                ("@id", usuario.Id),
                ("@u", normUser),
                ("@nc", usuario.NombreCompleto.Trim()),
                ("@pid", usuario.PerfilId),
                ("@act", usuario.Activo ? 1 : 0),
                ("@dcc", usuario.DebeCambiarClave ? 1 : 0)).ConfigureAwait(false);

            if (affected == 0)
            {
                throw new InvalidOperationException($"No existe el usuario #{usuario.Id}.");
            }

            if (!string.IsNullOrWhiteSpace(plainPassword))
            {
                (string hash, string salt) = PasswordSecurity.HashPassword(plainPassword);
                await ExecuteTxAsync(conn, tx, "UPDATE usuarios SET password_hash = @h, password_salt = @s WHERE id = @id;", ct, ("@id", usuario.Id), ("@h", hash), ("@s", salt)).ConfigureAwait(false);
            }

            await AddAuditTxAsync(conn, tx, actor, "ACTUALIZAR_USUARIO", "Usuarios", normUser, $"Activo={usuario.Activo}, PerfilId={usuario.PerfilId}, ClaveModificada={!string.IsNullOrWhiteSpace(plainPassword)}", ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return (await GetUsuarioByUsernameWithConnectionAsync(conn, normUser, ct).ConfigureAwait(false)) ?? usuario;
    }

    public async Task DeleteUsuarioAsync(int userId, string actor, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);

        string targetUser;
        int perfilId;
        bool activo;
        await using (SqliteCommand cur = conn.CreateCommand())
        {
            cur.Transaction = tx;
            cur.CommandText = "SELECT nombre_usuario, perfil_id, activo FROM usuarios WHERE id = @id;";
            cur.Parameters.AddWithValue("@id", userId);
            await using SqliteDataReader rdr = await cur.ExecuteReaderAsync(ct).ConfigureAwait(false);
            if (!await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                throw new InvalidOperationException($"No existe el usuario #{userId}.");
            }

            targetUser = rdr.GetString(0);
            perfilId = rdr.GetInt32(1);
            activo = rdr.GetInt32(2) == 1;
        }

        if (string.Equals(targetUser, actor, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("No puede eliminar su propia cuenta con sesión iniciada.");
        }

        if (perfilId == 1 && activo)
        {
            await using SqliteCommand admCnt = conn.CreateCommand();
            admCnt.Transaction = tx;
            admCnt.CommandText = "SELECT COUNT(*) FROM usuarios WHERE perfil_id = 1 AND activo = 1 AND id != @id;";
            admCnt.Parameters.AddWithValue("@id", userId);
            if (Convert.ToInt64(await admCnt.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) == 0)
            {
                throw new InvalidOperationException("No se puede eliminar el último usuario Administrador activo del sistema.");
            }
        }

        await ExecuteTxAsync(conn, tx, "DELETE FROM usuarios WHERE id = @id;", ct, ("@id", userId)).ConfigureAwait(false);
        await AddAuditTxAsync(conn, tx, actor, "ELIMINAR_USUARIO", "Usuarios", targetUser, $"Usuario #{userId} eliminado.", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task UnlockUsuarioAsync(int userId, string actor, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);

        string targetUser = string.Empty;
        await using (SqliteCommand cur = conn.CreateCommand())
        {
            cur.Transaction = tx;
            cur.CommandText = "SELECT nombre_usuario FROM usuarios WHERE id = @id;";
            cur.Parameters.AddWithValue("@id", userId);
            object? val = await cur.ExecuteScalarAsync(ct).ConfigureAwait(false);
            if (val is null || val == DBNull.Value)
            {
                throw new InvalidOperationException($"No existe el usuario #{userId}.");
            }

            targetUser = Convert.ToString(val, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        await ExecuteTxAsync(
            conn,
            tx,
            "UPDATE usuarios SET intentos_fallidos = 0, bloqueado_hasta_utc = NULL WHERE id = @id;",
            ct,
            ("@id", userId)).ConfigureAwait(false);
        await AddAuditTxAsync(conn, tx, actor, "DESBLOQUEAR_USUARIO", "Usuarios", targetUser, "Intentos fallidos reiniciados y bloqueo limpiado.", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdatePasswordAsync(int userId, string hash, string salt, bool debeCambiarClave, string actor, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        int affected = await ExecuteTxAsync(
            conn,
            tx,
            "UPDATE usuarios SET password_hash = @h, password_salt = @s, debe_cambiar_clave = @dcc WHERE id = @id;",
            ct,
            ("@id", userId),
            ("@h", hash),
            ("@s", salt),
            ("@dcc", debeCambiarClave ? 1 : 0)).ConfigureAwait(false);

        if (affected == 0)
        {
            throw new InvalidOperationException($"No existe el usuario #{userId}.");
        }

        await AddAuditTxAsync(conn, tx, actor, "CAMBIO_CLAVE", "Usuarios", userId.ToString(CultureInfo.InvariantCulture), "Contraseña actualizada PBKDF2-SHA256", ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task RegisterLoginSuccessAsync(int userId, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await ExecuteTxAsync(
            conn,
            null,
            "UPDATE usuarios SET intentos_fallidos = 0, bloqueado_hasta_utc = NULL, ultimo_acceso_utc = @ts WHERE id = @id;",
            ct,
            ("@id", userId),
            ("@ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture))).ConfigureAwait(false);
    }

    public async Task RegisterLoginFailureAsync(int userId, int intentos, DateTime? bloqueadoHastaUtc, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await ExecuteTxAsync(
            conn,
            null,
            """
            UPDATE usuarios
            SET intentos_fallidos = CASE WHEN intentos_fallidos + 1 > @int THEN intentos_fallidos + 1 ELSE @int END,
                bloqueado_hasta_utc = CASE
                    WHEN @bl IS NOT NULL THEN @bl
                    WHEN intentos_fallidos + 1 >= 5 THEN COALESCE(@blFallback, bloqueado_hasta_utc)
                    ELSE bloqueado_hasta_utc
                END
            WHERE id = @id;
            """,
            ct,
            ("@id", userId),
            ("@int", intentos),
            ("@bl", bloqueadoHastaUtc?.ToString("O", CultureInfo.InvariantCulture)),
            ("@blFallback", DateTime.UtcNow.AddSeconds(30).ToString("O", CultureInfo.InvariantCulture))).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<PerfilRol>> GetPerfilesAsync(CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, nombre, descripcion, es_sistema, permisos_json FROM role_profiles ORDER BY id ASC;";

        List<PerfilRol> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            List<PermisoSistema> perms = DeserializePermissionsSafe(rdr.GetString(4), rdr.GetString(1));
            list.Add(new PerfilRol
            {
                Id = rdr.GetInt32(0),
                Nombre = rdr.GetString(1),
                Descripcion = rdr.GetString(2),
                EsSistema = rdr.GetInt32(3) == 1,
                Permisos = perms
            });
        }

        return list;
    }

    public async Task<PerfilRol> SavePerfilAsync(PerfilRol perfil, string actor, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteTransaction tx = conn.BeginTransaction(IsolationLevel.Serializable);
        string nom = perfil.Nombre.Trim();

        await using (SqliteCommand dupCmd = conn.CreateCommand())
        {
            dupCmd.Transaction = tx;
            dupCmd.CommandText = "SELECT COUNT(*) FROM role_profiles WHERE nombre = @nom COLLATE NOCASE AND id <> @id;";
            dupCmd.Parameters.AddWithValue("@nom", nom);
            dupCmd.Parameters.AddWithValue("@id", perfil.Id);
            if (Convert.ToInt64(await dupCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) > 0)
            {
                throw new InvalidOperationException($"Ya existe un perfil llamado '{nom}'.");
            }
        }

        if (perfil.Id <= 0)
        {
            string permJson = JsonSerializer.Serialize(perfil.Permisos);
            await using SqliteCommand cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO role_profiles(nombre, descripcion, es_sistema, permisos_json)
                VALUES(@nom, @desc, 0, @perm);
                SELECT last_insert_rowid();
                """;
            cmd.Parameters.AddWithValue("@nom", nom);
            cmd.Parameters.AddWithValue("@desc", perfil.Descripcion.Trim());
            cmd.Parameters.AddWithValue("@perm", permJson);
            perfil.Id = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
            await AddAuditTxAsync(conn, tx, actor, "CREAR_PERFIL", "Perfiles", perfil.Id.ToString(CultureInfo.InvariantCulture), nom, ct).ConfigureAwait(false);
        }
        else
        {
            bool esSistema = false;
            string currentName = nom;
            await using (SqliteCommand sysCmd = conn.CreateCommand())
            {
                sysCmd.Transaction = tx;
                sysCmd.CommandText = "SELECT es_sistema, nombre FROM role_profiles WHERE id = @id;";
                sysCmd.Parameters.AddWithValue("@id", perfil.Id);
                await using SqliteDataReader rdr = await sysCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
                if (!await rdr.ReadAsync(ct).ConfigureAwait(false))
                {
                    throw new InvalidOperationException($"No existe el perfil #{perfil.Id}.");
                }

                esSistema = rdr.GetInt32(0) == 1;
                currentName = rdr.GetString(1);
            }

            if (esSistema && !string.Equals(currentName, nom, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"No está permitido renombrar el perfil del sistema '{currentName}'.");
            }

            List<PermisoSistema> effectivePerms = [.. perfil.Permisos.Distinct()];
            if (esSistema && perfil.Id == 1)
            {
                if (!effectivePerms.Contains(PermisoSistema.AdministrarSeguridad))
                    effectivePerms.Add(PermisoSistema.AdministrarSeguridad);
                if (!effectivePerms.Contains(PermisoSistema.ConfigurarSistema))
                    effectivePerms.Add(PermisoSistema.ConfigurarSistema);
            }

            perfil.Nombre = nom;
            perfil.Permisos = effectivePerms;
            string permJson = JsonSerializer.Serialize(effectivePerms);

            await ExecuteTxAsync(
                conn,
                tx,
                "UPDATE role_profiles SET nombre = @nom, descripcion = @desc, permisos_json = @perm WHERE id = @id;",
                ct,
                ("@id", perfil.Id),
                ("@nom", nom),
                ("@desc", perfil.Descripcion.Trim()),
                ("@perm", permJson)).ConfigureAwait(false);
            await AddAuditTxAsync(conn, tx, actor, "ACTUALIZAR_PERFIL", "Perfiles", perfil.Id.ToString(CultureInfo.InvariantCulture), $"{nom} ({effectivePerms.Count} permisos)", ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return perfil;
    }

    public async Task AddAuditAsync(string usuario, string accion, string entidad, string registroId, string detalle, CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await AddAuditTxAsync(conn, null, usuario, accion, entidad, registroId, detalle, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AuditEntry>> GetAuditLogsAsync(DateTime? desdeUtc = null, DateTime? hastaUtc = null, string? filtro = null, int maxRows = 300, CancellationToken ct = default)
    {
        int safeLimit = Math.Clamp(maxRows <= 0 ? 300 : maxRows, 1, 5000);
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        List<string> where = [];
        if (desdeUtc.HasValue)
        {
            where.Add("timestamp_utc >= @desde");
            cmd.Parameters.AddWithValue("@desde", desdeUtc.Value.ToString("O", CultureInfo.InvariantCulture));
        }

        if (hastaUtc.HasValue)
        {
            where.Add("timestamp_utc <= @hasta");
            cmd.Parameters.AddWithValue("@hasta", hastaUtc.Value.ToString("O", CultureInfo.InvariantCulture));
        }

        string q = (filtro ?? string.Empty).Trim();
        if (!string.IsNullOrEmpty(q))
        {
            where.Add("(usuario LIKE @q COLLATE NOCASE ESCAPE '\\' OR accion LIKE @q COLLATE NOCASE ESCAPE '\\' OR entidad LIKE @q COLLATE NOCASE ESCAPE '\\' OR registro_id LIKE @q COLLATE NOCASE ESCAPE '\\' OR detalle LIKE @q COLLATE NOCASE ESCAPE '\\')");
            cmd.Parameters.AddWithValue("@q", $"%{EscapeLikePattern(q)}%");
        }

        string whereSql = where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : string.Empty;
        cmd.CommandText = $"""
            SELECT id, timestamp_utc, usuario, accion, entidad, registro_id, detalle
            FROM audit_log
            {whereSql}
            ORDER BY id DESC
            LIMIT @lim;
            """;
        cmd.Parameters.AddWithValue("@lim", safeLimit);

        List<AuditEntry> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new AuditEntry
            {
                Id = rdr.GetInt64(0),
                TimestampUtc = rdr.GetString(1),
                Usuario = rdr.GetString(2),
                Accion = rdr.GetString(3),
                Entidad = rdr.GetString(4),
                RegistroId = rdr.GetString(5),
                Detalle = rdr.GetString(6)
            });
        }

        return list;
    }

    public async Task<IReadOnlyList<ImportHistoryEntry>> GetImportHistoryAsync(int maxRows = 100, CancellationToken ct = default)
    {
        int safeLimit = Math.Clamp(maxRows <= 0 ? 100 : maxRows, 1, 5000);
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, timestamp_utc, usuario, tipo_origen, origen_detalle, destino_detalle, leidos_origen, importados_nuevos, omitidos, estado, observacion
            FROM import_history
            ORDER BY id DESC
            LIMIT @lim;
            """;
        cmd.Parameters.AddWithValue("@lim", safeLimit);

        List<ImportHistoryEntry> list = [];
        await using SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await rdr.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new ImportHistoryEntry
            {
                Id = rdr.GetInt64(0),
                TimestampUtc = rdr.GetString(1),
                Usuario = rdr.GetString(2),
                TipoOrigen = rdr.GetString(3),
                OrigenDetalle = rdr.GetString(4),
                DestinoDetalle = rdr.GetString(5),
                LeidosOrigen = rdr.GetInt32(6),
                ImportadosNuevos = rdr.GetInt32(7),
                Omitidos = rdr.GetInt32(8),
                Estado = rdr.GetString(9),
                Observacion = rdr.GetString(10)
            });
        }

        return list;
    }

    private static string ToDbEstadoPedido(EstadoPedido estado) => estado switch
    {
        EstadoPedido.Anulado => "anulado",
        EstadoPedido.Pendiente => "pendiente",
        EstadoPedido.Completado => "completado",
        _ => "estado"
    };

    private static PedidoImportacion ReadPedidoHeader(SqliteDataReader rdr) => new()
    {
        IdPedido = rdr.GetString(0),
        Planta = DomainNormalizer.ParsePlanta(rdr.GetString(1), rdr.GetString(0)),
        FechaPedido = DomainNormalizer.ParseLegacyDate(rdr.GetString(2)),
        EstadoPedido = DomainNormalizer.ParseEstadoPedido(rdr.GetString(3)),
        Tramite = DomainNormalizer.ParseTramite(rdr.GetString(4)),
        AsuntoProveedor = rdr.GetString(5),
        MonedaPrincipal = DomainNormalizer.ParseMoneda(rdr.GetString(6)),
        Subtotal = Convert.ToDecimal(rdr.GetDouble(7)),
        DescCostoA1 = rdr.GetString(8),
        ValorCostoA1 = Convert.ToDecimal(rdr.GetDouble(9)),
        DescCostoA2 = rdr.GetString(10),
        ValorCostoA2 = Convert.ToDecimal(rdr.GetDouble(11)),
        DescCostoA3 = rdr.GetString(12),
        ValorCostoA3 = Convert.ToDecimal(rdr.GetDouble(13)),
        DescCostoA4 = rdr.GetString(14),
        ValorCostoA4 = Convert.ToDecimal(rdr.GetDouble(15)),
        Total = Convert.ToDecimal(rdr.GetDouble(16)),
        TasaDkkLibraUsd = Convert.ToDecimal(rdr.GetDouble(17)),
        TasaUsdEuro = Convert.ToDecimal(rdr.GetDouble(18)),
        TasaClp = Convert.ToDecimal(rdr.GetDouble(19)),
        TotalPesos = Convert.ToDecimal(rdr.GetDouble(20)),
        IdConsulta = rdr.GetInt32(21),
        NumeroPedidoSap = rdr.GetString(22),
        CreadoPor = rdr.GetString(23),
        ActualizadoEnUtc = rdr.GetString(24),
        DeRemitentes = rdr.GetString(25),
        ParaDestinatario = rdr.GetString(26),
        CcDestinatario = rdr.GetString(27)
    };

    public async Task<IReadOnlyList<ProformaAnalisisItem>> GetProformasAnalisisAsync(
        PlantaCodigo? planta = null,
        EstadoPedido? estado = null,
        DateOnly? desde = null,
        DateOnly? hasta = null,
        string? filtro = null,
        bool soloConArchivo = false,
        CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        List<string> where = [];
        await using SqliteCommand cmd = conn.CreateCommand();

        if (planta.HasValue)
        {
            where.Add("p.planta = @pl");
            cmd.Parameters.AddWithValue("@pl", planta.Value.ToString());
        }

        if (estado.HasValue)
        {
            switch (estado.Value)
            {
                case EstadoPedido.Anulado:
                    where.Add("p.estado_pedido COLLATE NOCASE = 'anulado'");
                    break;
                case EstadoPedido.Completado:
                    where.Add("p.estado_pedido COLLATE NOCASE IN ('completado', 'recibido')");
                    break;
                case EstadoPedido.Pendiente:
                    where.Add("p.estado_pedido COLLATE NOCASE = 'pendiente'");
                    break;
                default:
                    where.Add("p.estado_pedido COLLATE NOCASE NOT IN ('anulado', 'completado', 'recibido', 'pendiente')");
                    break;
            }
        }

        if (desde.HasValue)
        {
            where.Add("p.fecha_pedido >= @d1");
            cmd.Parameters.AddWithValue("@d1", desde.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        if (hasta.HasValue)
        {
            where.Add("p.fecha_pedido <= @d2");
            cmd.Parameters.AddWithValue("@d2", hasta.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        string whereSql = where.Count == 0 ? string.Empty : "AND " + string.Join(" AND ", where);
        cmd.CommandText = $"""
            SELECT p.id_pedido, p.planta, p.fecha_pedido, p.estado_pedido, p.tramite_pedido,
                   p.asunto_pedido, p.moneda_principal, p.dkk_usd_observado, p.usd_euro_observado,
                   p.usd_clp_observado, p.n_pedido_sap, p.creado_por,
                   d.id_item, d.posicion, d.cod_sap, d.cod_proveedor, d.desc_item, d.destino_item,
                   d.proforma, d.path_proforma, d.cantidad, d.costo_item, d.moneda, d.estado_recepcion
            FROM detalle_pedido d
            INNER JOIN pedidos p ON p.id_pedido = d.id_pedido
            WHERE ((TRIM(d.proforma) <> '' AND TRIM(d.proforma) <> '0') OR TRIM(d.path_proforma) <> '')
              {whereSql}
            ORDER BY p.fecha_pedido DESC, p.id_pedido DESC, d.posicion ASC;
            """;

        static string CleanProformaNumber(string raw)
        {
            string t = raw.Trim();
            return t == "0" ? string.Empty : t;
        }

        Dictionary<(string IdPedido, string ProformaKey), (ProformaAnalisisItem Group, decimal Dkk, decimal Eur, decimal Clp)> groups = [];
        await using (SqliteDataReader rdr = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
        {
            while (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                string idPedido = rdr.GetString(0);
                string proforma = CleanProformaNumber(rdr.GetString(18));
                string pathProforma = rdr.GetString(19).Trim();
                string keyLabel = string.IsNullOrWhiteSpace(proforma) ? "(Adjunto sin N°)" : proforma;
                (string, string) key = (idPedido.ToUpperInvariant(), keyLabel.ToUpperInvariant());

                if (!groups.TryGetValue(key, out var entry))
                {
                    ProformaAnalisisItem item = new()
                    {
                        Proforma = keyLabel,
                        IdPedido = idPedido,
                        Planta = DomainNormalizer.ParsePlanta(rdr.GetString(1), idPedido),
                        FechaPedido = DateOnly.TryParse(rdr.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly fp) ? fp : DateOnly.FromDateTime(DateTime.Today),
                        EstadoPedido = DomainNormalizer.ParseEstadoPedido(rdr.GetString(3)),
                        Tramite = DomainNormalizer.ParseTramite(rdr.GetString(4)),
                        AsuntoProveedor = rdr.GetString(5),
                        MonedaPrincipal = DomainNormalizer.ParseMoneda(rdr.GetString(6)),
                        NumeroPedidoSap = rdr.GetString(10),
                        CreadoPor = rdr.GetString(11),
                        PathProforma = pathProforma
                    };
                    entry = (
                        item,
                        Convert.ToDecimal(rdr.GetDouble(7), CultureInfo.InvariantCulture),
                        Convert.ToDecimal(rdr.GetDouble(8), CultureInfo.InvariantCulture),
                        Convert.ToDecimal(rdr.GetDouble(9), CultureInfo.InvariantCulture));
                    groups[key] = entry;
                }

                if (string.IsNullOrWhiteSpace(entry.Group.PathProforma) && !string.IsNullOrWhiteSpace(pathProforma))
                {
                    entry.Group.PathProforma = pathProforma;
                }

                DetallePedido det = new()
                {
                    IdPedido = idPedido,
                    IdItem = rdr.GetInt32(12),
                    Posicion = rdr.GetInt32(13),
                    CodSap = rdr.GetString(14),
                    CodProveedor = rdr.GetString(15),
                    Descripcion = rdr.GetString(16),
                    Destino = rdr.GetString(17),
                    Proforma = proforma,
                    PathProforma = pathProforma,
                    Cantidad = Convert.ToDecimal(rdr.GetDouble(20), CultureInfo.InvariantCulture),
                    CostoUnitario = Convert.ToDecimal(rdr.GetDouble(21), CultureInfo.InvariantCulture),
                    Moneda = DomainNormalizer.ParseMoneda(rdr.GetString(22)),
                    EstadoRecepcion = DomainNormalizer.ParseEstadoRecepcion(rdr.GetString(23))
                };
                entry.Group.Lineas.Add(det);
            }
        }

        await using (SqliteCommand cmdExtra = conn.CreateCommand())
        {
            foreach (SqliteParameter p in cmd.Parameters)
            {
                cmdExtra.Parameters.AddWithValue(p.ParameterName, p.Value ?? DBNull.Value);
            }

            cmdExtra.CommandText = $"""
                SELECT p.id_pedido, p.planta, p.fecha_pedido, p.estado_pedido, p.tramite_pedido,
                       p.asunto_pedido, p.moneda_principal, p.dkk_usd_observado, p.usd_euro_observado,
                       p.usd_clp_observado, p.n_pedido_sap, p.creado_por, pp.proforma, pp.path_proforma
                FROM pedido_proforma pp
                INNER JOIN pedidos p ON p.id_pedido = pp.id_pedido
                WHERE ((TRIM(pp.proforma) <> '' AND TRIM(pp.proforma) <> '0') OR TRIM(pp.path_proforma) <> '')
                  {whereSql};
                """;
            await using SqliteDataReader rdr = await cmdExtra.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await rdr.ReadAsync(ct).ConfigureAwait(false))
            {
                string idPedido = rdr.GetString(0);
                string proforma = CleanProformaNumber(rdr.GetString(12));
                string pathProforma = rdr.GetString(13).Trim();
                string keyLabel = string.IsNullOrWhiteSpace(proforma) ? "(Adjunto sin N°)" : proforma;
                (string, string) key = (idPedido.ToUpperInvariant(), keyLabel.ToUpperInvariant());

                if (!groups.TryGetValue(key, out var entry))
                {
                    ProformaAnalisisItem item = new()
                    {
                        Proforma = keyLabel,
                        IdPedido = idPedido,
                        Planta = DomainNormalizer.ParsePlanta(rdr.GetString(1), idPedido),
                        FechaPedido = DateOnly.TryParse(rdr.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly fp) ? fp : DateOnly.FromDateTime(DateTime.Today),
                        EstadoPedido = DomainNormalizer.ParseEstadoPedido(rdr.GetString(3)),
                        Tramite = DomainNormalizer.ParseTramite(rdr.GetString(4)),
                        AsuntoProveedor = rdr.GetString(5),
                        MonedaPrincipal = DomainNormalizer.ParseMoneda(rdr.GetString(6)),
                        NumeroPedidoSap = rdr.GetString(10),
                        CreadoPor = rdr.GetString(11),
                        PathProforma = pathProforma
                    };
                    groups[key] = (
                        item,
                        Convert.ToDecimal(rdr.GetDouble(7), CultureInfo.InvariantCulture),
                        Convert.ToDecimal(rdr.GetDouble(8), CultureInfo.InvariantCulture),
                        Convert.ToDecimal(rdr.GetDouble(9), CultureInfo.InvariantCulture));
                }
                else if (string.IsNullOrWhiteSpace(entry.Group.PathProforma) && !string.IsNullOrWhiteSpace(pathProforma))
                {
                    entry.Group.PathProforma = pathProforma;
                }
            }
        }

        string? q = string.IsNullOrWhiteSpace(filtro) ? null : filtro.Trim();
        List<ProformaAnalisisItem> result = new(groups.Count);
        foreach ((ProformaAnalisisItem grp, decimal dkk, decimal eur, decimal clp) in groups.Values)
        {
            grp.LineasAsociadas = grp.Lineas.Count;
            decimal qtySum = 0m;
            HashSet<string> destinos = new(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < grp.Lineas.Count; i++)
            {
                DetallePedido ln = grp.Lineas[i];
                qtySum += ln.Cantidad;
                string dst = ln.Destino.Trim();
                if (dst.Length > 0)
                {
                    destinos.Add(dst);
                }
            }

            grp.CantidadTotal = Math.Round(qtySum, 3, MidpointRounding.AwayFromZero);
            grp.DestinosResumen = destinos.Count == 0 ? string.Empty : string.Join(", ", destinos);
            if (grp.Lineas.Count > 0)
            {
                grp.MonedaPrincipal = grp.Lineas[0].Moneda;
                // En reportes históricos tolera posibles anomalías extremas de doble signo sin abortar toda la consulta
                List<DetallePedido> sanitized = grp.Lineas.Any(l => l.Cantidad < 0m && l.CostoUnitario < 0m)
                    ? grp.Lineas.Select(l => (l.Cantidad < 0m && l.CostoUnitario < 0m)
                        ? new DetallePedido
                        {
                            IdPedido = l.IdPedido,
                            IdItem = l.IdItem,
                            Posicion = l.Posicion,
                            CodSap = l.CodSap,
                            CodProveedor = l.CodProveedor,
                            Descripcion = l.Descripcion,
                            Destino = l.Destino,
                            Proforma = l.Proforma,
                            PathProforma = l.PathProforma,
                            Cantidad = Math.Abs(l.Cantidad),
                            CostoUnitario = Math.Abs(l.CostoUnitario),
                            Moneda = l.Moneda,
                            EstadoRecepcion = l.EstadoRecepcion,
                            FechaRecepcion = l.FechaRecepcion,
                            CantidadRecibida = l.CantidadRecibida
                        }
                        : l).ToList()
                    : grp.Lineas;
                Domain.ValueObjects.PedidoTotalesCalculo calc = ImportacionCalculator.CalcularTotales(sanitized, 0m, 0m, 0m, 0m, dkk, eur, clp);
                grp.MontoProforma = calc.SubtotalDetalle;
                grp.MontoClpEstimado = calc.TotalPesos;
            }

            if (soloConArchivo && !grp.TieneArchivoAdjunto)
            {
                continue;
            }

            if (q is not null)
            {
                bool matches =
                    grp.Proforma.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || grp.IdPedido.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || grp.AsuntoProveedor.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || grp.NumeroPedidoSap.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || grp.DestinosResumen.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || grp.PathProforma.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || grp.Lineas.Any(l =>
                        l.CodSap.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || l.CodProveedor.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || l.Descripcion.Contains(q, StringComparison.OrdinalIgnoreCase));
                if (!matches)
                {
                    continue;
                }
            }

            result.Add(grp);
        }

        result.Sort((a, b) =>
        {
            int cmp = b.FechaPedido.CompareTo(a.FechaPedido);
            if (cmp != 0) return cmp;
            cmp = string.Compare(b.IdPedido, a.IdPedido, StringComparison.OrdinalIgnoreCase);
            return cmp != 0 ? cmp : string.Compare(a.Proforma, b.Proforma, StringComparison.OrdinalIgnoreCase);
        });
        return result;
    }

    private static async Task SyncCatalogItemsTxAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        IEnumerable<(int IdItem, string CodSap, string CodProveedor, string Descripcion)> lines,
        string nowUtc,
        string usuario,
        CancellationToken ct)
    {
        HashSet<int> processed = [];
        foreach ((int idItem, string rawSap, string rawProv, string rawDesc) in lines)
        {
            if (idItem <= 0 || !processed.Add(idItem))
            {
                continue;
            }

            string curSap = string.Empty;
            string curProv = string.Empty;
            string curDesc = string.Empty;
            bool exists = false;

            await using (SqliteCommand sel = conn.CreateCommand())
            {
                sel.Transaction = tx;
                sel.CommandText = "SELECT cod_sap, cod_proveedor, desc_item FROM item WHERE id_item = @id;";
                sel.Parameters.AddWithValue("@id", idItem);
                await using SqliteDataReader rdr = await sel.ExecuteReaderAsync(ct).ConfigureAwait(false);
                if (await rdr.ReadAsync(ct).ConfigureAwait(false))
                {
                    exists = true;
                    curSap = rdr.GetString(0);
                    curProv = rdr.GetString(1);
                    curDesc = rdr.GetString(2);
                }
            }

            if (!exists)
            {
                continue;
            }

            string cleanSap = (rawSap ?? string.Empty).Trim();
            string cleanProv = (rawProv ?? string.Empty).Trim();
            string cleanDesc = (rawDesc ?? string.Empty).Trim();

            string newSap = string.IsNullOrEmpty(cleanSap) ? curSap : cleanSap;
            string newProv = string.IsNullOrEmpty(cleanProv) ? curProv : cleanProv;
            string newDesc = string.IsNullOrEmpty(cleanDesc) ? curDesc : cleanDesc;

            if (string.Equals(newSap, curSap, StringComparison.Ordinal)
                && string.Equals(newProv, curProv, StringComparison.Ordinal)
                && string.Equals(newDesc, curDesc, StringComparison.Ordinal))
            {
                continue;
            }

            await ExecuteTxAsync(
                conn,
                tx,
                "UPDATE item SET cod_sap = @sap, cod_proveedor = @prov, desc_item = @desc, actualizado_en_utc = @ts WHERE id_item = @id;",
                ct,
                ("@id", idItem),
                ("@sap", newSap),
                ("@prov", newProv),
                ("@desc", newDesc),
                ("@ts", nowUtc)).ConfigureAwait(false);

            if (!string.Equals(newSap, curSap, StringComparison.Ordinal))
            {
                await ExecuteTxAsync(conn, tx, "UPDATE grupos_item SET cod_sap = @sap WHERE id_item = @id;", ct, ("@id", idItem), ("@sap", newSap)).ConfigureAwait(false);
                await ExecuteTxAsync(conn, tx, "UPDATE costos_item SET cod_sap = @sap WHERE id_item = @id;", ct, ("@id", idItem), ("@sap", newSap)).ConfigureAwait(false);
            }

            await AddAuditTxAsync(
                conn,
                tx,
                usuario,
                "SINCRONIZAR_ITEM",
                "Item",
                idItem.ToString(CultureInfo.InvariantCulture),
                $"{newSap} | {newProv} | {newDesc}",
                ct).ConfigureAwait(false);
        }
    }

    private static Usuario ReadUsuario(SqliteDataReader rdr)
    {
        string? lockText = rdr.IsDBNull(10) ? null : rdr.GetString(10);
        DateTime? lockUtc = DateTime.TryParse(lockText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime dt) ? dt : null;
        string username = rdr.GetString(1);
        List<PermisoSistema> perms = DeserializePermissionsSafe(rdr.GetString(11), username);
        return new Usuario
        {
            Id = rdr.GetInt32(0),
            NombreUsuario = username,
            NombreCompleto = rdr.GetString(2),
            PerfilId = rdr.GetInt32(3),
            NombrePerfil = rdr.GetString(4),
            PasswordHash = rdr.GetString(5),
            PasswordSalt = rdr.GetString(6),
            Activo = rdr.GetInt32(7) == 1,
            DebeCambiarClave = rdr.GetInt32(8) == 1,
            IntentosFallidos = rdr.GetInt32(9),
            BloqueadoHastaUtc = lockUtc,
            Permisos = perms,
            CreadoEnUtc = rdr.GetString(12),
            UltimoAccesoUtc = rdr.GetString(13)
        };
    }

    private static List<PermisoSistema> DeserializePermissionsSafe(string json, string contextName)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            List<PermisoSistema>? raw = JsonSerializer.Deserialize<List<PermisoSistema>>(json);
            return raw is null ? [] : [.. raw.Where(Enum.IsDefined).Distinct()];
        }
        catch (Exception ex)
        {
            AppLogger.Warn("Security", "DeserializePermisos", $"JSON de permisos inválido para '{contextName}': {ex.Message}");
            return [];
        }
    }
}
