using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Domain.Entities;

/// <summary>Repuesto o material maestro registrado en pañol.</summary>
public sealed class RepuestoItem
{
    public int IdItem { get; set; }
    public string CodSap { get; set; } = string.Empty;
    public string CodProveedor { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public decimal DiasStockUnidad { get; set; }
    public decimal DiasEntrega { get; set; }
    public int Prioridad { get; set; }
    public string ActualizadoEnUtc { get; set; } = string.Empty;
}

/// <summary>Registro histórico de costo por ítem y moneda.</summary>
public sealed class CostoItem
{
    public int IdItem { get; set; }
    public int IdCosto { get; set; }
    public string CodSap { get; set; } = string.Empty;
    public DateOnly Fecha { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public MonedaCodigo Moneda { get; set; } = MonedaCodigo.EURO;
    public decimal CostoUnitario { get; set; }
}

/// <summary>Grupo lógico de repuestos (p. ej. LEMO, IMA, MAI).</summary>
public sealed class GrupoItem
{
    public int IdGrupo { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public int CantidadItems { get; set; }
}

/// <summary>Máquina, línea o centro de destino del repuesto.</summary>
public sealed class DestinoItem
{
    public int IdDestino { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public int CantidadItems { get; set; }
}

/// <summary>Repuesto transferido entre módulos (Cotizaciones y Solicitudes PE/TE).</summary>
public sealed class ItemTransferenciaPedido
{
    public int IdItem { get; set; }
    public string CodSap { get; set; } = string.Empty;
    public string CodProveedor { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public decimal Cantidad { get; set; }
}

/// <summary>Detalle de pedidos pendientes por ítem.</summary>
public sealed class ItemPendienteDetalle
{
    public string IdPedido { get; set; } = string.Empty;
    public string NumeroPedidoSap { get; set; } = string.Empty;
    public DateOnly FechaPedido { get; set; }
    public int IdItem { get; set; }
    public string CodSap { get; set; } = string.Empty;
    public string CodProveedor { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public decimal CantidadSolicitada { get; set; }
    public decimal CantidadRecibida { get; set; }
    public decimal CantidadPendiente => Math.Max(0m, CantidadSolicitada - CantidadRecibida);
}

/// <summary>Solicitud de cotización a proveedor.</summary>
public sealed class Cotizacion
{
    public int IdCotizacion { get; set; }
    public DateOnly FechaCotizacion { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string Proveedor { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public string Contacto { get; set; } = string.Empty;
    public string CorreoContacto { get; set; } = string.Empty;
    public string FonoFaxContacto { get; set; } = string.Empty;
    public string Observacion { get; set; } = string.Empty;
    public List<DetalleCotizacion> Detalles { get; set; } = [];
}

/// <summary>Ítem incluido en una cotización.</summary>
public sealed class DetalleCotizacion
{
    public int IdCotizacion { get; set; }
    public int IdItem { get; set; }
    public int Posicion { get; set; }
    public string CodSap { get; set; } = string.Empty;
    public string CodProveedor { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public decimal Cantidad { get; set; }
    public string NombreAnexo { get; set; } = string.Empty;
    public string RutaAnexo { get; set; } = string.Empty;
}

/// <summary>Solicitud formal de importación para Planta PE o Planta TE.</summary>
public sealed class PedidoImportacion
{
    public string IdPedido { get; set; } = string.Empty;
    public PlantaCodigo Planta { get; set; } = PlantaCodigo.PE;
    public DateOnly FechaPedido { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public EstadoPedido EstadoPedido { get; set; } = EstadoPedido.Activo;
    public TipoTramite Tramite { get; set; } = TipoTramite.Repuesto;
    public string AsuntoProveedor { get; set; } = string.Empty;
    public MonedaCodigo MonedaPrincipal { get; set; } = MonedaCodigo.EURO;
    public decimal Subtotal { get; set; }
    public string DescCostoA1 { get; set; } = string.Empty;
    public decimal ValorCostoA1 { get; set; }
    public string DescCostoA2 { get; set; } = string.Empty;
    public decimal ValorCostoA2 { get; set; }
    public string DescCostoA3 { get; set; } = string.Empty;
    public decimal ValorCostoA3 { get; set; }
    public string DescCostoA4 { get; set; } = string.Empty;
    public decimal ValorCostoA4 { get; set; }
    public decimal Total { get; set; }
    public decimal TasaDkkLibraUsd { get; set; }
    public decimal TasaUsdEuro { get; set; }
    public decimal TasaClp { get; set; }
    public decimal TotalPesos { get; set; }
    public int IdConsulta { get; set; } = 1;
    public string NumeroPedidoSap { get; set; } = string.Empty;
    public string CreadoPor { get; set; } = string.Empty;
    public string ActualizadoEnUtc { get; set; } = string.Empty;
    public int CantidadLineas { get; set; }
    public int LineasRecibidas { get; set; }
    public string DeRemitentes { get; set; } = string.Empty;
    public string ParaDestinatario { get; set; } = string.Empty;
    public string CcDestinatario { get; set; } = string.Empty;
    public List<DetallePedido> Detalles { get; set; } = [];
    public List<(string Proforma, string PathProforma)> ProformasAdicionales { get; } = [];
}

/// <summary>Línea de detalle perteneciente a una solicitud de importación.</summary>
public sealed class DetallePedido
{
    public string IdPedido { get; set; } = string.Empty;
    public int IdItem { get; set; }
    public int Posicion { get; set; }
    public string CodSap { get; set; } = string.Empty;
    public string CodProveedor { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string Destino { get; set; } = string.Empty;
    public string Proforma { get; set; } = string.Empty;
    public string PathProforma { get; set; } = string.Empty;
    public decimal Cantidad { get; set; }
    public decimal CostoUnitario { get; set; }
    public decimal TotalLinea => Math.Round(Cantidad * CostoUnitario, 3, MidpointRounding.AwayFromZero);
    public MonedaCodigo Moneda { get; set; } = MonedaCodigo.EURO;
    public EstadoRecepcion EstadoRecepcion { get; set; } = EstadoRecepcion.Pendiente;
    public DateOnly? FechaRecepcion { get; set; }
    public decimal CantidadRecibida { get; set; }
    public decimal CantidadPendiente => Math.Max(0m, Cantidad - CantidadRecibida);
}

/// <summary>Registro de recepción física en bodega de un ítem pedido.</summary>
public sealed class RecepcionItem
{
    public string IdPedido { get; set; } = string.Empty;
    public int IdItem { get; set; }
    public int NumeroIngreso { get; set; }
    public DateOnly FechaIngreso { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public decimal Cantidad { get; set; }
    public string Observacion { get; set; } = string.Empty;
    public string Usuario { get; set; } = string.Empty;
}

/// <summary>Parámetros de firmantes y destinatarios por planta para exportación.</summary>
public sealed class PlantaConfiguracion
{
    public PlantaCodigo Planta { get; set; } = PlantaCodigo.PE;
    public string NombrePlanta { get; set; } = string.Empty;
    public string GerentePlanta { get; set; } = string.Empty;
    public string CargoGerente { get; set; } = "Gerente de Planta";
    public string SubGerenteMantencion { get; set; } = "Arturo Romero";
    public string CargoSubGerente { get; set; } = "Sub-Gerente de Mantención";
    public string DestinatarioPara { get; set; } = "Catalina Nieto";
    public string DestinatarioCc { get; set; } = string.Empty;
}

/// <summary>Indicadores principales mostrados en el tablero ejecutivo.</summary>
public sealed class DashboardResumen
{
    public int TotalItemsMaestro { get; set; }
    public int TotalPedidosActivos { get; set; }
    public int PedidosPe { get; set; }
    public int PedidosTe { get; set; }
    public int PedidosAnulados { get; set; }
    public int LineasPendientes { get; set; }
    public int LineasRecibidas { get; set; }
    public int TotalCotizaciones { get; set; }
    public decimal MontoTotalPesosActivos { get; set; }

    // KPIs temporales (mes en curso y año actual por planta)
    public int PedidosMesPe { get; set; }
    public int PedidosMesTe { get; set; }
    public int PedidosMesTotal => PedidosMesPe + PedidosMesTe;
    public decimal MontoMesClp { get; set; }
    public int PedidosAnioPe { get; set; }
    public int PedidosAnioTe { get; set; }
    public int PedidosAnioTotal => PedidosAnioPe + PedidosAnioTe;
    public decimal MontoAnioClp { get; set; }

    // KPIs por proveedor, tipo de trámite, proformas y control SAP/bodega
    public string TopProveedorNombre { get; set; } = string.Empty;
    public int TopProveedorSolicitudes { get; set; }
    public decimal TopProveedorMontoClp { get; set; }
    public string TopProveedoresResumen { get; set; } = string.Empty;
    public int TramiteRepuesto { get; set; }
    public int TramiteInstalacionInmediata { get; set; }
    public int TramiteInstalacionInmediataUrgente { get; set; }
    public int TotalProformasDistintas { get; set; }
    public int ProformasConArchivo { get; set; }
    public int PedidosConProforma { get; set; }
    public int PedidosSinSap { get; set; }

    public List<PedidoImportacion> PedidosRecientes { get; set; } = [];
}

/// <summary>Proyección consolidada de análisis de proformas asociadas a solicitudes PE / TE.</summary>
public sealed class ProformaAnalisisItem
{
    public string Proforma { get; set; } = string.Empty;
    public string IdPedido { get; set; } = string.Empty;
    public PlantaCodigo Planta { get; set; } = PlantaCodigo.PE;
    public DateOnly FechaPedido { get; set; }
    public EstadoPedido EstadoPedido { get; set; } = EstadoPedido.Activo;
    public TipoTramite Tramite { get; set; } = TipoTramite.Repuesto;
    public string AsuntoProveedor { get; set; } = string.Empty;
    public string NumeroPedidoSap { get; set; } = string.Empty;
    public MonedaCodigo MonedaPrincipal { get; set; } = MonedaCodigo.EURO;
    public int LineasAsociadas { get; set; }
    public decimal CantidadTotal { get; set; }
    public decimal MontoProforma { get; set; }
    public decimal MontoClpEstimado { get; set; }
    public string DestinosResumen { get; set; } = string.Empty;
    public string PathProforma { get; set; } = string.Empty;
    public bool TieneArchivoAdjunto => !string.IsNullOrWhiteSpace(PathProforma);
    public string CreadoPor { get; set; } = string.Empty;
    public List<DetallePedido> Lineas { get; set; } = [];
}
