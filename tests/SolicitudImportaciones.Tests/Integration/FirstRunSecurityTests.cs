using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Tests.Helpers;
using Xunit;

namespace SolicitudImportaciones.Tests.Integration;

public sealed class FirstRunSecurityTests
{
    [Fact]
    public async Task NuevaBaseNoCreaCredencialesPredeterminadasYAltaInicialEsAtomica()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync(loginAdmin: false, createAdmin: false);

        Assert.Empty(await ctx.Repository.GetUsuariosAsync());
        await Assert.ThrowsAsync<ArgumentException>(() =>
            ctx.Repository.CreateInitialAdminAsync("admin", "Administrador de pruebas", "debil"));
        Assert.Empty(await ctx.Repository.GetUsuariosAsync());

        await ctx.Repository.CreateInitialAdminAsync("admin-pruebas", "Administrador de pruebas", "SoloPruebas_123!");
        Assert.Single(await ctx.Repository.GetUsuariosAsync());

        LoginResult login = await ctx.Session.LoginAsync("admin-pruebas", "SoloPruebas_123!");
        Assert.True(login.Success, login.Message);
        Assert.True(ctx.Session.HasPermission(SolicitudImportaciones.Domain.Enums.PermisoSistema.AdministrarSeguridad));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ctx.Repository.CreateInitialAdminAsync("otro-admin", "Segundo administrador", "SoloPruebas_123!"));
        Assert.Single(await ctx.Repository.GetUsuariosAsync());
    }
}
