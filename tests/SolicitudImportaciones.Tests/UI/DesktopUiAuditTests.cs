using System.ComponentModel;
using System.Drawing.Printing;
using System.Reflection;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Forms;
using SolicitudImportaciones.Desktop.Printing;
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
            using (SplashForm splash = new()) AuditButtons(splash, requireButtons: false, requireContextMenus: false);
            using (LoginDialog login = new(ctx.Session, ctx.SettingsStore, ctx.Settings, _ => Task.CompletedTask)) AuditButtons(login);
            using (ConfiguracionDbDialog cfg = new(ctx.SettingsStore, ctx.Settings, ctx.App)) AuditButtons(cfg);
            using (SapConexionDialog sapDlg = new(ctx.SettingsStore, ctx.Settings, ctx.SapConnector)) AuditButtons(sapDlg);
            using (ChangePasswordDialog chg = new(ctx.Session, forced: false)) AuditButtons(chg);
            using (AboutDialog about = new(ctx.SettingsStore, ctx.Settings, "wal")) AuditButtons(about);
            using (ItemEditorDialog ied = new(ctx.App, item)) AuditButtons(ied);
            using (ItemDestinosDialog idest = new(ctx.App, item.IdItem, item.CodSap, item.Descripcion)) AuditButtons(idest);
            using (ItemCostosDialog icost = new(ctx.App, item.IdItem, item.CodSap, item.Descripcion, MonedaCodigo.EURO)) AuditButtons(icost);
            using (ItemPendientesDialog ipend = new(ctx.App, item.IdItem, item.CodSap, item.Descripcion)) AuditButtons(ipend);
            using (RecepcionIngresoDialog irec = new(ctx.App, "PE-9001", "4500001", item.IdItem, item.CodSap, item.Descripcion, 2m)) AuditButtons(irec);
            using (ItemPickerDialog ipick = new(ctx.App)) AuditButtons(ipick);
            using (EntityPreviewDialog previewDlg = new("Ficha de Auditoría", "Subtítulo UI", [("Campo 1", "Valor 1"), ("Campo 2", "Valor 2")])) AuditButtons(previewDlg, requireContextMenus: false);

            // 2. Auditar MainForm y sus 9 módulos reordenados navegando secuencialmente
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, ctx.SapConnector, "wal", _ => Task.CompletedTask);
            main.ShowInTaskbar = false;
            main.Opacity = 0;
            main.Show();
            System.Windows.Forms.Application.DoEvents();

            AuditButtons(main, requireContextMenus: false);
            Assert.Equal(9, main.Modules.Count);

            for (int tab = 0; tab < main.Modules.Count; tab++)
            {
                await main.SelectModuleAsync(tab);
                System.Windows.Forms.Application.DoEvents();
                Assert.Equal(tab, main.ActiveModuleIndex);
                AuditButtons(main.Modules[tab]);
            }

            // 3. Auditar puente de navegación cruzada (prioridad PE/TE en módulo 1, Moderación en 2, Cotizaciones en 4, Recepciones en 5)
            ItemConsultaStock sample = new()
            {
                IdItem = item.IdItem,
                CodSap = item.CodSap,
                CodProveedor = item.CodProveedor,
                Descripcion = item.Descripcion,
                CantidadSolicitar = 3m
            };
            main.SendItemsToQuote([sample]);
            await Task.Delay(60);
            System.Windows.Forms.Application.DoEvents();
            Assert.Equal(4, main.ActiveModuleIndex);

            main.SendItemsToNewOrder([sample], "PROVEEDOR BRIDGE");
            await Task.Delay(60);
            System.Windows.Forms.Application.DoEvents();
            Assert.Equal(1, main.ActiveModuleIndex);

            main.OpenOrderInEditor("PE-9001");
            await Task.Delay(60);
            System.Windows.Forms.Application.DoEvents();
            Assert.Equal(1, main.ActiveModuleIndex);

            main.OpenReceptionForOrder("PE-9001");
            await Task.Delay(60);
            System.Windows.Forms.Application.DoEvents();
            Assert.Equal(5, main.ActiveModuleIndex);

            // 4. Validar generación GDI+ de impresión directa (Pedido PE-9001 e Informe)
            PedidoImportacion? fullOrder = await ctx.App.GetPedidoCompletoAsync("PE-9001");
            Assert.NotNull(fullOrder);
            using (PrintDocument pedDoc = DirectPrintService.CreatePedidoPrintDocument(fullOrder, new PlantaConfiguracion { Planta = PlantaCodigo.PE }))
            {
                PreviewPrintController controller = new();
                pedDoc.PrintController = controller;
                pedDoc.Print();
                PreviewPageInfo[] pages = controller.GetPreviewPageInfo();
                Assert.NotEmpty(pages);
                Assert.NotNull(pages[0].Image);
            }

            using (PrintDocument repDoc = DirectPrintService.CreateInformePrintDocument([fullOrder], "Filtro Test PE"))
            {
                PreviewPrintController controller = new();
                repDoc.PrintController = controller;
                repDoc.Print();
                PreviewPageInfo[] pages = controller.GetPreviewPageInfo();
                Assert.NotEmpty(pages);
                Assert.NotNull(pages[0].Image);
            }

            Cotizacion cotSample = new()
            {
                IdCotizacion = 77,
                Proveedor = "FESTO CHILE",
                Contacto = "Juan Pérez",
                Detalles = [new DetalleCotizacion { Posicion = 1, CodSap = item.CodSap, CodProveedor = item.CodProveedor, Descripcion = item.Descripcion, Cantidad = 4m }]
            };
            using (PrintDocument cotDoc = DirectPrintService.CreateCotizacionPrintDocument(cotSample))
            {
                PreviewPrintController controller = new();
                cotDoc.PrintController = controller;
                cotDoc.Print();
                Assert.NotEmpty(controller.GetPreviewPageInfo());
            }

            DataGridView? anyGrid = CollectGrids(main.Modules[2]).FirstOrDefault();
            Assert.NotNull(anyGrid);
            using (PrintDocument gridDoc = DirectPrintService.CreateGridPrintDocument(anyGrid, "Grilla Auditada", "Prueba GDI+"))
            {
                PreviewPrintController controller = new();
                gridDoc.PrintController = controller;
                gridDoc.Print();
                Assert.NotEmpty(controller.GetPreviewPageInfo());
            }

            using (PrintDocument fichaDoc = DirectPrintService.CreateFichaPrintDocument("Ficha Auditada", "Prueba Ficha", [("N° Pedido", "PE-9001"), ("Proveedor", "PROVEEDOR UI")]))
            {
                PreviewPrintController controller = new();
                fichaDoc.PrintController = controller;
                fichaDoc.Print();
                Assert.NotEmpty(controller.GetPreviewPageInfo());
            }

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
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, ctx.SapConnector, "wal", _ => Task.CompletedTask);
            main.ShowInTaskbar = false;
            main.Opacity = 0;
            main.Show();
            System.Windows.Forms.Application.DoEvents();

            await main.SelectModuleAsync(0);
            // Módulo 7 (Migración Access) y 8 (Seguridad) bloqueados para Visor
            await main.SelectModuleAsync(7);
            Assert.NotEqual(7, main.ActiveModuleIndex);
            await main.SelectModuleAsync(8);
            Assert.NotEqual(8, main.ActiveModuleIndex);

            // En PedidosGestionTab (Módulo 2) escritura/moderación deshabilitados para Visor
            await main.SelectModuleAsync(2);
            Assert.Equal(2, main.ActiveModuleIndex);
            Button? btnModerar = CollectButtons(main.Modules[2]).FirstOrDefault(b => b.Text.Contains("Aplicar Estado", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(btnModerar);
            Assert.False(btnModerar.Enabled);

            // En RecepcionesTab (Módulo 5) los botones de escritura deben estar deshabilitados
            await main.SelectModuleAsync(5);
            Assert.Equal(5, main.ActiveModuleIndex);
            Button? btnGuardarSap = CollectButtons(main.Modules[5]).FirstOrDefault(b => b.Text.Contains("Guardar", StringComparison.OrdinalIgnoreCase));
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
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, ctx.SapConnector, "wal", _ => Task.CompletedTask);
            main.ShowInTaskbar = false;
            main.Opacity = 0;
            main.Show();
            System.Windows.Forms.Application.DoEvents();

            Assert.True(await main.SelectModuleAsync(1));
            Button? btnGuardarPedido = CollectButtons(main.Modules[1]).FirstOrDefault(b => b.Text.Contains("Guardar Solicitud", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(btnGuardarPedido);
            Assert.True(btnGuardarPedido.Enabled);

            Assert.False(await main.SelectModuleAsync(7)); // Sin Migración Access
            Assert.False(await main.SelectModuleAsync(8)); // Sin Seguridad
            main.Close();
        });

        // Validar Bodega / Recepción
        ctx.Session.Logout();
        Assert.True((await ctx.Session.LoginAsync("bodega.ui", "BodegaPass1")).Success);
        await TestAppContext.RunOnStaAsync(async () =>
        {
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, ctx.SapConnector, "wal", _ => Task.CompletedTask);
            main.ShowInTaskbar = false;
            main.Opacity = 0;
            main.Show();
            System.Windows.Forms.Application.DoEvents();

            Assert.True(await main.SelectModuleAsync(5));
            Button? btnIngreso = CollectButtons(main.Modules[5]).FirstOrDefault(b => b.Text.Contains("Registrar Ingreso", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(btnIngreso);
            Assert.True(btnIngreso.Enabled);

            await main.SelectModuleAsync(1);
            Button? btnGuardarPedido = CollectButtons(main.Modules[1]).FirstOrDefault(b => b.Text.Contains("Guardar Solicitud", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(btnGuardarPedido);
            Assert.False(btnGuardarPedido.Enabled);
            main.Close();
        });
    }

    private static void AuditButtons(Control root, bool requireButtons = true, bool requireContextMenus = true)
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

        if (requireContextMenus)
        {
            List<DataGridView> grids = CollectGrids(root);
            foreach (DataGridView g in grids)
            {
                AssertValidContextMenu(g.ContextMenuStrip, $"{root.GetType().Name}/{g.Name}");
            }

            if (grids.Count == 0 && root is Form)
            {
                AssertValidContextMenu(root.ContextMenuStrip, root.GetType().Name);
            }
        }

        if (root is Form form)
        {
            Assert.NotNull(form.Icon);
            AssertNoButtonOverlaps(form);
        }
    }

    private static void AssertValidContextMenu(ContextMenuStrip? menu, string ownerName)
    {
        Assert.True(menu is not null, $"Falta menú contextual en {ownerName}");
        List<string> labels = menu.Items.OfType<ToolStripMenuItem>().Select(i => i.Text ?? string.Empty).ToList();
        Assert.True(labels.Any(l => l.Contains("Visualizar", StringComparison.OrdinalIgnoreCase)), $"Falta opción Visualizar en {ownerName}");
        Assert.True(labels.Any(l => l.Contains("Previsualizar", StringComparison.OrdinalIgnoreCase)), $"Falta opción Previsualizar en {ownerName}");
        Assert.True(labels.Any(l => l.Contains("Imprimir", StringComparison.OrdinalIgnoreCase)), $"Falta opción Imprimir en {ownerName}");
        foreach (ToolStripMenuItem mi in menu.Items.OfType<ToolStripMenuItem>())
        {
            Assert.NotNull(mi.Image);
        }
    }

    private static List<DataGridView> CollectGrids(Control parent)
    {
        List<DataGridView> list = [];
        foreach (Control c in parent.Controls)
        {
            if (c is DataGridView g)
            {
                list.Add(g);
            }

            if (c.HasChildren)
            {
                list.AddRange(CollectGrids(c));
            }
        }

        return list;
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
