using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;
using SolicitudImportaciones.Domain.ValueObjects;
using Xunit;

namespace SolicitudImportaciones.Tests.Unit;

public sealed class AuditRegressionDomainTests
{
    [Fact]
    public void CalcularTotalesPreservaDescuentosNegativosYClampeaTotalEnCero()
    {
        List<DetallePedido> lines =
        [
            new DetallePedido { Posicion = 1, CodSap = "1001", Cantidad = 10m, CostoUnitario = 100m, Moneda = MonedaCodigo.USD }
        ];

        // Descuento negativo (-250) debe restar al subtotal (1000 - 250 = 750)
        PedidoTotalesCalculo conDescuento = ImportacionCalculator.CalcularTotales(
            lines,
            50m,
            -250m,
            0m,
            0m,
            0m,
            0m,
            900m);

        Assert.Equal(1000m, conDescuento.SubtotalDetalle);
        Assert.Equal(800m, conDescuento.TotalMonedaOrigen);
        Assert.Equal(720000m, conDescuento.TotalPesos);

        // Descuento mayor que el subtotal no debe producir total negativo
        PedidoTotalesCalculo descuentoExcesivo = ImportacionCalculator.CalcularTotales(
            lines,
            -5000m,
            0m,
            0m,
            0m,
            0m,
            0m,
            900m);

        Assert.Equal(1000m, descuentoExcesivo.SubtotalDetalle);
        Assert.Equal(0m, descuentoExcesivo.TotalMonedaOrigen);
        Assert.Equal(0m, descuentoExcesivo.TotalPesos);
    }

    [Fact]
    public void BuildNextOrderIdCruzaUnMillonYDescartaOutliersDiscontinuos()
    {
        string nextAfter999999 = DomainNormalizer.BuildNextOrderId(
            PlantaCodigo.PE,
            ["PE-999998", "PE-999999", "PE-20260001"]);
        Assert.Equal("PE-1000000", nextAfter999999);

        string nextAfterMillion = DomainNormalizer.BuildNextOrderId(
            PlantaCodigo.TE,
            ["TE-999999", "TE-1000000", "TE-1000001"]);
        Assert.Equal("TE-1000002", nextAfterMillion);
    }

    [Theory]
    [InlineData("0:00:00")]
    [InlineData("1899-12-30")]
    [InlineData("12/30/1899 0:00:00")]
    [InlineData("30-12-1899")]
    [InlineData("30/12/1899")]
    [InlineData("  ")]
    public void CleanLegacySapOrderNormalizaFechasAccessCero(string raw)
    {
        Assert.Equal(string.Empty, DomainNormalizer.CleanLegacySapOrder(raw));
    }

    [Fact]
    public void CleanLegacySapOrderConservaNumeroOrdenValido()
    {
        Assert.Equal("4500192837", DomainNormalizer.CleanLegacySapOrder("  4500192837 "));
    }

    [Fact]
    public void AppThemeSanitizeFileNameYTryParseDecimalInputManejanEntradasEspeciales()
    {
        string sanitized = AppTheme.SanitizeFileName(@"Ej: IMA / LEMO \ ACMA:*?""<>|");
        Assert.DoesNotContain('/', sanitized);
        Assert.DoesNotContain('\\', sanitized);
        Assert.DoesNotContain(':', sanitized);
        Assert.False(string.IsNullOrWhiteSpace(sanitized));

        Assert.True(AppTheme.TryParseDecimalInput("1.250,75", out decimal valOk));
        Assert.Equal(1250.75m, valOk);
        Assert.True(AppTheme.TryParseDecimalInput("  ", out decimal valEmpty));
        Assert.Equal(0m, valEmpty);
        Assert.False(AppTheme.TryParseDecimalInput("abc", out _));
        Assert.False(AppTheme.TryParseDecimalInput("12x", out _));
    }
}
