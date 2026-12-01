using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Application.Interfaces;

/// <summary>Configuración persistente de la aplicación desktop y portable.</summary>
public sealed class AppSettings
{
    /// <summary>Ruta del archivo SQLite WAL v3 activo.</summary>
    public string DatabasePath { get; set; } = string.Empty;

    /// <summary>Ruta predeterminada o última usada de BDPañol.mdb para importación/auditoría.</summary>
    public string UltimoMdbPath { get; set; } = @"\\fileserverp\Comunes\Aplicaciones_PE\STOCK PAÑOL\BDPañol.mdb";

    /// <summary>Carpeta predeterminada para archivos de consulta SAP (P020.xls/.xlsx).</summary>
    public string UltimaCarpetaSap { get; set; } = @"\\fileserverp\Comunes\Aplicaciones_PE\STOCK PAÑOL";

    /// <summary>Carpeta predeterminada de exportación de solicitudes y cotizaciones.</summary>
    public string CarpetaExportacion { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    /// <summary>Última planta seleccionada por el usuario.</summary>
    public string UltimaPlanta { get; set; } = "PE";

    /// <summary>Último usuario autenticado (recordar usuario).</summary>
    public string UltimoUsuario { get; set; } = "barriagada";

    /// <summary>Configuración local de conexión SAP (contraseña almacenada solo cifrada localmente con DPAPI).</summary>
    public SapConnectionSettings SapConfig { get; set; } = new();
}

/// <summary>Almacén de configuración local o portable (<c>portable.flag</c>).</summary>
public interface IAppSettingsStore
{
    bool IsPortableMode { get; }
    string SettingsFilePath { get; }
    string DefaultDatabasePath { get; }
    string LogsDirectory { get; }
    AppSettings Load();
    void Save(AppSettings settings);
}

/// <summary>Contrato principal de persistencia sobre SQLite WAL v3.</summary>
public interface IImportacionesRepository : IDisposable
{
    string DatabasePath { get; }
    Task InitializeAsync(CancellationToken ct = default);
    Task<string> GetJournalModeAsync(CancellationToken ct = default);
    Task<string> QuickCheckAsync(CancellationToken ct = default);
    Task BackupDatabaseAsync(string destinationPath, CancellationToken ct = default);

    // Dashboard
    Task<DashboardResumen> GetDashboardResumenAsync(CancellationToken ct = default);

    // Consultas SAP y Maestro de Ítems
    Task<IReadOnlyList<ConsultaStockSap>> GetConsultasStockAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ItemConsultaStock>> GetItemsConsultaAsync(int idConsulta, int? idGrupo = null, bool soloPendientes = false, bool soloCriticos = false, CampoBusquedaItem? campo = null, string? texto = null, CancellationToken ct = default);
    Task<IReadOnlyList<ItemPendienteDetalle>> GetPedidosPendientesPorItemAsync(int idItem, CancellationToken ct = default);
    Task<IReadOnlyList<ItemPendienteDetalle>> GetTodosPendientesParaInformeAsync(int? idGrupo = null, CancellationToken ct = default);
    Task<int> SaveConsultaSapAsync(ConsultaStockSap cabecera, IReadOnlyList<ItemConsultaStock> filas, string usuario, CancellationToken ct = default);

    // Maestro Repuestos, Destinos, Grupos y Costos
    Task<IReadOnlyList<RepuestoItem>> SearchItemsAsync(CampoBusquedaItem campo, string? texto, int maxRows = 500, CancellationToken ct = default);
    Task<RepuestoItem?> GetItemByIdAsync(int idItem, CancellationToken ct = default);
    Task<RepuestoItem> SaveItemAsync(RepuestoItem item, string usuario, CancellationToken ct = default);
    Task<IReadOnlyList<GrupoItem>> GetGruposAsync(CancellationToken ct = default);
    Task<GrupoItem> SaveGrupoAsync(GrupoItem grupo, string usuario, CancellationToken ct = default);
    Task DeleteGrupoAsync(int idGrupo, string usuario, CancellationToken ct = default);
    Task AssignItemsToGrupoAsync(int idGrupo, IEnumerable<int> itemIds, string usuario, CancellationToken ct = default);
    Task<IReadOnlyList<DestinoItem>> GetDestinosCatalogoAsync(CancellationToken ct = default);
    Task<IReadOnlyList<DestinoItem>> GetDestinosPorItemAsync(int idItem, CancellationToken ct = default);
    Task<DestinoItem> SaveDestinoAsync(DestinoItem destino, string usuario, CancellationToken ct = default);
    Task AssignDestinoToItemAsync(int idItem, int idDestino, string usuario, CancellationToken ct = default);
    Task RemoveDestinoFromItemAsync(int idItem, int idDestino, string usuario, CancellationToken ct = default);
    Task<IReadOnlyList<CostoItem>> GetCostosPorItemAsync(int idItem, CancellationToken ct = default);
    Task<CostoItem> AddCostoItemAsync(CostoItem costo, string usuario, CancellationToken ct = default);
    Task DeleteCostoItemAsync(int idItem, int idCosto, string usuario, CancellationToken ct = default);

    // Cotizaciones
    Task<IReadOnlyList<Cotizacion>> GetCotizacionesAsync(CancellationToken ct = default);
    Task<Cotizacion?> GetCotizacionCompletaAsync(int idCotizacion, CancellationToken ct = default);
    Task<int> GetNextCotizacionIdAsync(CancellationToken ct = default);
    Task<Cotizacion> SaveCotizacionAsync(Cotizacion cotizacion, string usuario, CancellationToken ct = default);
    Task DeleteCotizacionAsync(int idCotizacion, string usuario, CancellationToken ct = default);

    // Pedidos de Importación y Moderación CRUD
    Task<IReadOnlyList<PedidoImportacion>> GetPedidosAsync(
        PlantaCodigo? planta = null,
        bool incluirAnulados = true,
        string? filtro = null,
        EstadoPedido? estado = null,
        TipoTramite? tramite = null,
        DateOnly? desde = null,
        DateOnly? hasta = null,
        int? limit = null,
        CancellationToken ct = default);
    Task<PedidoImportacion?> GetPedidoCompletoAsync(string idPedido, CancellationToken ct = default);
    Task<string> GetNextPedidoIdAsync(PlantaCodigo planta, CancellationToken ct = default);
    Task<PedidoImportacion> SavePedidoAsync(PedidoImportacion pedido, bool esNuevo, string usuario, CancellationToken ct = default);
    Task UpdateEstadoPedidoAsync(string idPedido, EstadoPedido nuevoEstado, string motivo, string usuario, CancellationToken ct = default);
    Task AnularPedidoAsync(string idPedido, string usuario, CancellationToken ct = default);
    Task DeletePedidoControladoAsync(string idPedido, string usuario, CancellationToken ct = default);
    Task UpdateNumeroPedidoSapAsync(string idPedido, string numeroPedidoSap, string usuario, CancellationToken ct = default);

    // Recepción en Bodega
    Task<IReadOnlyList<RecepcionItem>> GetRecepcionesItemAsync(string idPedido, int idItem, CancellationToken ct = default);
    Task RegisterRecepcionAsync(RecepcionItem recepcion, CancellationToken ct = default);
    Task DeleteRecepcionAsync(string idPedido, int idItem, int numeroIngreso, string usuario, CancellationToken ct = default);
    Task SetEstadoRecepcionManualAsync(string idPedido, int idItem, EstadoRecepcion estado, DateOnly fecha, string usuario, CancellationToken ct = default);

    // Configuración de Plantas / Firmantes
    Task<IReadOnlyList<PlantaConfiguracion>> GetPlantasConfigAsync(CancellationToken ct = default);
    Task SavePlantaConfigAsync(PlantaConfiguracion config, string usuario, CancellationToken ct = default);

    // Migración masiva desde Access BDPañol.mdb
    Task<MdbMigrationSummary> ApplyMdbBatchAsync(
        IReadOnlyList<RepuestoItem> items,
        IReadOnlyList<GrupoItem> grupos,
        IReadOnlyList<(int IdGrupo, int IdItem, string CodSap)> gruposItem,
        IReadOnlyList<DestinoItem> destinos,
        IReadOnlyList<(int IdItem, int IdDestino)> destinosItem,
        IReadOnlyList<CostoItem> costos,
        IReadOnlyList<ConsultaStockSap> consultas,
        IReadOnlyList<ItemConsultaStock> itemsConsulta,
        IReadOnlyList<Cotizacion> cotizaciones,
        IReadOnlyList<PedidoImportacion> pedidos,
        IReadOnlyList<RecepcionItem> recepciones,
        int anomaliasCorregidas,
        IReadOnlyList<string> advertencias,
        string rutaOrigen,
        string usuario,
        CancellationToken ct = default);
}

/// <summary>Repositorio de autenticación, perfiles RBAC, auditoría e historial de importación.</summary>
public interface IAuthRepository
{
    Task<Usuario?> GetUsuarioByUsernameAsync(string username, CancellationToken ct = default);
    Task<IReadOnlyList<Usuario>> GetUsuariosAsync(CancellationToken ct = default);
    Task<Usuario> SaveUsuarioAsync(Usuario usuario, string? plainPassword, string actor, CancellationToken ct = default);
    Task UpdatePasswordAsync(int userId, string hash, string salt, bool debeCambiarClave, string actor, CancellationToken ct = default);
    Task RegisterLoginSuccessAsync(int userId, CancellationToken ct = default);
    Task RegisterLoginFailureAsync(int userId, int intentos, DateTime? bloqueadoHastaUtc, CancellationToken ct = default);

    Task<IReadOnlyList<PerfilRol>> GetPerfilesAsync(CancellationToken ct = default);
    Task<PerfilRol> SavePerfilAsync(PerfilRol perfil, string actor, CancellationToken ct = default);

    Task AddAuditAsync(string usuario, string accion, string entidad, string registroId, string detalle, CancellationToken ct = default);
    Task<IReadOnlyList<AuditEntry>> GetAuditLogsAsync(DateTime? desdeUtc = null, DateTime? hastaUtc = null, string? filtro = null, int maxRows = 300, CancellationToken ct = default);
    Task<IReadOnlyList<ImportHistoryEntry>> GetImportHistoryAsync(int maxRows = 100, CancellationToken ct = default);
}

/// <summary>Servicio de auditoría y migración desde Microsoft Access (.mdb/.accdb).</summary>
public interface IMdbImportService
{
    Task<MdbAuditReport> AuditMdbAsync(string mdbPath, CancellationToken ct = default);
    Task<MdbMigrationSummary> ImportFromMdbAsync(string mdbPath, string usuario, CancellationToken ct = default);
}

/// <summary>Lector zero-dependencias para archivos SAP P020 (.xls / .xlsx / .csv).</summary>
public interface ISapImportService
{
    Task<SapImportPreview> ParseSapFileAsync(string filePath, CancellationToken ct = default);
}

/// <summary>Servicio de exportación nativa a Excel (.xlsx) y PDF.</summary>
public interface IExportService
{
    string ExportSolicitudImportacionExcel(string filePath, PedidoImportacion pedido, PlantaConfiguracion plantaConfig);
    string ExportSolicitudImportacionPdf(string filePath, PedidoImportacion pedido, PlantaConfiguracion plantaConfig);
    string ExportCotizacionExcel(string filePath, Cotizacion cotizacion);
    string ExportCotizacionPdf(string filePath, Cotizacion cotizacion);
    string ExportPendientesExcel(string filePath, int idConsulta, string grupoNombre, DateOnly fecha, IReadOnlyList<ItemPendienteDetalle> pendientes);
    string ExportPendientesPdf(string filePath, int idConsulta, string grupoNombre, DateOnly fecha, IReadOnlyList<ItemPendienteDetalle> pendientes);
    string ExportRecepcionPedidoExcel(string filePath, PedidoImportacion pedido);
    string ExportAuditoriaExcel(string filePath, IReadOnlyList<AuditEntry> entradas);
    string ExportInformePedidosExcel(string filePath, IReadOnlyList<PedidoImportacion> pedidos, string tituloFiltro);
    string ExportInformePedidosPdf(string filePath, IReadOnlyList<PedidoImportacion> pedidos, string tituloFiltro);
}

/// <summary>Diagnóstico e integración opcional con cliente SAP GUI instalado localmente.</summary>
public interface ISapConnectorService
{
    string? FindSapShortcutExecutable();
    Task<(bool Reachable, long LatencyMs, string DiagnosticMessage)> TestConnectionAsync(SapConnectionSettings config, CancellationToken ct = default);
    bool TryLaunchSapGuiTransaction(SapConnectionSettings config, string? plainPassword, out string message);
    string ProtectSecret(string plainText);
    string UnprotectSecret(string encryptedBase64);
}
