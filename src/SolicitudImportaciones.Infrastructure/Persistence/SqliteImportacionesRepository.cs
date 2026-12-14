using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Infrastructure.Persistence;

/// <summary>
/// Repositorio corporativo SQLite WAL para Solicitud de Importaciones:
/// maestro de repuestos, cotizaciones, solicitudes PE/TE, recepción en bodega, RBAC y auditoría.
/// </summary>
public sealed partial class SqliteImportacionesRepository : IImportacionesRepository, IAuthRepository
{
    private readonly string _connectionString;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _initialized;
    private bool _disposed;

    public string DatabasePath { get; }

    public SqliteImportacionesRepository(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        DatabasePath = Path.GetFullPath(databasePath);
        string? dir = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        SqliteConnectionStringBuilder builder = new()
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            // Private evita contención SQLITE_LOCKED de SharedCache sobre WAL concurrente
            Cache = SqliteCacheMode.Private,
            Pooling = true,
            DefaultTimeout = 15
        };
        _connectionString = builder.ToString();
    }

    private async Task<SqliteConnection> OpenConnectionAsync(CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SqliteConnection conn = new(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using SqliteCommand pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON; PRAGMA synchronous = NORMAL; PRAGMA busy_timeout = 8000; PRAGMA cache_size = -32000; PRAGMA temp_store = MEMORY;";
        await pragma.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        return conn;
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_initialized)
        {
            return;
        }

        await _initLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_initialized)
            {
                return;
            }

            await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
            const string ddl = """
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                PRAGMA foreign_keys = ON;
                PRAGMA temp_store = MEMORY;

                CREATE TABLE IF NOT EXISTS schema_migrations (
                    version INTEGER PRIMARY KEY,
                    description TEXT NOT NULL,
                    applied_utc TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS role_profiles (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    nombre TEXT NOT NULL UNIQUE,
                    descripcion TEXT NOT NULL DEFAULT '',
                    es_sistema INTEGER NOT NULL DEFAULT 0,
                    permisos_json TEXT NOT NULL DEFAULT '[]'
                );

                CREATE TABLE IF NOT EXISTS usuarios (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    nombre_usuario TEXT NOT NULL UNIQUE,
                    nombre_completo TEXT NOT NULL,
                    perfil_id INTEGER NOT NULL REFERENCES role_profiles(id),
                    password_hash TEXT NOT NULL,
                    password_salt TEXT NOT NULL,
                    activo INTEGER NOT NULL DEFAULT 1,
                    debe_cambiar_clave INTEGER NOT NULL DEFAULT 0,
                    intentos_fallidos INTEGER NOT NULL DEFAULT 0,
                    bloqueado_hasta_utc TEXT,
                    creado_en_utc TEXT NOT NULL,
                    ultimo_acceso_utc TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE IF NOT EXISTS audit_log (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    timestamp_utc TEXT NOT NULL,
                    usuario TEXT NOT NULL,
                    accion TEXT NOT NULL,
                    entidad TEXT NOT NULL,
                    registro_id TEXT NOT NULL DEFAULT '',
                    detalle TEXT NOT NULL DEFAULT ''
                );
                CREATE INDEX IF NOT EXISTS idx_audit_ts ON audit_log(timestamp_utc DESC);

                CREATE TABLE IF NOT EXISTS import_history (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    timestamp_utc TEXT NOT NULL,
                    usuario TEXT NOT NULL,
                    tipo_origen TEXT NOT NULL,
                    origen_detalle TEXT NOT NULL,
                    destino_detalle TEXT NOT NULL,
                    leidos_origen INTEGER NOT NULL DEFAULT 0,
                    importados_nuevos INTEGER NOT NULL DEFAULT 0,
                    omitidos INTEGER NOT NULL DEFAULT 0,
                    estado TEXT NOT NULL DEFAULT 'COMPLETADA',
                    observacion TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE IF NOT EXISTS plantas_config (
                    planta TEXT PRIMARY KEY,
                    nombre_planta TEXT NOT NULL,
                    gerente_planta TEXT NOT NULL,
                    cargo_gerente TEXT NOT NULL,
                    subgerente_mantencion TEXT NOT NULL,
                    cargo_subgerente TEXT NOT NULL,
                    destinatario_para TEXT NOT NULL,
                    destinatario_cc TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE IF NOT EXISTS item (
                    id_item INTEGER PRIMARY KEY,
                    cod_sap TEXT NOT NULL DEFAULT '',
                    cod_proveedor TEXT NOT NULL DEFAULT '',
                    desc_item TEXT NOT NULL DEFAULT '',
                    d_stock_unidad REAL NOT NULL DEFAULT 0,
                    dias_entrega REAL NOT NULL DEFAULT 0,
                    prioridad_item INTEGER NOT NULL DEFAULT 0,
                    actualizado_en_utc TEXT NOT NULL DEFAULT ''
                );
                CREATE INDEX IF NOT EXISTS idx_item_cod_sap ON item(cod_sap);
                CREATE INDEX IF NOT EXISTS idx_item_cod_sap_nc ON item(cod_sap COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_item_cod_prov ON item(cod_proveedor);
                CREATE INDEX IF NOT EXISTS idx_item_cod_prov_nc ON item(cod_proveedor COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_item_desc ON item(desc_item);
                CREATE INDEX IF NOT EXISTS idx_item_desc_nc ON item(desc_item COLLATE NOCASE);

                CREATE TABLE IF NOT EXISTS costos_item (
                    id_item INTEGER NOT NULL REFERENCES item(id_item) ON DELETE CASCADE,
                    id_costo INTEGER NOT NULL,
                    cod_sap TEXT NOT NULL DEFAULT '',
                    fecha TEXT NOT NULL,
                    moneda TEXT NOT NULL DEFAULT 'EURO',
                    costo_item REAL NOT NULL DEFAULT 0,
                    PRIMARY KEY (id_item, id_costo)
                );

                CREATE TABLE IF NOT EXISTS grupos (
                    id_grupo INTEGER PRIMARY KEY,
                    desc_grupo TEXT NOT NULL UNIQUE
                );

                CREATE TABLE IF NOT EXISTS grupos_item (
                    id_grupo INTEGER NOT NULL REFERENCES grupos(id_grupo) ON DELETE CASCADE,
                    id_item INTEGER NOT NULL REFERENCES item(id_item) ON DELETE CASCADE,
                    cod_sap TEXT NOT NULL DEFAULT '',
                    PRIMARY KEY (id_grupo, id_item)
                );

                CREATE TABLE IF NOT EXISTS destino_item (
                    id_destino INTEGER PRIMARY KEY,
                    desc_destino TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS destinos_item (
                    id_item INTEGER NOT NULL REFERENCES item(id_item) ON DELETE CASCADE,
                    id_destino INTEGER NOT NULL REFERENCES destino_item(id_destino) ON DELETE CASCADE,
                    PRIMARY KEY (id_item, id_destino)
                );

                CREATE TABLE IF NOT EXISTS consultas_stock_item (
                    id_consulta INTEGER PRIMARY KEY,
                    fecha_consulta TEXT NOT NULL,
                    hora_consulta TEXT NOT NULL,
                    estado_consulta TEXT NOT NULL DEFAULT 'activa',
                    usuario_sap TEXT NOT NULL DEFAULT '',
                    archivo_origen TEXT NOT NULL DEFAULT '',
                    total_registros INTEGER NOT NULL DEFAULT 0
                );

                CREATE TABLE IF NOT EXISTS items_consulta (
                    id_consulta INTEGER NOT NULL REFERENCES consultas_stock_item(id_consulta) ON DELETE CASCADE,
                    cod_sap TEXT NOT NULL,
                    desc_item TEXT NOT NULL DEFAULT '',
                    stk_min REAL NOT NULL DEFAULT 0,
                    stk_max REAL NOT NULL DEFAULT 0,
                    stk_libre REAL NOT NULL DEFAULT 0,
                    obs_item TEXT NOT NULL DEFAULT '',
                    cant_solicitar REAL NOT NULL DEFAULT 0,
                    PRIMARY KEY (id_consulta, cod_sap)
                );
                CREATE INDEX IF NOT EXISTS idx_items_consulta_cantsol ON items_consulta(id_consulta, cant_solicitar DESC);

                CREATE TABLE IF NOT EXISTS cotizaciones (
                    id_cotizacion INTEGER PRIMARY KEY,
                    fecha_cotizacion TEXT NOT NULL,
                    proveedor TEXT NOT NULL DEFAULT '',
                    direccion TEXT NOT NULL DEFAULT '',
                    contacto TEXT NOT NULL DEFAULT '',
                    correo_contacto TEXT NOT NULL DEFAULT '',
                    fono_fax_contacto TEXT NOT NULL DEFAULT '',
                    observacion TEXT NOT NULL DEFAULT ''
                );

                CREATE TABLE IF NOT EXISTS detalle_cotizacion (
                    id_cotizacion INTEGER NOT NULL REFERENCES cotizaciones(id_cotizacion) ON DELETE CASCADE,
                    id_item INTEGER NOT NULL REFERENCES item(id_item),
                    posicion INTEGER NOT NULL DEFAULT 1,
                    cod_sap TEXT NOT NULL DEFAULT '',
                    cod_proveedor TEXT NOT NULL DEFAULT '',
                    desc_item TEXT NOT NULL DEFAULT '',
                    cantidad REAL NOT NULL DEFAULT 0,
                    nombre_anexo TEXT NOT NULL DEFAULT '',
                    ruta_anexo TEXT NOT NULL DEFAULT '',
                    PRIMARY KEY (id_cotizacion, posicion)
                );

                CREATE TABLE IF NOT EXISTS pedidos (
                    id_pedido TEXT PRIMARY KEY,
                    planta TEXT NOT NULL,
                    fecha_pedido TEXT NOT NULL,
                    estado_pedido TEXT NOT NULL DEFAULT 'estado',
                    tramite_pedido TEXT NOT NULL DEFAULT 'REPUESTO',
                    asunto_pedido TEXT NOT NULL DEFAULT '',
                    moneda_principal TEXT NOT NULL DEFAULT 'EURO',
                    subtotal REAL NOT NULL DEFAULT 0,
                    desc_costo_a1 TEXT NOT NULL DEFAULT '',
                    valor_costo_a1 REAL NOT NULL DEFAULT 0,
                    desc_costo_a2 TEXT NOT NULL DEFAULT '',
                    valor_costo_a2 REAL NOT NULL DEFAULT 0,
                    desc_costo_a3 TEXT NOT NULL DEFAULT '',
                    valor_costo_a3 REAL NOT NULL DEFAULT 0,
                    desc_costo_a4 TEXT NOT NULL DEFAULT '',
                    valor_costo_a4 REAL NOT NULL DEFAULT 0,
                    total REAL NOT NULL DEFAULT 0,
                    dkk_usd_observado REAL NOT NULL DEFAULT 0,
                    usd_euro_observado REAL NOT NULL DEFAULT 0,
                    usd_clp_observado REAL NOT NULL DEFAULT 0,
                    total_pesos REAL NOT NULL DEFAULT 0,
                    id_consulta INTEGER NOT NULL DEFAULT 1,
                    n_pedido_sap TEXT NOT NULL DEFAULT '',
                    creado_por TEXT NOT NULL DEFAULT '',
                    actualizado_en_utc TEXT NOT NULL DEFAULT '',
                    de_remitentes TEXT NOT NULL DEFAULT '',
                    para_destinatario TEXT NOT NULL DEFAULT '',
                    cc_destinatario TEXT NOT NULL DEFAULT ''
                );
                CREATE INDEX IF NOT EXISTS idx_pedidos_planta_fecha ON pedidos(planta, fecha_pedido DESC);
                CREATE INDEX IF NOT EXISTS idx_pedidos_estado_planta_fecha ON pedidos(estado_pedido COLLATE NOCASE, planta COLLATE NOCASE, fecha_pedido DESC, id_pedido DESC);
                CREATE INDEX IF NOT EXISTS idx_pedidos_fecha_id ON pedidos(fecha_pedido DESC, id_pedido DESC);

                CREATE TABLE IF NOT EXISTS detalle_pedido (
                    id_pedido TEXT NOT NULL REFERENCES pedidos(id_pedido) ON DELETE CASCADE,
                    id_item INTEGER NOT NULL REFERENCES item(id_item),
                    posicion INTEGER NOT NULL DEFAULT 1,
                    cod_sap TEXT NOT NULL DEFAULT '',
                    cod_proveedor TEXT NOT NULL DEFAULT '',
                    desc_item TEXT NOT NULL DEFAULT '',
                    destino_item TEXT NOT NULL DEFAULT '',
                    proforma TEXT NOT NULL DEFAULT '',
                    path_proforma TEXT NOT NULL DEFAULT '',
                    cantidad REAL NOT NULL DEFAULT 0,
                    costo_item REAL NOT NULL DEFAULT 0,
                    moneda TEXT NOT NULL DEFAULT 'EURO',
                    estado_recepcion TEXT NOT NULL DEFAULT 'Pendiente',
                    fecha_recepcion TEXT NOT NULL DEFAULT '',
                    PRIMARY KEY (id_pedido, id_item, posicion)
                );
                CREATE INDEX IF NOT EXISTS idx_det_pedido_estado ON detalle_pedido(estado_recepcion COLLATE NOCASE, id_item);
                CREATE INDEX IF NOT EXISTS idx_det_pedido_pos ON detalle_pedido(id_pedido, posicion);
                CREATE INDEX IF NOT EXISTS idx_det_pedido_id_item ON detalle_pedido(id_item, id_pedido);

                CREATE TABLE IF NOT EXISTS item_recibidos (
                    id_pedido TEXT NOT NULL,
                    id_item INTEGER NOT NULL,
                    n_ingreso INTEGER NOT NULL,
                    fecha_ingreso TEXT NOT NULL,
                    cantidad REAL NOT NULL DEFAULT 0,
                    observacion TEXT NOT NULL DEFAULT '',
                    usuario TEXT NOT NULL DEFAULT '',
                    PRIMARY KEY (id_pedido, id_item, n_ingreso)
                );
                CREATE INDEX IF NOT EXISTS idx_rec_pedido_item ON item_recibidos(id_pedido, id_item);
                CREATE INDEX IF NOT EXISTS idx_gi_item_grupo ON grupos_item(id_item, id_grupo);

                CREATE TABLE IF NOT EXISTS pedido_proforma (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    id_pedido TEXT NOT NULL REFERENCES pedidos(id_pedido) ON DELETE CASCADE,
                    proforma TEXT NOT NULL DEFAULT '',
                    path_proforma TEXT NOT NULL DEFAULT ''
                );
                """;

            await using (SqliteCommand cmd = conn.CreateCommand())
            {
                cmd.CommandText = ddl;
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            await SeedDefaultsAsync(conn, ct).ConfigureAwait(false);
            await ApplySchemaMigrationsAsync(conn, ct).ConfigureAwait(false);
            _initialized = true;
        }
        finally
        {
            _initLock.Release();
        }
    }

    private static async Task SeedDefaultsAsync(SqliteConnection conn, CancellationToken ct)
    {
        await using SqliteTransaction tx = conn.BeginTransaction();

        await ExecuteTxAsync(
            conn,
            tx,
            "INSERT OR IGNORE INTO schema_migrations(version, description, applied_utc) VALUES (1, 'Esquema inicial SQLite WAL v3 Solicitud de Importaciones (.NET 11)', @ts);",
            ct,
            ("@ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture))).ConfigureAwait(false);

        await using (SqliteCommand chkProf = conn.CreateCommand())
        {
            chkProf.Transaction = tx;
            chkProf.CommandText = "SELECT COUNT(*) FROM role_profiles";
            long profCount = Convert.ToInt64(await chkProf.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
            if (profCount == 0)
            {
                foreach (PerfilRol prof in DefaultRoleProfiles.GetSeededProfiles())
                {
                    await ExecuteTxAsync(
                        conn,
                        tx,
                        "INSERT INTO role_profiles(id, nombre, descripcion, es_sistema, permisos_json) VALUES(@id, @nom, @desc, @sys, @perm);",
                        ct,
                        ("@id", prof.Id),
                        ("@nom", prof.Nombre),
                        ("@desc", prof.Descripcion),
                        ("@sys", prof.EsSistema ? 1 : 0),
                        ("@perm", JsonSerializer.Serialize(prof.Permisos))).ConfigureAwait(false);
                }
            }
        }

        await ExecuteTxAsync(
            conn,
            tx,
            """
            INSERT OR IGNORE INTO plantas_config(planta, nombre_planta, gerente_planta, cargo_gerente, subgerente_mantencion, cargo_subgerente, destinatario_para, destinatario_cc)
            VALUES
            ('PE', 'Planta Polietileno', 'Roberto Jahr', 'Gerente de Planta Polietileno', 'Arturo Romero', 'Sub-Gerente de Mantención', 'Catalina Nieto', ''),
            ('TE', 'Planta Té', 'Rubén Urrejola', 'Gerente de Planta Té', 'Arturo Romero', 'Sub-Gerente de Mantención', 'Catalina Nieto', '');
            """,
            ct).ConfigureAwait(false);

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    private static async Task ApplySchemaMigrationsAsync(SqliteConnection conn, CancellationToken ct)
    {
        int currentVersion = 0;
        await using (SqliteCommand verCmd = conn.CreateCommand())
        {
            verCmd.CommandText = "SELECT COALESCE(MAX(version), 0) FROM schema_migrations;";
            currentVersion = Convert.ToInt32(await verCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }

        if (currentVersion >= 7)
        {
            return;
        }

        if (currentVersion < 4)
        {
            // 1. Verificar si detalle_cotizacion existente aún tiene PK heredada (id_cotizacion, id_item) y migrarla a (id_cotizacion, posicion)
            string? cotDetSql = null;
            await using (SqliteCommand sqlCmd = conn.CreateCommand())
            {
                sqlCmd.CommandText = "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'detalle_cotizacion';";
                cotDetSql = Convert.ToString(await sqlCmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
            }

            if (!string.IsNullOrEmpty(cotDetSql) && cotDetSql.Contains("PRIMARY KEY (id_cotizacion, id_item)", StringComparison.OrdinalIgnoreCase))
            {
                await ExecuteTxAsync(conn, null, "PRAGMA foreign_keys = OFF;", ct).ConfigureAwait(false);
                try
                {
                    await using SqliteTransaction migTx = conn.BeginTransaction();
                    await ExecuteTxAsync(conn, migTx, """
                        CREATE TABLE detalle_cotizacion_v4 (
                            id_cotizacion INTEGER NOT NULL REFERENCES cotizaciones(id_cotizacion) ON DELETE CASCADE,
                            id_item INTEGER NOT NULL REFERENCES item(id_item),
                            posicion INTEGER NOT NULL DEFAULT 1,
                            cod_sap TEXT NOT NULL DEFAULT '',
                            cod_proveedor TEXT NOT NULL DEFAULT '',
                            desc_item TEXT NOT NULL DEFAULT '',
                            cantidad REAL NOT NULL DEFAULT 0,
                            nombre_anexo TEXT NOT NULL DEFAULT '',
                            ruta_anexo TEXT NOT NULL DEFAULT '',
                            PRIMARY KEY (id_cotizacion, posicion)
                        );
                        INSERT INTO detalle_cotizacion_v4(id_cotizacion, id_item, posicion, cod_sap, cod_proveedor, desc_item, cantidad, nombre_anexo, ruta_anexo)
                        SELECT id_cotizacion, id_item,
                               ROW_NUMBER() OVER (PARTITION BY id_cotizacion ORDER BY posicion ASC, id_item ASC),
                               cod_sap, cod_proveedor, desc_item, cantidad, nombre_anexo, ruta_anexo
                        FROM detalle_cotizacion;
                        DROP TABLE detalle_cotizacion;
                        ALTER TABLE detalle_cotizacion_v4 RENAME TO detalle_cotizacion;
                        """, ct).ConfigureAwait(false);
                    await migTx.CommitAsync(ct).ConfigureAwait(false);
                }
                finally
                {
                    await ExecuteTxAsync(conn, null, "PRAGMA foreign_keys = ON;", ct).ConfigureAwait(false);
                }
            }

            // 2. Índices de rendimiento adicionales + unicidad NOCASE controlada para usuarios
            await ExecuteTxAsync(conn, null, """
                CREATE INDEX IF NOT EXISTS idx_det_pedido_id_item ON detalle_pedido(id_item, id_pedido);
                CREATE INDEX IF NOT EXISTS idx_det_pedido_estado_nc ON detalle_pedido(estado_recepcion COLLATE NOCASE, id_item);
                CREATE INDEX IF NOT EXISTS idx_det_cotizacion_item ON detalle_cotizacion(id_item);
                CREATE INDEX IF NOT EXISTS idx_pedidos_tramite_nc ON pedidos(tramite_pedido COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_pedidos_estado_nc_pl_nc ON pedidos(estado_pedido COLLATE NOCASE, planta COLLATE NOCASE, fecha_pedido DESC, id_pedido DESC);
                """, ct).ConfigureAwait(false);

            await using (SqliteCommand dupUsr = conn.CreateCommand())
            {
                dupUsr.CommandText = "SELECT COUNT(*) FROM (SELECT LOWER(nombre_usuario) AS u FROM usuarios GROUP BY u HAVING COUNT(*) > 1);";
                long dups = Convert.ToInt64(await dupUsr.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
                if (dups == 0)
                {
                    await ExecuteTxAsync(conn, null, "CREATE UNIQUE INDEX IF NOT EXISTS idx_usuarios_nombre_nocase ON usuarios(nombre_usuario COLLATE NOCASE);", ct).ConfigureAwait(false);
                }
                else
                {
                    AppLogger.Warn("Database", "MigrationV4", $"Se detectaron {dups} nombres de usuario con colisión case-insensitive en 'usuarios'; índice único NOCASE omitido para preservar datos.");
                }
            }

            await ExecuteTxAsync(
                conn,
                null,
                "INSERT OR IGNORE INTO schema_migrations(version, description, applied_utc) VALUES (4, 'Índices COLLATE NOCASE, PK detalle_cotizacion por posición e integridad WAL', @ts);",
                ct,
                ("@ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture))).ConfigureAwait(false);
        }

        if (currentVersion < 5)
        {
            // Migración v5: Depuración de permisos obsoletos de Consulta SAP (id 4) y actualización de descripciones de perfiles base
            await using SqliteTransaction v5Tx = conn.BeginTransaction();
            Dictionary<int, string> seededDescById = DefaultRoleProfiles.GetSeededProfiles()
                .ToDictionary(p => p.Id, p => p.Descripcion);

            List<(int Id, string Desc, string PermJson)> existingRoles = [];
            await using (SqliteCommand rCmd = conn.CreateCommand())
            {
                rCmd.Transaction = v5Tx;
                rCmd.CommandText = "SELECT id, descripcion, permisos_json FROM role_profiles;";
                await using SqliteDataReader rdr = await rCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await rdr.ReadAsync(ct).ConfigureAwait(false))
                {
                    existingRoles.Add((rdr.GetInt32(0), rdr.GetString(1), rdr.GetString(2)));
                }
            }

            foreach ((int roleId, string desc, string permJson) in existingRoles)
            {
                List<int>? parsedIds = null;
                try
                {
                    parsedIds = JsonSerializer.Deserialize<List<int>>(permJson);
                }
                catch (JsonException)
                {
                    parsedIds = null;
                }

                string newPermJson = permJson;
                bool permChanged = false;
                if (parsedIds is not null)
                {
                    List<int> validIds = [.. parsedIds.Where(id => Enum.IsDefined((PermisoSistema)id)).Distinct()];
                    if (validIds.Count != parsedIds.Count)
                    {
                        newPermJson = JsonSerializer.Serialize(validIds);
                        permChanged = true;
                    }
                }

                string newDesc = desc;
                bool descChanged = seededDescById.TryGetValue(roleId, out string? cleanSeedDesc)
                    && desc.Contains("SAP", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(desc, cleanSeedDesc, StringComparison.Ordinal);
                if (descChanged && cleanSeedDesc is not null)
                {
                    newDesc = cleanSeedDesc;
                }

                if (permChanged || descChanged)
                {
                    await ExecuteTxAsync(
                        conn,
                        v5Tx,
                        "UPDATE role_profiles SET descripcion = @desc, permisos_json = @perm WHERE id = @id;",
                        ct,
                        ("@desc", newDesc),
                        ("@perm", newPermJson),
                        ("@id", roleId)).ConfigureAwait(false);
                }
            }

            await ExecuteTxAsync(
                conn,
                v5Tx,
                "INSERT OR IGNORE INTO schema_migrations(version, description, applied_utc) VALUES (5, 'Eliminación de módulo Consulta SAP y limpieza RBAC', @ts);",
                ct,
                ("@ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture))).ConfigureAwait(false);
            await v5Tx.CommitAsync(ct).ConfigureAwait(false);
        }

        if (currentVersion < 6)
        {
            // Migración v6: Columnas editables DE / PARA / CC por solicitud de importación
            HashSet<string> pedidosCols = new(StringComparer.OrdinalIgnoreCase);
            await using (SqliteCommand colCmd = conn.CreateCommand())
            {
                colCmd.CommandText = "PRAGMA table_info(pedidos);";
                await using SqliteDataReader colRdr = await colCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await colRdr.ReadAsync(ct).ConfigureAwait(false))
                {
                    pedidosCols.Add(colRdr.GetString(1));
                }
            }

            await using SqliteTransaction v6Tx = conn.BeginTransaction();
            if (!pedidosCols.Contains("de_remitentes"))
            {
                await ExecuteTxAsync(conn, v6Tx, "ALTER TABLE pedidos ADD COLUMN de_remitentes TEXT NOT NULL DEFAULT '';", ct).ConfigureAwait(false);
            }

            if (!pedidosCols.Contains("para_destinatario"))
            {
                await ExecuteTxAsync(conn, v6Tx, "ALTER TABLE pedidos ADD COLUMN para_destinatario TEXT NOT NULL DEFAULT '';", ct).ConfigureAwait(false);
            }

            if (!pedidosCols.Contains("cc_destinatario"))
            {
                await ExecuteTxAsync(conn, v6Tx, "ALTER TABLE pedidos ADD COLUMN cc_destinatario TEXT NOT NULL DEFAULT '';", ct).ConfigureAwait(false);
            }

            await ExecuteTxAsync(
                conn,
                v6Tx,
                "INSERT OR IGNORE INTO schema_migrations(version, description, applied_utc) VALUES (6, 'Remitentes DE / destinatarios PARA y CC por solicitud y sincronización catálogo', @ts);",
                ct,
                ("@ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture))).ConfigureAwait(false);
            await v6Tx.CommitAsync(ct).ConfigureAwait(false);
        }

        if (currentVersion < 7)
        {
            // Migración v7: exige rotar la clave de la cuenta inicial publicada anteriormente.
            await using SqliteTransaction v7Tx = conn.BeginTransaction();
            await ExecuteTxAsync(
                conn,
                v7Tx,
                "UPDATE usuarios SET debe_cambiar_clave = 1 WHERE nombre_usuario = 'barriagada' COLLATE NOCASE;",
                ct).ConfigureAwait(false);
            await ExecuteTxAsync(
                conn,
                v7Tx,
                "INSERT OR IGNORE INTO schema_migrations(version, description, applied_utc) VALUES (7, 'Alta inicial segura y rotación obligatoria de clave heredada', @ts);",
                ct,
                ("@ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture))).ConfigureAwait(false);
            await v7Tx.CommitAsync(ct).ConfigureAwait(false);
        }

        if (currentVersion < 8)
        {
            // Migración v8: índices dedicados para consulta y análisis rápido de proformas
            await using SqliteTransaction v8Tx = conn.BeginTransaction();
            await ExecuteTxAsync(
                conn,
                v8Tx,
                "CREATE INDEX IF NOT EXISTS idx_det_pedido_proforma_nc ON detalle_pedido(proforma COLLATE NOCASE, path_proforma COLLATE NOCASE);",
                ct).ConfigureAwait(false);
            await ExecuteTxAsync(
                conn,
                v8Tx,
                "CREATE INDEX IF NOT EXISTS idx_pedido_proforma_id_nc ON pedido_proforma(id_pedido, proforma COLLATE NOCASE);",
                ct).ConfigureAwait(false);
            await ExecuteTxAsync(
                conn,
                v8Tx,
                "INSERT OR IGNORE INTO schema_migrations(version, description, applied_utc) VALUES (8, 'Índices dedicados para análisis y consulta de proformas', @ts);",
                ct,
                ("@ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture))).ConfigureAwait(false);
            await v8Tx.CommitAsync(ct).ConfigureAwait(false);
        }
    }

    public async Task<string> GetJournalModeAsync(CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA journal_mode;";
        object? res = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return Convert.ToString(res, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    public async Task<string> QuickCheckAsync(CancellationToken ct = default)
    {
        await using SqliteConnection conn = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA quick_check;";
        object? res = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return Convert.ToString(res, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    public async Task BackupDatabaseAsync(string destinationPath, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        string fullDest = Path.GetFullPath(destinationPath);
        if (string.Equals(fullDest, DatabasePath, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("El archivo de respaldo no puede ser el mismo archivo de base de datos activo.");
        }

        string? dir = Path.GetDirectoryName(fullDest);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        Stopwatch sw = Stopwatch.StartNew();
        SqliteConnectionStringBuilder dstBuilder = new()
        {
            DataSource = fullDest,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        };

        await using SqliteConnection src = await OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteConnection dst = new(dstBuilder.ToString());
        await dst.OpenAsync(ct).ConfigureAwait(false);
        src.BackupDatabase(dst);
        SqliteConnection.ClearPool(dst);
        sw.Stop();
        AppLogger.Metric("Database", "BackupDatabase", sw.ElapsedMilliseconds, $"dest={fullDest}");
    }

    private static string EscapeLikePattern(string value)
        => value.Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);

    private static async Task<int> ExecuteTxAsync(
        SqliteConnection conn,
        SqliteTransaction? tx,
        string sql,
        CancellationToken ct,
        params (string Name, object? Value)[] parameters)
    {
        await using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach ((string name, object? value) in parameters)
        {
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static async Task AddAuditTxAsync(
        SqliteConnection conn,
        SqliteTransaction? tx,
        string usuario,
        string accion,
        string entidad,
        string registroId,
        string detalle,
        CancellationToken ct)
    {
        await ExecuteTxAsync(
            conn,
            tx,
            "INSERT INTO audit_log(timestamp_utc, usuario, accion, entidad, registro_id, detalle) VALUES(@ts, @u, @a, @e, @r, @d);",
            ct,
            ("@ts", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)),
            ("@u", usuario),
            ("@a", accion),
            ("@e", entidad),
            ("@r", registroId),
            ("@d", detalle)).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            using SqliteConnection pool = new(_connectionString);
            SqliteConnection.ClearPool(pool);
        }
        catch (Exception ex)
        {
            AppLogger.Warn("Database", "Dispose", $"No se pudo vaciar pool SQLite limpiamente: {ex.Message}");
        }

        _initLock.Dispose();
    }
}
