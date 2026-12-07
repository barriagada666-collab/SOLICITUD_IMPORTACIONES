using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;

namespace SolicitudImportaciones.Application.Services;

/// <summary>Servicio de aplicación central que orquesta reglas de negocio, RBAC, importación y exportaciones.</summary>
public sealed class ImportacionesAppService(
    IImportacionesRepository repository,
    IAuthRepository authRepository,
    AuthSessionService session,
    IMdbImportService mdbImporter,
    ISapImportService sapImporter,
    IExportService exporter)
{
    private readonly IImportacionesRepository _repo = repository;
    private readonly IAuthRepository _authRepo = authRepository;
    private readonly AuthSessionService _session = session;
    private readonly IMdbImportService _mdbImporter = mdbImporter;
    private readonly ISapImportService _sapImporter = sapImporter;
    private readonly IExportService _exporter = exporter;

    public Task InitializeDatabaseAsync(CancellationToken ct = default) => _repo.InitializeAsync(ct);

    public Task<string> GetJournalModeAsync(CancellationToken ct = default) => _repo.GetJournalModeAsync(ct);

    public Task<string> QuickCheckAsync(CancellationToken ct = default) => _repo.QuickCheckAsync(ct);

    public Task BackupDatabaseAsync(string destinationPath, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConfigurarSistema);
        DatabaseProbeResult probe = SettingsDiagnosticsService.ValidateSqliteTargetPath(destinationPath);
        if (!probe.Ok)
        {
            throw new ArgumentException(string.Join(" ", probe.Errors));
        }

        return _repo.BackupDatabaseAsync(destinationPath, ct);
    }

    // Dashboard
    public Task<DashboardResumen> GetDashboardResumenAsync(CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.VerDashboard);
        return _repo.GetDashboardResumenAsync(ct);
    }

    // Consultas SAP P020
    public Task<IReadOnlyList<ConsultaStockSap>> GetConsultasStockAsync(CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetConsultasStockAsync(ct);
    }

    public Task<IReadOnlyList<ItemConsultaStock>> GetItemsConsultaAsync(
        int idConsulta,
        int? idGrupo = null,
        bool soloPendientes = false,
        bool soloCriticos = false,
        CampoBusquedaItem? campo = null,
        string? texto = null,
        CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetItemsConsultaAsync(idConsulta, idGrupo, soloPendientes, soloCriticos, campo, texto, ct);
    }

    public Task<IReadOnlyList<ItemPendienteDetalle>> GetPedidosPendientesPorItemAsync(int idItem, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetPedidosPendientesPorItemAsync(idItem, ct);
    }

    public async Task<SapImportPreview> PreviewSapFileAsync(string filePath, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ImportarConsultaSap);
        return await _sapImporter.ParseSapFileAsync(filePath, ct).ConfigureAwait(false);
    }

    public async Task<int> ImportSapFileAsync(string filePath, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ImportarConsultaSap);
        SapImportPreview preview = await _sapImporter.ParseSapFileAsync(filePath, ct).ConfigureAwait(false);
        if (preview.Filas.Count == 0)
        {
            throw new InvalidOperationException("El archivo SAP no contiene filas de repuestos válidas.");
        }

        ConsultaStockSap cabecera = new()
        {
            FechaConsulta = preview.FechaConsulta,
            HoraConsulta = preview.HoraConsulta,
            Estado = "activa",
            UsuarioSap = preview.UsuarioSap,
            ArchivoOrigen = Path.GetFileName(filePath),
            TotalRegistros = preview.Filas.Count
        };

        return await _repo.SaveConsultaSapAsync(cabecera, preview.Filas, _session.CurrentUsername, ct).ConfigureAwait(false);
    }

    // Maestro Repuestos, Grupos, Destinos y Costos
    public Task<IReadOnlyList<RepuestoItem>> SearchItemsAsync(CampoBusquedaItem campo, string? texto, int maxRows = 500, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.SearchItemsAsync(campo, texto, maxRows, ct);
    }

    public Task<RepuestoItem> SaveItemAsync(RepuestoItem item, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.EditarMaestroItems);
        if (string.IsNullOrWhiteSpace(item.Descripcion) && string.IsNullOrWhiteSpace(item.CodSap))
        {
            throw new ArgumentException("Debe especificar al menos el código SAP o la descripción del repuesto.");
        }

        return _repo.SaveItemAsync(item, _session.CurrentUsername, ct);
    }

    public Task<IReadOnlyList<GrupoItem>> GetGruposAsync(CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetGruposAsync(ct);
    }

    public Task<GrupoItem> SaveGrupoAsync(GrupoItem grupo, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.AdministrarCatalogos);
        if (string.IsNullOrWhiteSpace(grupo.Nombre))
        {
            throw new ArgumentException("El nombre del grupo es obligatorio.");
        }

        return _repo.SaveGrupoAsync(grupo, _session.CurrentUsername, ct);
    }

    public Task DeleteGrupoAsync(int idGrupo, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.AdministrarCatalogos);
        return _repo.DeleteGrupoAsync(idGrupo, _session.CurrentUsername, ct);
    }

    public Task AssignItemsToGrupoAsync(int idGrupo, IEnumerable<int> itemIds, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.EditarMaestroItems);
        return _repo.AssignItemsToGrupoAsync(idGrupo, itemIds, _session.CurrentUsername, ct);
    }

    public Task<IReadOnlyList<DestinoItem>> GetDestinosCatalogoAsync(CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetDestinosCatalogoAsync(ct);
    }

    public Task<IReadOnlyList<DestinoItem>> GetDestinosPorItemAsync(int idItem, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetDestinosPorItemAsync(idItem, ct);
    }

    public Task<DestinoItem> SaveDestinoAsync(DestinoItem destino, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.AdministrarCatalogos);
        if (string.IsNullOrWhiteSpace(destino.Nombre))
        {
            throw new ArgumentException("La descripción del destino es obligatoria.");
        }

        return _repo.SaveDestinoAsync(destino, _session.CurrentUsername, ct);
    }

    public Task AssignDestinoToItemAsync(int idItem, int idDestino, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.EditarMaestroItems);
        return _repo.AssignDestinoToItemAsync(idItem, idDestino, _session.CurrentUsername, ct);
    }

    public Task RemoveDestinoFromItemAsync(int idItem, int idDestino, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.EditarMaestroItems);
        return _repo.RemoveDestinoFromItemAsync(idItem, idDestino, _session.CurrentUsername, ct);
    }

    public Task<IReadOnlyList<CostoItem>> GetCostosPorItemAsync(int idItem, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetCostosPorItemAsync(idItem, ct);
    }

    public Task<CostoItem> AddCostoItemAsync(CostoItem costo, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.EditarMaestroItems);
        if (costo.CostoUnitario <= 0m)
        {
            throw new ArgumentException("El costo unitario debe ser mayor a cero.");
        }

        return _repo.AddCostoItemAsync(costo, _session.CurrentUsername, ct);
    }

    public Task DeleteCostoItemAsync(int idItem, int idCosto, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.EditarMaestroItems);
        return _repo.DeleteCostoItemAsync(idItem, idCosto, _session.CurrentUsername, ct);
    }

    // Cotizaciones
    public Task<IReadOnlyList<Cotizacion>> GetCotizacionesAsync(CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetCotizacionesAsync(ct);
    }

    public Task<Cotizacion?> GetCotizacionCompletaAsync(int idCotizacion, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetCotizacionCompletaAsync(idCotizacion, ct);
    }

    public Task<int> GetNextCotizacionIdAsync(CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.GestionarCotizaciones);
        return _repo.GetNextCotizacionIdAsync(ct);
    }

    public Task<Cotizacion> SaveCotizacionAsync(Cotizacion cotizacion, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.GestionarCotizaciones);
        if (cotizacion.Detalles.Count == 0)
        {
            throw new ArgumentException("La cotización debe incluir al menos un repuesto.");
        }

        return _repo.SaveCotizacionAsync(cotizacion, _session.CurrentUsername, ct);
    }

    public Task DeleteCotizacionAsync(int idCotizacion, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.GestionarCotizaciones);
        return _repo.DeleteCotizacionAsync(idCotizacion, _session.CurrentUsername, ct);
    }

    // Pedidos y Moderación CRUD
    public Task<IReadOnlyList<PedidoImportacion>> GetPedidosAsync(PlantaCodigo? planta = null, bool incluirAnulados = true, string? filtro = null, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetPedidosAsync(planta, incluirAnulados, filtro, null, null, null, null, null, ct);
    }

    public Task<IReadOnlyList<PedidoImportacion>> GetPedidosFiltradosAsync(
        PlantaCodigo? planta = null,
        EstadoPedido? estado = null,
        TipoTramite? tramite = null,
        DateOnly? desde = null,
        DateOnly? hasta = null,
        string? filtro = null,
        int? limit = null,
        CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetPedidosAsync(planta, incluirAnulados: true, filtro, estado, tramite, desde, hasta, limit, ct);
    }

    public Task<PedidoImportacion?> GetPedidoCompletoAsync(string idPedido, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetPedidoCompletoAsync(idPedido, ct);
    }

    public Task<string> GetNextPedidoIdAsync(PlantaCodigo planta, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.CrearPedidos);
        return _repo.GetNextPedidoIdAsync(planta, ct);
    }

    public Task<PedidoImportacion> SavePedidoAsync(PedidoImportacion pedido, bool esNuevo, CancellationToken ct = default)
    {
        _session.DemandPermission(esNuevo ? PermisoSistema.CrearPedidos : PermisoSistema.ModificarPedidos);
        if (string.IsNullOrWhiteSpace(pedido.AsuntoProveedor))
        {
            throw new ArgumentException("El campo Proveedor / Asunto es obligatorio.");
        }

        if (pedido.Detalles.Count == 0)
        {
            throw new ArgumentException("Debe agregar al menos un repuesto al detalle del pedido.");
        }

        if (pedido.TasaDkkLibraUsd < 0m || pedido.TasaUsdEuro < 0m || pedido.TasaClp < 0m)
        {
            throw new ArgumentException("Las tasas de conversión no pueden ser negativas.");
        }

        ImportacionCalculator.AplicarCalculo(pedido);
        if (esNuevo)
        {
            pedido.CreadoPor = _session.CurrentUsername;
        }

        return _repo.SavePedidoAsync(pedido, esNuevo, _session.CurrentUsername, ct);
    }

    public Task UpdateEstadoPedidoAsync(string idPedido, EstadoPedido nuevoEstado, string motivo, CancellationToken ct = default)
    {
        _session.DemandPermission(nuevoEstado == EstadoPedido.Anulado ? PermisoSistema.AnularEliminarPedidos : PermisoSistema.ModificarPedidos);
        return _repo.UpdateEstadoPedidoAsync(idPedido, nuevoEstado, motivo, _session.CurrentUsername, ct);
    }

    public async Task<PedidoImportacion> DuplicatePedidoAsync(string sourceIdPedido, PlantaCodigo? targetPlanta = null, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.CrearPedidos);
        PedidoImportacion orig = await _repo.GetPedidoCompletoAsync(sourceIdPedido, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"No existe la solicitud '{sourceIdPedido}'.");

        PlantaCodigo planta = targetPlanta ?? orig.Planta;
        // Se delega asignación atómica de IdPedido a la transacción de SavePedidoAsync
        PedidoImportacion clone = new()
        {
            IdPedido = string.Empty,
            Planta = planta,
            FechaPedido = DateOnly.FromDateTime(DateTime.Today),
            EstadoPedido = EstadoPedido.Activo,
            Tramite = orig.Tramite,
            AsuntoProveedor = orig.AsuntoProveedor,
            MonedaPrincipal = orig.MonedaPrincipal,
            DescCostoA1 = orig.DescCostoA1,
            ValorCostoA1 = orig.ValorCostoA1,
            DescCostoA2 = orig.DescCostoA2,
            ValorCostoA2 = orig.ValorCostoA2,
            DescCostoA3 = orig.DescCostoA3,
            ValorCostoA3 = orig.ValorCostoA3,
            DescCostoA4 = orig.DescCostoA4,
            ValorCostoA4 = orig.ValorCostoA4,
            TasaDkkLibraUsd = orig.TasaDkkLibraUsd,
            TasaUsdEuro = orig.TasaUsdEuro,
            TasaClp = orig.TasaClp,
            IdConsulta = orig.IdConsulta,
            CreadoPor = _session.CurrentUsername,
            Detalles =
            [
                .. orig.Detalles.Select((d, idx) => new DetallePedido
                {
                    IdPedido = string.Empty,
                    IdItem = d.IdItem,
                    Posicion = idx + 1,
                    CodSap = d.CodSap,
                    CodProveedor = d.CodProveedor,
                    Descripcion = d.Descripcion,
                    Destino = d.Destino,
                    Proforma = d.Proforma,
                    PathProforma = d.PathProforma,
                    Cantidad = d.Cantidad,
                    CostoUnitario = d.CostoUnitario,
                    Moneda = d.Moneda,
                    EstadoRecepcion = EstadoRecepcion.Pendiente
                })
            ]
        };

        ImportacionCalculator.AplicarCalculo(clone);
        return await _repo.SavePedidoAsync(clone, esNuevo: true, _session.CurrentUsername, ct).ConfigureAwait(false);
    }

    public Task AnularPedidoAsync(string idPedido, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.AnularEliminarPedidos);
        return _repo.AnularPedidoAsync(idPedido, _session.CurrentUsername, ct);
    }

    public Task DeletePedidoControladoAsync(string idPedido, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.AnularEliminarPedidos);
        return _repo.DeletePedidoControladoAsync(idPedido, _session.CurrentUsername, ct);
    }

    public Task UpdateNumeroPedidoSapAsync(string idPedido, string numeroPedidoSap, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.GestionarRecepciones);
        return _repo.UpdateNumeroPedidoSapAsync(idPedido, numeroPedidoSap, _session.CurrentUsername, ct);
    }

    // Recepción en Bodega
    public Task<IReadOnlyList<RecepcionItem>> GetRecepcionesItemAsync(string idPedido, int idItem, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetRecepcionesItemAsync(idPedido, idItem, ct);
    }

    public Task RegisterRecepcionAsync(RecepcionItem recepcion, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.GestionarRecepciones);
        if (recepcion.Cantidad <= 0m)
        {
            throw new ArgumentException("La cantidad recibida debe ser mayor a cero.");
        }

        recepcion.Usuario = _session.CurrentUsername;
        return _repo.RegisterRecepcionAsync(recepcion, ct);
    }

    public Task DeleteRecepcionAsync(string idPedido, int idItem, int numeroIngreso, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.GestionarRecepciones);
        return _repo.DeleteRecepcionAsync(idPedido, idItem, numeroIngreso, _session.CurrentUsername, ct);
    }

    public Task SetEstadoRecepcionManualAsync(string idPedido, int idItem, EstadoRecepcion estado, DateOnly fecha, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.GestionarRecepciones);
        return _repo.SetEstadoRecepcionManualAsync(idPedido, idItem, estado, fecha, _session.CurrentUsername, ct);
    }

    // Configuración de Plantas / Firmantes
    public Task<IReadOnlyList<PlantaConfiguracion>> GetPlantasConfigAsync(CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _repo.GetPlantasConfigAsync(ct);
    }

    public Task SavePlantaConfigAsync(PlantaConfiguracion config, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.AdministrarCatalogos);
        return _repo.SavePlantaConfigAsync(config, _session.CurrentUsername, ct);
    }

    // Migración Access
    public Task<MdbAuditReport> AuditMdbAsync(string mdbPath, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.MigrarBaseDatos);
        return _mdbImporter.AuditMdbAsync(mdbPath, ct);
    }

    public Task<MdbMigrationSummary> ImportFromMdbAsync(string mdbPath, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.MigrarBaseDatos);
        return _mdbImporter.ImportFromMdbAsync(mdbPath, _session.CurrentUsername, ct);
    }

    // Exportación Excel / PDF
    public async Task<string> ExportPedidoAsync(string idPedido, string filePath, bool asPdf, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        PedidoImportacion pedido = await _repo.GetPedidoCompletoAsync(idPedido, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"No existe la solicitud '{idPedido}'.");
        IReadOnlyList<PlantaConfiguracion> plantas = await _repo.GetPlantasConfigAsync(ct).ConfigureAwait(false);
        PlantaConfiguracion cfg = plantas.FirstOrDefault(p => p.Planta == pedido.Planta) ?? new PlantaConfiguracion { Planta = pedido.Planta };
        string outPath = asPdf
            ? _exporter.ExportSolicitudImportacionPdf(filePath, pedido, cfg)
            : _exporter.ExportSolicitudImportacionExcel(filePath, pedido, cfg);
        await _authRepo.AddAuditAsync(_session.CurrentUsername, asPdf ? "EXPORT_PDF" : "EXPORT_XLSX", "Pedidos", idPedido, outPath, ct).ConfigureAwait(false);
        return outPath;
    }

    public async Task<string> ExportCotizacionAsync(int idCotizacion, string filePath, bool asPdf, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        Cotizacion cot = await _repo.GetCotizacionCompletaAsync(idCotizacion, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"No existe la cotización N° {idCotizacion}.");
        string outPath = asPdf
            ? _exporter.ExportCotizacionPdf(filePath, cot)
            : _exporter.ExportCotizacionExcel(filePath, cot);
        await _authRepo.AddAuditAsync(_session.CurrentUsername, asPdf ? "EXPORT_PDF" : "EXPORT_XLSX", "Cotizaciones", idCotizacion.ToString(System.Globalization.CultureInfo.InvariantCulture), outPath, ct).ConfigureAwait(false);
        return outPath;
    }

    public async Task<string> ExportPendientesAsync(int idConsulta, int? idGrupo, string grupoNombre, string filePath, bool asPdf, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        IReadOnlyList<ItemPendienteDetalle> pendientes = await _repo.GetTodosPendientesParaInformeAsync(idGrupo, ct).ConfigureAwait(false);
        DateOnly hoy = DateOnly.FromDateTime(DateTime.Today);
        string outPath = asPdf
            ? _exporter.ExportPendientesPdf(filePath, idConsulta, grupoNombre, hoy, pendientes)
            : _exporter.ExportPendientesExcel(filePath, idConsulta, grupoNombre, hoy, pendientes);
        await _authRepo.AddAuditAsync(_session.CurrentUsername, asPdf ? "EXPORT_PDF" : "EXPORT_XLSX", "Pendientes", $"C-{idConsulta}", outPath, ct).ConfigureAwait(false);
        return outPath;
    }

    public async Task<string> ExportRecepcionAsync(string idPedido, string filePath, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        PedidoImportacion pedido = await _repo.GetPedidoCompletoAsync(idPedido, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"No existe la solicitud '{idPedido}'.");
        string outPath = _exporter.ExportRecepcionPedidoExcel(filePath, pedido);
        await _authRepo.AddAuditAsync(_session.CurrentUsername, "EXPORT_XLSX", "Recepciones", idPedido, outPath, ct).ConfigureAwait(false);
        return outPath;
    }

    public async Task<string> ExportAuditoriaAsync(string filePath, DateTime? desdeUtc, DateTime? hastaUtc, string? filtro, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.AdministrarSeguridad);
        IReadOnlyList<AuditEntry> rows = await _authRepo.GetAuditLogsAsync(desdeUtc, hastaUtc, filtro, 2000, ct).ConfigureAwait(false);
        string outPath = _exporter.ExportAuditoriaExcel(filePath, rows);
        await _authRepo.AddAuditAsync(_session.CurrentUsername, "EXPORT_XLSX", "Auditoria", $"N={rows.Count}", outPath, ct).ConfigureAwait(false);
        return outPath;
    }

    public async Task<string> ExportInformePedidosAsync(
        PlantaCodigo? planta,
        EstadoPedido? estado,
        TipoTramite? tramite,
        DateOnly? desde,
        DateOnly? hasta,
        string? filtro,
        string tituloFiltro,
        string filePath,
        bool asPdf,
        CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        IReadOnlyList<PedidoImportacion> pedidos = await _repo.GetPedidosAsync(planta, true, filtro, estado, tramite, desde, hasta, null, ct).ConfigureAwait(false);
        string outPath = asPdf
            ? _exporter.ExportInformePedidosPdf(filePath, pedidos, tituloFiltro)
            : _exporter.ExportInformePedidosExcel(filePath, pedidos, tituloFiltro);
        await _authRepo.AddAuditAsync(_session.CurrentUsername, asPdf ? "EXPORT_PDF" : "EXPORT_XLSX", "InformePedidos", $"N={pedidos.Count}", outPath, ct).ConfigureAwait(false);
        return outPath;
    }

    // Seguridad / RBAC
    public Task<IReadOnlyList<Usuario>> GetUsuariosAsync(CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.AdministrarSeguridad);
        return _authRepo.GetUsuariosAsync(ct);
    }

    public Task<Usuario> SaveUsuarioAsync(Usuario usuario, string? plainPassword, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.AdministrarSeguridad);
        if (string.IsNullOrWhiteSpace(usuario.NombreUsuario) || string.IsNullOrWhiteSpace(usuario.NombreCompleto))
        {
            throw new ArgumentException("El usuario y nombre completo son obligatorios.");
        }

        if (usuario.Id == 0 && string.IsNullOrWhiteSpace(plainPassword))
        {
            throw new ArgumentException("Debe asignar una contraseña inicial para el nuevo usuario.");
        }

        if (!string.IsNullOrWhiteSpace(plainPassword))
        {
            (bool valid, string msg) = PasswordSecurity.ValidateComplexity(plainPassword);
            if (!valid)
            {
                throw new ArgumentException(msg);
            }
        }

        return _authRepo.SaveUsuarioAsync(usuario, plainPassword, _session.CurrentUsername, ct);
    }

    public Task<IReadOnlyList<PerfilRol>> GetPerfilesAsync(CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.AdministrarSeguridad);
        return _authRepo.GetPerfilesAsync(ct);
    }

    public Task<PerfilRol> SavePerfilAsync(PerfilRol perfil, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.AdministrarSeguridad);
        if (string.IsNullOrWhiteSpace(perfil.Nombre))
        {
            throw new ArgumentException("El nombre del perfil es obligatorio.");
        }

        return _authRepo.SavePerfilAsync(perfil, _session.CurrentUsername, ct);
    }

    public Task<IReadOnlyList<AuditEntry>> GetAuditLogsAsync(DateTime? desdeUtc = null, DateTime? hastaUtc = null, string? filtro = null, int maxRows = 300, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.AdministrarSeguridad);
        return _authRepo.GetAuditLogsAsync(desdeUtc, hastaUtc, filtro, maxRows, ct);
    }

    public Task<IReadOnlyList<ImportHistoryEntry>> GetImportHistoryAsync(int maxRows = 100, CancellationToken ct = default)
    {
        _session.DemandPermission(PermisoSistema.ConsultarStockSap);
        return _authRepo.GetImportHistoryAsync(maxRows, ct);
    }
}
