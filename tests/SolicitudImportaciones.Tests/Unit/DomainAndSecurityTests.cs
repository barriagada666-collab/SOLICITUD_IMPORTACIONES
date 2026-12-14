using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;
using SolicitudImportaciones.Domain.ValueObjects;
using SolicitudImportaciones.Infrastructure.Configuration;
using SolicitudImportaciones.Tests.Helpers;
using Xunit;

namespace SolicitudImportaciones.Tests.Unit;

public sealed class DomainAndSecurityTests
{
    [Fact]
    public void CalcularTotalesDirectoEuroYExtrasCalculaExacto()
    {
        DetallePedido[] lines =
        [
            new DetallePedido { IdItem = 1, Cantidad = 2m, CostoUnitario = 125.50m, Moneda = MonedaCodigo.EURO },
            new DetallePedido { IdItem = 2, Cantidad = 3m, CostoUnitario = 10.00m, Moneda = MonedaCodigo.EURO }
        ];

        PedidoTotalesCalculo res = ImportacionCalculator.CalcularTotales(lines, 25m, 15m, 0m, 0m, 0m, 0m, 1020m);

        Assert.Equal(281.00m, res.SubtotalDetalle);
        Assert.Equal(40.00m, res.TotalAdicionales);
        Assert.Equal(321.00m, res.TotalMonedaOrigen);
        Assert.Equal(327420.00m, res.TotalPesos);
    }

    [Fact]
    public void CalcularTotalesTe111445UsaTresDecimalesEnTodosLosMontosYClp()
    {
        DetallePedido[] lines =
        [
            new DetallePedido { IdItem = 1, Posicion = 1, Cantidad = 1m, CostoUnitario = 3757.78m, Moneda = MonedaCodigo.EURO },
            new DetallePedido { IdItem = 2, Posicion = 2, Cantidad = 2m, CostoUnitario = 2226.15m, Moneda = MonedaCodigo.EURO },
            new DetallePedido { IdItem = 3, Posicion = 3, Cantidad = 6m, CostoUnitario = 1211.53m, Moneda = MonedaCodigo.EURO },
            new DetallePedido { IdItem = 4, Posicion = 4, Cantidad = 2m, CostoUnitario = 924.41m, Moneda = MonedaCodigo.EURO }
        ];

        PedidoTotalesCalculo calc = ImportacionCalculator.CalcularTotales(lines, 950m, 0m, 0m, 0m, 0m, 0m, 1109.48m);

        Assert.Equal(17328.080m, calc.SubtotalDetalle);
        Assert.Equal(950.000m, calc.TotalAdicionales);
        Assert.Equal(18278.080m, calc.TotalMonedaOrigen);
        Assert.Equal(20279164.198m, calc.TotalPesos);

        DetallePedido roundedLine = new() { IdItem = 5, Cantidad = 1m, CostoUnitario = 1.2345m };
        Assert.Equal(1.235m, roundedLine.TotalLinea);
    }

    [Fact]
    public void CalcularTotalesCadenaDkkYCadenaLibrasRespetaReglasLegacy()
    {
        DetallePedido[] linesDkk = [new DetallePedido { IdItem = 1, Cantidad = 1m, CostoUnitario = 700m, Moneda = MonedaCodigo.DKK }];
        PedidoTotalesCalculo dkk = ImportacionCalculator.CalcularTotales(linesDkk, 0m, 0m, 0m, 0m, 7m, 0m, 950m);
        Assert.Equal(100m, dkk.PasoIntermedioDkkLibra);
        Assert.Equal(95000m, dkk.TotalPesos);

        DetallePedido[] linesGbp = [new DetallePedido { IdItem = 1, Cantidad = 1m, CostoUnitario = 100m, Moneda = MonedaCodigo.LIBRAS }];
        PedidoTotalesCalculo gbp = ImportacionCalculator.CalcularTotales(linesGbp, 0m, 0m, 0m, 0m, 1.3m, 0.9m, 1000m);
        Assert.Equal(130m, gbp.PasoIntermedioDkkLibra);
        Assert.Equal(117m, gbp.PasoIntermedioEuro);
        Assert.Equal(117000m, gbp.TotalPesos);
    }

    [Fact]
    public void CalcularTotalesAdmiteDescuentosDeLineaYRechazaDobleNegativo()
    {
        // Descuentos reales migrados (Cantidad = -1 o CostoUnitario < 0 de forma excluyente)
        DetallePedido[] conDescuentos =
        [
            new DetallePedido { IdItem = 1, Cantidad = 2m, CostoUnitario = 1500m },
            new DetallePedido { IdItem = 2, Cantidad = -1m, CostoUnitario = 875m },
            new DetallePedido { IdItem = 3, Cantidad = 2m, CostoUnitario = -100m }
        ];
        PedidoTotalesCalculo res = ImportacionCalculator.CalcularTotales(conDescuentos, 0m, 0m, 0m, 0m, 0m, 0m, 900m);
        Assert.Equal(1925.000m, res.SubtotalDetalle);
        Assert.Equal(1925.000m, res.TotalMonedaOrigen);
        Assert.Equal(1732500.000m, res.TotalPesos);

        DetallePedido[] dobleNegativo = [new DetallePedido { IdItem = 1, Cantidad = -1m, CostoUnitario = -10m }];
        Assert.Throws<ArgumentException>(() => ImportacionCalculator.CalcularTotales(dobleNegativo, 0, 0, 0, 0, 0, 0, 900m));
    }

    [Fact]
    public void CalcularEstadoRecepcionCubraTodosLosCasos()
    {
        Assert.Equal(EstadoRecepcion.Anulado, ImportacionCalculator.CalcularEstadoRecepcion(10m, 5m, EstadoPedido.Anulado));
        Assert.Equal(EstadoRecepcion.Pendiente, ImportacionCalculator.CalcularEstadoRecepcion(10m, 0m, EstadoPedido.Activo));
        Assert.Equal(EstadoRecepcion.Parcial, ImportacionCalculator.CalcularEstadoRecepcion(10m, 4m, EstadoPedido.Activo));
        Assert.Equal(EstadoRecepcion.Recibido, ImportacionCalculator.CalcularEstadoRecepcion(10m, 10m, EstadoPedido.Activo));
    }

    [Fact]
    public void BuildNextOrderIdEvitaBugLexicograficoYOutliers()
    {
        string nextAfter999 = DomainNormalizer.BuildNextOrderId(PlantaCodigo.PE, ["PE-998", "PE-999", "PE-100"]);
        Assert.Equal("PE-1000", nextAfter999);

        // Outlier de 7 cifras histórico "PE-1111397" no debe disparar la serie operativa normal (111444 -> 111445)
        string nextWithOutlier = DomainNormalizer.BuildNextOrderId(PlantaCodigo.PE, ["PE-111443", "PE-111444", "PE-1111397"]);
        Assert.Equal("PE-111445", nextWithOutlier);
    }

    [Fact]
    public void NormalizeLegacyOrderRatesCorrigeSwapHistorico2013A2019()
    {
        var fixedRates = DomainNormalizer.NormalizeLegacyOrderRates(
            total: 1000m,
            rawDkkUsd: 0m,
            rawUsdEuro: 720m,
            rawUsdClp: 720000m,
            rawTotalPesos: 1m);

        Assert.True(fixedRates.SwappedLegacy);
        Assert.Equal(720m, fixedRates.TasaClp);
        Assert.Equal(720000m, fixedRates.TotalPesos);
    }

    [Fact]
    public void NormalizadorLimpiaSapHoraCeroFechasYDecimalesMixtos()
    {
        Assert.Equal(string.Empty, DomainNormalizer.CleanLegacySapOrder("0:00:00"));
        Assert.Equal("4500123456", DomainNormalizer.CleanLegacySapOrder(" 4500123456 "));
        Assert.Equal(new DateOnly(2024, 11, 15), DomainNormalizer.ParseLegacyDate("15-11-2024"));
        Assert.Equal(new DateOnly(2024, 11, 15), DomainNormalizer.ParseLegacyDate("2024-11-15"));
        Assert.Equal(1234.56m, DomainNormalizer.ParseFlexibleDecimal("1.234,56"));
        Assert.Equal(1234.56m, DomainNormalizer.ParseFlexibleDecimal("1,234.56"));
        Assert.Equal(TipoTramite.InstalacionInmediataUrgente, DomainNormalizer.ParseTramite("INSTALACION INMEDIATA URGENTE"));
        Assert.Equal(MonedaCodigo.LIBRAS, DomainNormalizer.ParseMoneda("GBP"));
    }

    [Fact]
    public void PasswordSecurityHashYComplejidadFuncionan()
    {
        Assert.False(PasswordSecurity.ValidateComplexity("abc12").Valid);
        Assert.False(PasswordSecurity.ValidateComplexity("SoloLetras").Valid);
        Assert.False(PasswordSecurity.ValidateComplexity("A1" + new string('x', 255)).Valid);
        Assert.Throws<ArgumentException>(() => PasswordSecurity.HashPassword("A1" + new string('x', 255)));
        Assert.True(PasswordSecurity.ValidateComplexity("Cambiaso2026").Valid);

        (string hash, string salt) = PasswordSecurity.HashPassword("Cambiaso2026");
        Assert.True(PasswordSecurity.VerifyPassword("Cambiaso2026", hash, salt));
        Assert.False(PasswordSecurity.VerifyPassword("OtroPass1", hash, salt));
        Assert.False(PasswordSecurity.VerifyPassword("Cambiaso2026", Convert.ToBase64String([1]), salt));
        Assert.False(PasswordSecurity.VerifyPassword("Cambiaso2026", hash, Convert.ToBase64String([1])));
        Assert.False(PasswordSecurity.VerifyPassword("A1" + new string('x', 255), hash, salt));
    }

    [Fact]
    public async Task AuthSessionLockoutYPermisosRbacSeCumplen()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync(loginAdmin: false);

        // 5 intentos fallidos bloquean temporalmente 30s
        for (int i = 0; i < 4; i++)
        {
            LoginResult fail = await ctx.Session.LoginAsync("barriagada", "ClaveErronea1");
            Assert.False(fail.Success);
            Assert.Contains("incorrectos", fail.Message, StringComparison.OrdinalIgnoreCase);
        }

        LoginResult fifth = await ctx.Session.LoginAsync("barriagada", "ClaveErronea1");
        Assert.False(fifth.Success);
        Assert.Contains("bloquead", fifth.Message, StringComparison.OrdinalIgnoreCase);

        // Usuario Visor no puede crear pedidos
        await ctx.Session.LoginAsync("barriagada", "TestOnly_123!"); // Aún bloqueado -> falla por bloqueo
        Assert.False(ctx.Session.HasPermission(PermisoSistema.AdministrarSeguridad));

        // Creamos visor usando repositorio directo para probar RBAC
        await ctx.Repository.SaveUsuarioAsync(new Usuario
        {
            NombreUsuario = "visor.test",
            NombreCompleto = "Visor Pruebas",
            PerfilId = 4, // Consulta / Visor
            Activo = true,
            DebeCambiarClave = false
        }, "Visor1234", "setup");

        LoginResult visorLogin = await ctx.Session.LoginAsync("visor.test", "Visor1234");
        Assert.True(visorLogin.Success);
        Assert.True(ctx.Session.HasPermission(PermisoSistema.VerDashboard));
        Assert.True(ctx.Session.HasPermission(PermisoSistema.ConsultarInformacion));
        Assert.False(ctx.Session.HasPermission(PermisoSistema.CrearPedidos));
        Assert.Throws<UnauthorizedAccessException>(() => ctx.Session.DemandPermission(PermisoSistema.CrearPedidos));
    }

    [Fact]
    public void SettingsDiagnosticsValidaRutasSqliteYModoPortable()
    {
        Assert.False(SettingsDiagnosticsService.ValidateSqliteTargetPath("").Ok);
        Assert.False(SettingsDiagnosticsService.ValidateSqliteTargetPath(@"C:\temp\archivo.mdb").Ok);

        string tempDir = Path.Combine(Path.GetTempPath(), "SolImpPortableTest", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string dataDir = Path.Combine(tempDir, "data");
            Directory.CreateDirectory(dataDir);
            string flag = Path.Combine(dataDir, "portable.flag");
            File.WriteAllText(flag, "PORTABLE=1");
            string settingsFile = Path.Combine(dataDir, "settings.json");

            AppSettingsStore store = new(settingsFile);
            Assert.True(store.IsPortableMode);
            Assert.Equal(Path.Combine(dataDir, "Logs"), store.LogsDirectory);
            store.Save(new AppSettings { DatabasePath = Path.Combine(dataDir, "panol.db") });
            Assert.True(File.Exists(settingsFile));

            string installedDir = Path.Combine(tempDir, "installed");
            Directory.CreateDirectory(installedDir);
            AppSettingsStore installedStore = new(null, installedDir);
            Assert.False(installedStore.IsPortableMode);
            Assert.Equal(Path.Combine(installedDir, "Logs"), installedStore.LogsDirectory);

            DatabaseProbeResult okProbe = SettingsDiagnosticsService.ValidateSqliteTargetPath(Path.Combine(dataDir, "panol.db"));
            Assert.True(okProbe.Ok);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
