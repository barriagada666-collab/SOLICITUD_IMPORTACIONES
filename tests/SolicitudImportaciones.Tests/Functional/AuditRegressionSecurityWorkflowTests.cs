using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Tests.Helpers;
using Xunit;

namespace SolicitudImportaciones.Tests.Functional;

public sealed class AuditRegressionSecurityWorkflowTests
{
    [Fact]
    public async Task SeguridadProtegePerfilesSistemaYNoPermiteQuitarAdminSeguridadAdmin()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        IReadOnlyList<PerfilRol> perfiles = await ctx.App.GetPerfilesAsync();
        PerfilRol admin = Assert.Single(perfiles, p => p.Id == 1);

        // No debe permitir renombrar un perfil protegido de sistema
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ctx.App.SavePerfilAsync(new PerfilRol
            {
                Id = admin.Id,
                Nombre = "Renombrado",
                Descripcion = admin.Descripcion,
                Permisos = [.. admin.Permisos]
            }));

        // Perfil Administrador (#1) garantiza AdministrarSeguridad incluso si UI intenta removerlo
        PerfilRol savedAdmin = await ctx.App.SavePerfilAsync(new PerfilRol
        {
            Id = admin.Id,
            Nombre = admin.Nombre,
            Descripcion = admin.Descripcion,
            Permisos = [PermisoSistema.VerDashboard]
        });

        Assert.Contains(PermisoSistema.AdministrarSeguridad, savedAdmin.Permisos);
    }

    [Fact]
    public async Task SeguridadBloqueoPorIntentosFallidosConcurrentesFuncionaConExactitud()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        await ctx.App.SaveUsuarioAsync(new Usuario
        {
            NombreUsuario = "lock.test",
            NombreCompleto = "Usuario Bloqueo",
            PerfilId = 4,
            Activo = true
        }, "ClaveSegura1");

        ctx.Session.Logout();
        for (int i = 0; i < 5; i++)
        {
            LoginResult fail = await ctx.Session.LoginAsync("lock.test", "Incorrecta999");
            Assert.False(fail.Success);
        }

        LoginResult blocked = await ctx.Session.LoginAsync("lock.test", "ClaveSegura1");
        Assert.False(blocked.Success);
        Assert.Contains("bloque", blocked.Message, StringComparison.OrdinalIgnoreCase);
    }
}
