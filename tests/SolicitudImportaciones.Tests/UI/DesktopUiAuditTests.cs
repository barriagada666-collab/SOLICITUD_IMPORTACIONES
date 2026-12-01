using System.ComponentModel;
using System.Reflection;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Forms;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Tests.Helpers;
using Xunit;

namespace SolicitudImportaciones.Tests.UI;

public sealed class DesktopUiAuditTests
{
    private static readonly FieldInfo EventClickField =
        typeof(Control).GetFields(BindingFlags.Static | BindingFlags.NonPublic)
            .FirstOrDefault(f => f.Name.Contains("click", StringComparison.OrdinalIgnoreCase) && f.FieldType == typeof(object))
        ?? throw new InvalidOperationException("No se pudo reflejar clave estática del evento Click en Control.");

    private static readonly PropertyInfo EventsProperty =
        typeof(Component).GetProperty("Events", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("No se pudo reflejar Component.Events.");

    [Fact]
    public async Task TodosLosFormulariosYBotonesTienenIconoTextoYEventoClickSinSolapamientos()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        // Sembrar al menos 1 ítem y 1 pedido para poblar controles y grillas
        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "10099988",
            CodProveedor = "UI-TEST-01",
            Descripcion = "REPUESTO AUDITORÍA UI",
            DiasStockUnidad = 1m,
            DiasEntrega = 10m,
            Prioridad = 1
        });
        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-9001",
            Planta = PlantaCodigo.PE,
            FechaPedido = DateOnly.FromDateTime(DateTime.Today),
            AsuntoProveedor = "PROVEEDOR UI",
            TasaClp = 1000m,
            Detalles =
            [
                new DetallePedido
                {
                    IdItem = item.IdItem,
                    Posicion = 1,
                    CodSap = item.CodSap,
                    CodProveedor = item.CodProveedor,
                    Descripcion = item.Descripcion,
                    Cantidad = 2m,
                    CostoUnitario = 15m,
                    Moneda = MonedaCodigo.EURO
                }
            ]
        }, esNuevo: true);

        await TestAppContext.RunOnStaAsync(async () =>
        {
            // 1. Auditar diálogos individuales
            using (SplashForm splash = new()) AuditButtons(splash, requireButtons: false);
            using (LoginDialog login = new(ctx.Session, ctx.SettingsStore, ctx.Settings, _ => Task.CompletedTask)) AuditButtons(login);
            using (ConfiguracionDbDialog cfg = new(ctx.SettingsStore, ctx.Settings, ctx.App)) AuditButtons(cfg);
            using (ChangePasswordDialog chg = new(ctx.Session, forced: false)) AuditButtons(chg);
            using (AboutDialog about = new(ctx.SettingsStore, ctx.Settings, "wal")) AuditButtons(about);
            using (ItemEditorDialog ied = new(ctx.App, item)) AuditButtons(ied);
            using (ItemDestinosDialog idest = new(ctx.App, item.IdItem, item.CodSap, item.Descripcion)) AuditButtons(idest);
            using (ItemCostosDialog icost = new(ctx.App, item.IdItem, item.CodSap, item.Descripcion, MonedaCodigo.EURO)) AuditButtons(icost);
            using (ItemPendientesDialog ipend = new(ctx.App, item.IdItem, item.CodSap, item.Descripcion)) AuditButtons(ipend);
            using (RecepcionIngresoDialog irec = new(ctx.App, "PE-9001", "4500001", item.IdItem, item.CodSap, item.Descripcion, 2m)) AuditButtons(irec);
            using (ItemPickerDialog ipick = new(ctx.App)) AuditButtons(ipick);

            // 2. Auditar MainForm y sus 8 módulos navegando secuencialmente
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask);
            main.ShowInTaskbar = false;
            main.Opacity = 0;
            main.Show();
            System.Windows.Forms.Application.DoEvents();

            AuditButtons(main);

            for (int tab = 0; tab < main.Modules.Count; tab++)
            {
                await main.SelectModuleAsync(tab);
                System.Windows.Forms.Application.DoEvents();
                Assert.Equal(tab, main.ActiveModuleIndex);
                AuditButtons(main.Modules[tab]);
            }

            // 3. Auditar puente de navegación cruzada
            ItemConsultaStock sample = new()
            {
                IdItem = item.IdItem,
                CodSap = item.CodSap,
                CodProveedor = item.CodProveedor,
                Descripcion = item.Descripcion,
                CantidadSolicitar = 3m
            };
            main.SendItemsToQuote([sample]);
            await Task.Delay(50);
            System.Windows.Forms.Application.DoEvents();
            Assert.Equal(2, main.ActiveModuleIndex);

            main.SendItemsToNewOrder([sample], "PROVEEDOR BRIDGE");
            await Task.Delay(50);
            System.Windows.Forms.Application.DoEvents();
            Assert.Equal(3, main.ActiveModuleIndex);

            main.OpenReceptionForOrder("PE-9001");
            await Task.Delay(50);
            System.Windows.Forms.Application.DoEvents();
            Assert.Equal(4, main.ActiveModuleIndex);

            main.Close();
        });
    }

    [Fact]
    public async Task RbacEnMainFormDeshabilitaModulosYBotonesRestringidosParaVisor()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        await ctx.App.SaveUsuarioAsync(new Usuario
        {
            NombreUsuario = "visor.ui",
            NombreCompleto = "Usuario Solo Visor",
            PerfilId = 4, // Consulta / Visor
            Activo = true
        }, "VisorPass1");

        ctx.Session.Logout();
        LoginResult visorLogin = await ctx.Session.LoginAsync("visor.ui", "VisorPass1");
        Assert.True(visorLogin.Success);

        await TestAppContext.RunOnStaAsync(async () =>
        {
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask);
            main.ShowInTaskbar = false;
            main.Opacity = 0;
            main.Show();
            System.Windows.Forms.Application.DoEvents();

            await main.SelectModuleAsync(0);
            // Módulo 6 (Migración Access) y 7 (Seguridad) bloqueados para Visor
            await main.SelectModuleAsync(7);
            Assert.NotEqual(7, main.ActiveModuleIndex);

            // En RecepcionesTab (Módulo 4) los botones de escritura deben estar deshabilitados
            await main.SelectModuleAsync(4);
            Assert.Equal(4, main.ActiveModuleIndex);
            Button? btnGuardarSap = CollectButtons(main.Modules[4]).FirstOrDefault(b => b.Text.Contains("Guardar", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(btnGuardarSap);
            Assert.False(btnGuardarSap.Enabled);

            main.Close();
        });
    }

    [Fact]
    public async Task RbacPlanificadorYBodegaRespetaPermisosEspecificos()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        await ctx.App.SaveUsuarioAsync(new Usuario
        {
            NombreUsuario = "planificador.ui",
            NombreCompleto = "Planificador Compras",
            PerfilId = 2,
            Activo = true
        }, "PlanPass1");
        await ctx.App.SaveUsuarioAsync(new Usuario
        {
            NombreUsuario = "bodega.ui",
            NombreCompleto = "Encargado Bodega",
            PerfilId = 3,
            Activo = true
        }, "BodegaPass1");

        // Validar Planificador Compras
        ctx.Session.Logout();
        Assert.True((await ctx.Session.LoginAsync("planificador.ui", "PlanPass1")).Success);
        await TestAppContext.RunOnStaAsync(async () =>
        {
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask);
            main.ShowInTaskbar = false;
            main.Opacity = 0;
            main.Show();
            System.Windows.Forms.Application.DoEvents();

            Assert.True(await main.SelectModuleAsync(3));
            Button? btnGuardarPedido = CollectButtons(main.Modules[3]).FirstOrDefault(b => b.Text.Contains("Guardar Solicitud", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(btnGuardarPedido);
            Assert.True(btnGuardarPedido.Enabled);

            Assert.False(await main.SelectModuleAsync(6)); // Sin Migración Access
            Assert.False(await main.SelectModuleAsync(7)); // Sin Seguridad
            main.Close();
        });

        // Validar Bodega / Recepción
        ctx.Session.Logout();
        Assert.True((await ctx.Session.LoginAsync("bodega.ui", "BodegaPass1")).Success);
        await TestAppContext.RunOnStaAsync(async () =>
        {
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask);
            main.ShowInTaskbar = false;
            main.Opacity = 0;
            main.Show();
            System.Windows.Forms.Application.DoEvents();

            Assert.True(await main.SelectModuleAsync(4));
            Button? btnIngreso = CollectButtons(main.Modules[4]).FirstOrDefault(b => b.Text.Contains("Registrar Ingreso", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(btnIngreso);
            Assert.True(btnIngreso.Enabled);

            await main.SelectModuleAsync(3);
            Button? btnGuardarPedido = CollectButtons(main.Modules[3]).FirstOrDefault(b => b.Text.Contains("Guardar Solicitud", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(btnGuardarPedido);
            Assert.False(btnGuardarPedido.Enabled);
            main.Close();
        });
    }

    private static void AuditButtons(Control root, bool requireButtons = true)
    {
        List<Button> buttons = CollectButtons(root);
        if (requireButtons)
        {
            Assert.NotEmpty(buttons);
        }

        object? clickKey = EventClickField.GetValue(null);
        foreach (Button btn in buttons)
        {
            Assert.False(string.IsNullOrWhiteSpace(btn.Text), $"Botón sin texto en {root.GetType().Name}");
            Assert.NotNull(btn.Image);
            Assert.True(btn.Width >= 30 && btn.Height >= 22, $"Dimensiones inválidas en botón '{btn.Text.Trim()}'");

            int singleLineTextW = TextRenderer.MeasureText(
                btn.Text.Trim(),
                btn.Font,
                new Size(int.MaxValue, btn.Height),
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            Assert.True(
                btn.Width >= singleLineTextW + btn.Image.Width + 20,
                $"Botón '{btn.Text.Trim()}' demasiado angosto ({btn.Width}px) para texto en una línea ({singleLineTextW}px) en {root.GetType().Name}.");

            EventHandlerList? events = EventsProperty.GetValue(btn) as EventHandlerList;
            Delegate? del = events?[clickKey!];
            Assert.True(del is not null, $"Botón '{btn.Text.Trim()}' en {root.GetType().Name} no tiene evento Click asociado.");
        }

        if (root is Form form)
        {
            Assert.NotNull(form.Icon);
            AssertNoButtonOverlaps(form);
        }
    }

    private static void AssertNoButtonOverlaps(Control container)
    {
        List<Button> directButtons = container.Controls.OfType<Button>().Where(b => b.Visible).ToList();
        for (int i = 0; i < directButtons.Count; i++)
        {
            for (int j = i + 1; j < directButtons.Count; j++)
            {
                Assert.False(
                    directButtons[i].Bounds.IntersectsWith(directButtons[j].Bounds),
                    $"Solapamiento entre botones '{directButtons[i].Text.Trim()}' y '{directButtons[j].Text.Trim()}' en {container.GetType().Name}");
            }
        }

        foreach (Control child in container.Controls)
        {
            if (child.HasChildren)
            {
                AssertNoButtonOverlaps(child);
            }
        }
    }

    private static List<Button> CollectButtons(Control parent)
    {
        List<Button> list = [];
        foreach (Control c in parent.Controls)
        {
            if (c is Button b)
            {
                list.Add(b);
            }
            else if (c.HasChildren)
            {
                list.AddRange(CollectButtons(c));
            }
        }

        return list;
    }
}
