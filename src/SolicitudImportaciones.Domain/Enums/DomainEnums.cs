namespace SolicitudImportaciones.Domain.Enums;

/// <summary>Plantas productivas habilitadas para solicitudes de importación.</summary>
public enum PlantaCodigo
{
    /// <summary>Planta Polietileno (PE).</summary>
    PE = 1,

    /// <summary>Planta Té (TE).</summary>
    TE = 2
}

/// <summary>Prioridad o trámite asignado a la solicitud de importación.</summary>
public enum TipoTramite
{
    /// <summary>Reposición normal de pañol.</summary>
    Repuesto = 1,

    /// <summary>Instalación inmediata en máquina.</summary>
    InstalacionInmediata = 2,

    /// <summary>Instalación inmediata urgente.</summary>
    InstalacionInmediataUrgente = 3
}

/// <summary>Estado general de la solicitud de importación.</summary>
public enum EstadoPedido
{
    /// <summary>Pedido emitido y vigente.</summary>
    Activo = 1,

    /// <summary>Pedido con ítems pendientes de ingreso.</summary>
    Pendiente = 2,

    /// <summary>Pedido recibido completamente en bodega.</summary>
    Completado = 3,

    /// <summary>Pedido anulado operativamente (conserva trazabilidad).</summary>
    Anulado = 4
}

/// <summary>Estado de recepción de un ítem dentro de un pedido.</summary>
public enum EstadoRecepcion
{
    /// <summary>Pendiente de recepción en bodega.</summary>
    Pendiente = 1,

    /// <summary>Recepción parcial registrada en bodega.</summary>
    Parcial = 2,

    /// <summary>Recepción completa (100% recibido).</summary>
    Recibido = 3,

    /// <summary>Línea anulada.</summary>
    Anulado = 4
}

/// <summary>Monedas soportadas para costos y solicitudes de importación.</summary>
public enum MonedaCodigo
{
    /// <summary>Euro (EUR).</summary>
    EURO = 1,

    /// <summary>Dólar estadounidense (USD).</summary>
    USD = 2,

    /// <summary>Corona danesa (DKK).</summary>
    DKK = 3,

    /// <summary>Libra esterlina (GBP).</summary>
    LIBRAS = 4,

    /// <summary>Yen japonés (JPY).</summary>
    YEN = 5,

    /// <summary>Peso chileno (CLP).</summary>
    CLP = 6
}

/// <summary>Campo objetivo de búsqueda incremental en consulta de ítems.</summary>
public enum CampoBusquedaItem
{
    /// <summary>Código interno SAP.</summary>
    CodSap = 0,

    /// <summary>Código del proveedor / fabricante.</summary>
    CodProveedor = 1,

    /// <summary>Descripción técnica del repuesto.</summary>
    Descripcion = 2
}

/// <summary>Permisos granulares de control de acceso (RBAC).</summary>
public enum PermisoSistema
{
    /// <summary>Acceso al resumen ejecutivo y KPIs.</summary>
    VerDashboard = 1,

    /// <summary>Consulta de stock crítico SAP y pendientes.</summary>
    ConsultarStockSap = 2,

    /// <summary>Edición de maestro de repuestos, destinos y costos.</summary>
    EditarMaestroItems = 3,

    /// <summary>Importación de archivos de consulta SAP (P020).</summary>
    ImportarConsultaSap = 4,

    /// <summary>Creación, edición y exportación de cotizaciones.</summary>
    GestionarCotizaciones = 5,

    /// <summary>Generación de nuevas solicitudes de importación.</summary>
    CrearPedidos = 6,

    /// <summary>Modificación de solicitudes existentes y proformas.</summary>
    ModificarPedidos = 7,

    /// <summary>Anulación y eliminación controlada de solicitudes.</summary>
    AnularEliminarPedidos = 8,

    /// <summary>Registro de recepciones parciales y totales en bodega.</summary>
    GestionarRecepciones = 9,

    /// <summary>Administración de catálogos, grupos, destinos y firmantes.</summary>
    AdministrarCatalogos = 10,

    /// <summary>Auditoría y migración desde Microsoft Access (BDPañol.mdb).</summary>
    MigrarBaseDatos = 11,

    /// <summary>Administración de usuarios, perfiles y auditoría.</summary>
    AdministrarSeguridad = 12,

    /// <summary>Configuración de ruta de BD SQLite WAL v3 y respaldos.</summary>
    ConfigurarSistema = 13
}
