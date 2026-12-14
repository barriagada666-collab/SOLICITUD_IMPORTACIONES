using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.ValueObjects;

namespace SolicitudImportaciones.Domain.Services;

/// <summary>Motor puro de cálculo financiero, totales y conversiones multimoneda para solicitudes.</summary>
public static class ImportacionCalculator
{
    /// <summary>Calcula los subtotales, costos adicionales y total en CLP de una solicitud.</summary>
    public static PedidoTotalesCalculo CalcularTotales(
        IEnumerable<DetallePedido> detalles,
        decimal valorA1,
        decimal valorA2,
        decimal valorA3,
        decimal valorA4,
        decimal tasaDkkLibraUsd,
        decimal tasaUsdEuro,
        decimal tasaClp)
    {
        decimal subtotal = 0m;
        foreach (DetallePedido det in detalles)
        {
            if (det.Cantidad < 0m && det.CostoUnitario < 0m)
            {
                throw new ArgumentException("Una línea de detalle no puede tener cantidad y costo unitario negativos al mismo tiempo.");
            }

            subtotal += Math.Round(det.Cantidad * det.CostoUnitario, 3, MidpointRounding.AwayFromZero);
        }

        subtotal = Math.Round(subtotal, 3, MidpointRounding.AwayFromZero);
        decimal adicionales = Math.Round(
            valorA1 + valorA2 + valorA3 + valorA4,
            3,
            MidpointRounding.AwayFromZero);

        decimal totalOrigen = Math.Max(0m, Math.Round(subtotal + adicionales, 3, MidpointRounding.AwayFromZero));

        decimal pasoDkkLibra = 0m;
        decimal pasoEuro = 0m;
        decimal totalPesos;

        if (tasaDkkLibraUsd > 0m && tasaUsdEuro > 0m && tasaClp > 0m)
        {
            // Cadena LIBRAS -> USD -> EURO -> CLP
            pasoDkkLibra = Math.Round(totalOrigen * tasaDkkLibraUsd, 3, MidpointRounding.AwayFromZero);
            pasoEuro = Math.Round(pasoDkkLibra * tasaUsdEuro, 3, MidpointRounding.AwayFromZero);
            totalPesos = Math.Round(pasoEuro * tasaClp, 3, MidpointRounding.AwayFromZero);
        }
        else if (tasaDkkLibraUsd > 0m && tasaUsdEuro == 0m && tasaClp > 0m)
        {
            // Cadena DKK / DKK_USD -> USD -> CLP
            pasoDkkLibra = Math.Round(totalOrigen / tasaDkkLibraUsd, 3, MidpointRounding.AwayFromZero);
            totalPesos = Math.Round(pasoDkkLibra * tasaClp, 3, MidpointRounding.AwayFromZero);
        }
        else if (tasaDkkLibraUsd == 0m && tasaUsdEuro == 0m && tasaClp > 0m)
        {
            // Conversión directa USD o EURO -> CLP
            totalPesos = Math.Round(totalOrigen * tasaClp, 3, MidpointRounding.AwayFromZero);
        }
        else if (tasaDkkLibraUsd == 0m && tasaUsdEuro > 0m && tasaClp > 0m)
        {
            // Conversión USD -> EURO -> CLP
            pasoEuro = Math.Round(totalOrigen * tasaUsdEuro, 3, MidpointRounding.AwayFromZero);
            totalPesos = Math.Round(pasoEuro * tasaClp, 3, MidpointRounding.AwayFromZero);
        }
        else
        {
            totalPesos = Math.Round(totalOrigen, 3, MidpointRounding.AwayFromZero);
        }

        return new PedidoTotalesCalculo(
            subtotal,
            adicionales,
            totalOrigen,
            pasoDkkLibra,
            pasoEuro,
            totalPesos);
    }

    /// <summary>Recalcula y aplica los campos agregados directamente sobre una entidad <see cref="PedidoImportacion"/>.</summary>
    public static void AplicarCalculo(PedidoImportacion pedido)
    {
        PedidoTotalesCalculo calc = CalcularTotales(
            pedido.Detalles,
            pedido.ValorCostoA1,
            pedido.ValorCostoA2,
            pedido.ValorCostoA3,
            pedido.ValorCostoA4,
            pedido.TasaDkkLibraUsd,
            pedido.TasaUsdEuro,
            pedido.TasaClp);

        pedido.Subtotal = calc.SubtotalDetalle;
        pedido.Total = calc.TotalMonedaOrigen;
        pedido.TotalPesos = calc.TotalPesos;
        if (pedido.Detalles.Count > 0)
        {
            pedido.MonedaPrincipal = pedido.Detalles[0].Moneda;
        }
    }

    /// <summary>Determina el estado de recepción resultante dado lo solicitado y recibido.</summary>
    public static EstadoRecepcion CalcularEstadoRecepcion(decimal solicitado, decimal recibido, EstadoPedido estadoPedido)
    {
        if (estadoPedido == EstadoPedido.Anulado)
        {
            return EstadoRecepcion.Anulado;
        }

        if (recibido <= 0m)
        {
            return EstadoRecepcion.Pendiente;
        }

        if (recibido >= solicitado && solicitado > 0m)
        {
            return EstadoRecepcion.Recibido;
        }

        return EstadoRecepcion.Parcial;
    }
}
