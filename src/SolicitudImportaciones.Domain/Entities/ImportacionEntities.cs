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

/// <summary>Cabecera de una consulta de stock SAP (transacción ZMM_PAP / P020).</summary>
public sealed class ConsultaStockSap
{
    public int IdConsulta { get; set; }
    public DateOnly FechaConsulta { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public TimeOnly HoraConsulta { get; set; } = TimeOnly.FromDateTime(DateTime.Now);
    public string Estado { get; set; } = "activa";
    public string UsuarioSap { get; set; } = string.Empty;
    public string ArchivoOrigen { get; set; } = string.Empty;
    public int TotalRegistros { get; set; }
}

/// <summary>Fila enriquecida de una consulta SAP combinada con maestro ITEM y pendientes.</summary>
public sealed class ItemConsultaStock
{
    public int IdConsulta { get; set; }
    public int IdItem { get; set; }
    public string CodSap { get; set; } = string.Empty;
    public string CodProveedor { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public decimal StockMinimo { get; set; }
    public decimal StockMaximo { get; set; }
    public decimal StockLibre { get; set; }
    public decimal DiasStockUnidad { get; set; }
    public decimal DiasStockCalculado => StockLibre * DiasStockUnidad;
    public decimal DiasEntrega { get; set; }
    public int Prioridad { get; set; }
    public string Observacion { get; set; } = string.Empty;
    public decimal CantidadSolicitar { get; set; }
    public decimal CantidadPendiente { get; set; }
    public bool EsCritico => StockLibre < StockMinimo;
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
    public List<DetallePedido> Detalles { get; set; } = [];
    public List<(string Proforma, string PathProforma)> ProformasAdicionales { get; } = [];
}

/// <summary>Parámetros no secretos de conexión SAP R/3 / ECC (la clave local se cifra vía DPAPI).</summary>
public sealed class SapConnectionSettings
{
    public string Descripcion { get; set; } = "Produccion_PE";
    public string ServidorAplicacion { get; set; } = "192.168.3.87";
    public string NumeroInstancia { get; set; } = "01";
    public string IdSistema { get; set; } = "PRD";
    public string SapRouter { get; set; } = string.Empty;
    public string Mandante { get; set; } = "300";
    public string UsuarioSap { get; set; } = "barriagada";
    public string Idioma { get; set; } = "ES";
    public string TransaccionStock { get; set; } = "ZMM_PAP";
    public string PasswordEncryptedBase64 { get; set; } = string.Empty;

    public int PuertoDispatcher => int.TryParse(NumeroInstancia, out int inst) ? 3200 + Math.Clamp(inst, 0, 99) : 3201;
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
    public decimal TotalLinea => Math.Round(Cantidad * CostoUnitario, 4, MidpointRounding.AwayFromZero);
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
    public int ItemsCriticosUltimaConsulta { get; set; }
    public int TotalCotizaciones { get; set; }
    public decimal MontoTotalPesosActivos { get; set; }
    public int UltimaConsultaId { get; set; }
    public string UltimaConsultaFecha { get; set; } = "Sin consultas";
    public List<PedidoImportacion> PedidosRecientes { get; set; } = [];
}
