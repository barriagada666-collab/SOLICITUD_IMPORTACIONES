namespace SolicitudImportaciones.Domain.ValueObjects;

/// <summary>Resultado inmutable del cálculo financiero y conversión multimoneda de un pedido.</summary>
public sealed record PedidoTotalesCalculo(
    decimal SubtotalDetalle,
    decimal TotalAdicionales,
    decimal TotalMonedaOrigen,
    decimal PasoIntermedioDkkLibra,
    decimal PasoIntermedioEuro,
    decimal TotalPesos);
