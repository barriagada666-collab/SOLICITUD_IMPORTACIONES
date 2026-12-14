using System.ComponentModel;
using System.Drawing.Printing;
using System.Reflection;
using System.Windows.Forms;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Controls;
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
            using (FirstAdminSetupDialog firstAdmin = new(ctx.Repository)) AuditButtons(firstAdmin);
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
            using (DetallePedidoDialog detDlg = new(ctx.App, ctx.Session, new DetallePedido { IdItem = item.IdItem, Posicion = 1, CodSap = item.CodSap, CodProveedor = item.CodProveedor, Descripcion = item.Descripcion, Cantidad = 1m, CostoUnitario = 10m }, 1)) AuditButtons(detDlg);
            using (RemitentesDestinatariosDialog remDlg = new(ctx.App, ctx.Session, PlantaCodigo.PE, "Firmante 1", "Para 1", "CC 1")) AuditButtons(remDlg);
            using (EntityPreviewDialog previewDlg = new("Ficha de Auditoría", "Subtítulo UI", [("Campo 1", "Valor 1"), ("Campo 2", "Valor 2")])) AuditButtons(previewDlg, requireContextMenus: false);

            // 2. Auditar MainForm y sus 8 módulos reordenados navegando secuencialmente
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask);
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

            // 3. Auditar puente de navegación cruzada (prioridad PE/TE en 1, Moderación en 2, Análisis Proformas en 3, Cotizaciones en 4, Recepciones en 5)
            ItemTransferenciaPedido sample = new()
            {
                IdItem = item.IdItem,
                CodSap = item.CodSap,
                CodProveedor = item.CodProveedor,
                Descripcion = item.Descripcion,
                Cantidad = 3m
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
                PreviewPageInfo[] pages = RenderPrintPreviewPages(pedDoc);
                Assert.NotEmpty(pages);
                Assert.NotNull(pages[0].Image);
            }

            using (PrintDocument repDoc = DirectPrintService.CreateInformePrintDocument([fullOrder], "Filtro Test PE"))
            {
                PreviewPageInfo[] pages = RenderPrintPreviewPages(repDoc);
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
                Assert.NotEmpty(RenderPrintPreviewPages(cotDoc));
            }

            DataGridView? anyGrid = CollectGrids(main.Modules[2]).FirstOrDefault();
            Assert.NotNull(anyGrid);
            using (PrintDocument gridDoc = DirectPrintService.CreateGridPrintDocument(anyGrid, "Grilla Auditada", "Prueba GDI+"))
            {
                Assert.NotEmpty(RenderPrintPreviewPages(gridDoc));
            }

            using (PrintDocument profDoc = DirectPrintService.CreateInformeProformasPrintDocument(
                [
                    new ProformaAnalisisItem
                    {
                        Proforma = "PF-UI-01",
                        IdPedido = "PE-9001",
                        Planta = PlantaCodigo.PE,
                        FechaPedido = DateOnly.FromDateTime(DateTime.Today),
                        EstadoPedido = EstadoPedido.Activo,
                        AsuntoProveedor = "PROVEEDOR UI",
                        LineasAsociadas = 1,
                        MonedaPrincipal = MonedaCodigo.EURO,
                        MontoProforma = 30m,
                        MontoClpEstimado = 30000m
                    }
                ],
                "Planta: Todas"))
            {
                Assert.NotEmpty(RenderPrintPreviewPages(profDoc));
            }

            using (PrintDocument fichaDoc = DirectPrintService.CreateFichaPrintDocument("Ficha Auditada", "Prueba Ficha", [("N° Pedido", "PE-9001"), ("Proveedor", "PROVEEDOR UI")]))
            {
                Assert.NotEmpty(RenderPrintPreviewPages(fichaDoc));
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
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask);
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
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask);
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
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask);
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
        Assert.True(labels.Any(l => l.Contains("Previsualizar Ficha", StringComparison.OrdinalIgnoreCase)), $"Falta opción Previsualizar Ficha en {ownerName}");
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

    [Fact]
    public async Task DialogosLayoutNoSolapanControlesHeterogeneosYUsanAutoScaleDpi()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "10099989",
            CodProveedor = "UI-LAYOUT-01",
            Descripcion = "REPUESTO LAYOUT DPI",
            Prioridad = 1
        });

        await TestAppContext.RunOnStaAsync(() =>
        {
            Form[] dialogs =
            [
                new SplashForm(),
                new LoginDialog(ctx.Session, ctx.SettingsStore, ctx.Settings, _ => Task.CompletedTask),
                new ConfiguracionDbDialog(ctx.SettingsStore, ctx.Settings, ctx.App),
                new ChangePasswordDialog(ctx.Session, forced: false),
                new AboutDialog(ctx.SettingsStore, ctx.Settings, "wal"),
                new ItemEditorDialog(ctx.App, item),
                new ItemDestinosDialog(ctx.App, item.IdItem, item.CodSap, item.Descripcion, ctx.Session),
                new ItemCostosDialog(ctx.App, item.IdItem, item.CodSap, item.Descripcion, MonedaCodigo.EURO, ctx.Session),
                new ItemPendientesDialog(ctx.App, item.IdItem, item.CodSap, item.Descripcion),
                new RecepcionIngresoDialog(ctx.App, "PE-9001", "4500001", item.IdItem, item.CodSap, item.Descripcion, 2m, ctx.Session),
                new ItemPickerDialog(ctx.App, ctx.Session),
                new DetallePedidoDialog(ctx.App, ctx.Session, new DetallePedido { IdItem = item.IdItem, Posicion = 1, CodSap = item.CodSap, CodProveedor = item.CodProveedor, Descripcion = item.Descripcion, Cantidad = 1m, CostoUnitario = 10m }, 1),
                new RemitentesDestinatariosDialog(ctx.App, ctx.Session, PlantaCodigo.PE, "Firmante 1", "Para 1", "CC 1"),
                new EntityPreviewDialog("Ficha Layout", "Subtítulo Layout", [("Campo", "Valor")]),
                new CorporatePrintPreviewDialog(DirectPrintService.CreateFichaPrintDocument("Ficha Print Layout", "Sub", [("Campo", "Valor")]), "Vista Previa Audit")
            ];

            foreach (Form dlg in dialogs)
            {
                using (dlg)
                {
                    Assert.Equal(AutoScaleMode.Dpi, dlg.AutoScaleMode);
                    dlg.CreateControl();
                    dlg.PerformLayout();
                    AssertNoSiblingControlOverlapsAndFitsClient(dlg, dlg.GetType().Name);
                }
            }

            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task PedidosTabPermiteEditarTodasLasColumnasYMuestraTotalesTresDecimales()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem { CodSap = "10099977", CodProveedor = "UI-CRUD-01", Descripcion = "REPUESTO CRUD 3 DEC" });
        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-9002",
            Planta = PlantaCodigo.PE,
            FechaPedido = DateOnly.FromDateTime(DateTime.Today),
            AsuntoProveedor = "PROVEEDOR CRUD",
            TasaClp = 1000m,
            Detalles =
            [
                new DetallePedido { IdItem = item.IdItem, Posicion = 1, CodSap = item.CodSap, CodProveedor = item.CodProveedor, Descripcion = item.Descripcion, Cantidad = 1.25m, CostoUnitario = 10.125m, Moneda = MonedaCodigo.EURO }
            ]
        }, esNuevo: true);

        await TestAppContext.RunOnStaAsync(async () =>
        {
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask);
            main.ShowInTaskbar = false;
            main.Opacity = 0;
            main.Show();
            System.Windows.Forms.Application.DoEvents();

            main.OpenOrderInEditor("PE-9002");
            await Task.Delay(80);
            System.Windows.Forms.Application.DoEvents();

            DataGridView grid = CollectGrids(main.Modules[1]).First();
            string[] editableCols = ["Posicion", "CodSap", "CodProveedor", "Destino", "Proforma", "Descripcion", "Cantidad", "CostoUnitario", "Moneda"];
            foreach (string editableCol in editableCols)
            {
                DataGridViewColumn? col = grid.Columns.Cast<DataGridViewColumn>().FirstOrDefault(c => c.DataPropertyName == editableCol);
                Assert.NotNull(col);
                Assert.False(col.ReadOnly, $"La columna {editableCol} debe permitir edición inline.");
            }

            DataGridViewColumn? totalCol = grid.Columns.Cast<DataGridViewColumn>().FirstOrDefault(c => c.DataPropertyName == "TotalLinea");
            Assert.NotNull(totalCol);
            Assert.Equal("N3", totalCol.DefaultCellStyle.Format);

            Assert.Contains(CollectTyped<Label>(main.Modules[1]), l => l.Text.Contains(",000", StringComparison.Ordinal));

            main.Close();
        });
    }

    [Fact]
    public async Task DirectPrintServiceBeginPrintReiniciaCursoresTrasVistaPrevia()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "10088111",
            CodProveedor = "PRT-01",
            Descripcion = "REPUESTO IMPRESION GDI"
        });
        PedidoImportacion saved = await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-PRT-1",
            Planta = PlantaCodigo.PE,
            FechaPedido = new DateOnly(2026, 6, 1),
            AsuntoProveedor = "PROVEEDOR IMPRESION",
            TasaClp = 1000m,
            Detalles =
            [
                new DetallePedido { IdItem = item.IdItem, Posicion = 1, CodSap = item.CodSap, Descripcion = item.Descripcion, Cantidad = 2m, CostoUnitario = 15m, Moneda = MonedaCodigo.EURO }
            ]
        }, esNuevo: true);

        await TestAppContext.RunOnStaAsync(() =>
        {
            static int PrintTwiceAndCountSecondRun(PrintDocument doc)
            {
                int p1 = RenderPrintPreviewPages(doc).Length;
                Assert.True(p1 >= 1);

                int p2 = RenderPrintPreviewPages(doc).Length;
                Assert.Equal(p1, p2);
                return p2;
            }

            using (PrintDocument dPed = DirectPrintService.CreatePedidoPrintDocument(saved, new PlantaConfiguracion { Planta = PlantaCodigo.PE }))
                Assert.True(PrintTwiceAndCountSecondRun(dPed) >= 1);

            using (PrintDocument dInf = DirectPrintService.CreateInformePrintDocument([saved], "Test Re-print"))
                Assert.True(PrintTwiceAndCountSecondRun(dInf) >= 1);

            Cotizacion cot = new()
            {
                IdCotizacion = 12,
                Proveedor = "PROV PRINT",
                Detalles = [new DetalleCotizacion { Posicion = 1, CodSap = item.CodSap, Descripcion = item.Descripcion, Cantidad = 1m }]
            };
            using (PrintDocument dCot = DirectPrintService.CreateCotizacionPrintDocument(cot))
                Assert.True(PrintTwiceAndCountSecondRun(dCot) >= 1);

            using (PrintDocument dFicha = DirectPrintService.CreateFichaPrintDocument("Ficha Print", "Sub", [("Pedido", "PE-PRT-1"), ("Total", "$ 30.000")]))
                Assert.True(PrintTwiceAndCountSecondRun(dFicha) >= 1);

            using DoubleBufferedDataGridView grid = new();
            grid.Columns.Add("C1", "Código");
            grid.Rows.Add("10088111");
            using (PrintDocument dGrid = DirectPrintService.CreateGridPrintDocument(grid, "Grilla Re-print"))
                Assert.True(PrintTwiceAndCountSecondRun(dGrid) >= 1);

            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task PedidosYCatalogosTabsVisorTieneCamposSoloLecturaYContextMenusBloqueados()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        await ctx.App.SaveUsuarioAsync(new Usuario
        {
            NombreUsuario = "visor.ro",
            NombreCompleto = "Visor ReadOnly",
            PerfilId = 4,
            Activo = true
        }, "VisorPass1");

        ctx.Session.Logout();
        Assert.True((await ctx.Session.LoginAsync("visor.ro", "VisorPass1")).Success);

        await TestAppContext.RunOnStaAsync(async () =>
        {
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask);
            main.ShowInTaskbar = false;
            main.Opacity = 0;
            main.Show();
            System.Windows.Forms.Application.DoEvents();

            // Módulo 1 (Solicitudes PE/TE): todos los TextBox editables en modo ReadOnly para Visor
            await main.SelectModuleAsync(1);
            TextBox? provTxt = CollectTextBoxes(main.Modules[1]).FirstOrDefault(t => t.PlaceholderText.Contains("IMA", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(provTxt);
            Assert.True(provTxt.ReadOnly);

            // Módulo 4 (Cotizaciones): proveedor en ReadOnly para Visor
            await main.SelectModuleAsync(4);
            TextBox? cotProv = CollectTextBoxes(main.Modules[4]).FirstOrDefault(t => t.PlaceholderText.Contains("Nombre Proveedor", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(cotProv);
            Assert.True(cotProv.ReadOnly);

            // Módulo 6 (Catálogos): botones de edición de maestro deshabilitados para Visor
            await main.SelectModuleAsync(6);
            Button? btnNuevoItem = CollectButtons(main.Modules[6]).FirstOrDefault(b => b.Text.Trim() == "Nuevo Repuesto");
            Assert.NotNull(btnNuevoItem);
            Assert.False(btnNuevoItem.Enabled);

            main.Close();
        });
    }

    [Fact]
    public async Task DetallePedidoSeEditaDesdeMenuContextualYGuardaTodosLosCampos()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        RepuestoItem firstItem = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "10099001",
            CodProveedor = "UI-EDIT-01",
            Descripcion = "REPUESTO EDITABLE 1",
            DiasStockUnidad = 1m,
            DiasEntrega = 10m,
            Prioridad = 1
        });
        RepuestoItem secondItem = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "10099002",
            CodProveedor = "UI-EDIT-02",
            Descripcion = "REPUESTO EDITABLE 2",
            DiasStockUnidad = 1m,
            DiasEntrega = 10m,
            Prioridad = 1
        });
        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "PE-EDIT-1",
            Planta = PlantaCodigo.PE,
            FechaPedido = DateOnly.FromDateTime(DateTime.Today),
            AsuntoProveedor = "PROVEEDOR UI",
            TasaClp = 1000m,
            Detalles =
            [
                new DetallePedido { IdItem = firstItem.IdItem, Posicion = 1, CodSap = firstItem.CodSap, CodProveedor = firstItem.CodProveedor, Descripcion = firstItem.Descripcion, Cantidad = 2m, CostoUnitario = 15m, Moneda = MonedaCodigo.EURO },
                new DetallePedido { IdItem = secondItem.IdItem, Posicion = 2, CodSap = secondItem.CodSap, CodProveedor = secondItem.CodProveedor, Descripcion = secondItem.Descripcion, Cantidad = 1m, CostoUnitario = 10m, Moneda = MonedaCodigo.EURO }
            ]
        }, esNuevo: true);

        await TestAppContext.RunOnStaAsync(async () =>
        {
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask)
            {
                ShowInTaskbar = false,
                Opacity = 0
            };
            main.Show();
            System.Windows.Forms.Application.DoEvents();
            Assert.True(await main.SelectModuleAsync(1));

            PedidosTab tab = Assert.IsType<PedidosTab>(main.Modules[1]);
            await tab.OpenExistingOrderAsync("PE-EDIT-1");
            DataGridView grid = Assert.Single(CollectGrids(tab));
            Assert.NotNull(grid.ContextMenuStrip);
            grid.CurrentCell = grid.Rows[0].Cells[0];

            ToolStripMenuItem editItem = Assert.Single(
                grid.ContextMenuStrip.Items.OfType<ToolStripMenuItem>(),
                item => item.Text == "Editar Línea Completa...");
            grid.ContextMenuStrip.Show(grid, new Point(8, 8));
            System.Windows.Forms.Application.DoEvents();
            Assert.True(editItem.Enabled);

            Exception? dialogError = null;
            using System.Windows.Forms.Timer dialogAutomation = new() { Interval = 30 };
            dialogAutomation.Tick += (_, _) =>
            {
                DetallePedidoDialog? dialog = System.Windows.Forms.Application.OpenForms
                    .OfType<DetallePedidoDialog>()
                    .FirstOrDefault();
                if (dialog is null) return;

                dialogAutomation.Stop();
                try
                {
                    GetField<NumericUpDown>(dialog, "_nudPosicion").Value = 2;
                    GetField<TextBox>(dialog, "_txtCodSap").Text = "10099009";
                    GetField<TextBox>(dialog, "_txtCodProv").Text = "UI-EDIT-09";
                    GetField<TextBox>(dialog, "_txtDescripcion").Text = "REPUESTO EDITADO EN PRUEBA";
                    GetField<ComboBox>(dialog, "_cbDestino").Text = "DESTINO PRUEBA";
                    GetField<TextBox>(dialog, "_txtProforma").Text = "PROFORMA-TEST-9";
                    GetField<TextBox>(dialog, "_txtCantidad").Text = "3,5";
                    GetField<TextBox>(dialog, "_txtValor").Text = "20,125";
                    GetField<ComboBox>(dialog, "_cbMoneda").SelectedItem = MonedaCodigo.USD;
                    Assert.Single(CollectTyped<Button>(dialog), button => button.Text.Trim() == "Aplicar Cambios").PerformClick();
                }
                catch (Exception ex)
                {
                    dialogError = ex;
                    dialog.Close();
                }
            };
            dialogAutomation.Start();
            editItem.PerformClick();
            Assert.Null(dialogError);

            DetallePedido edited = Assert.IsType<DetallePedido>(grid.Rows[1].DataBoundItem);
            Assert.Equal(2, edited.Posicion);
            Assert.Equal("10099002", Assert.IsType<DetallePedido>(grid.Rows[0].DataBoundItem).CodSap);
            Assert.Equal("10099009", edited.CodSap);
            Assert.Equal("UI-EDIT-09", edited.CodProveedor);
            Assert.Equal("REPUESTO EDITADO EN PRUEBA", edited.Descripcion);
            Assert.Equal("DESTINO PRUEBA", edited.Destino);
            Assert.Equal("PROFORMA-TEST-9", edited.Proforma);
            Assert.Equal(3.5m, edited.Cantidad);
            Assert.Equal(20.125m, edited.CostoUnitario);
            Assert.Equal(MonedaCodigo.USD, edited.Moneda);

            PedidoImportacion persisted = Assert.IsType<PedidoImportacion>(await ctx.App.GetPedidoCompletoAsync("PE-EDIT-1"));
            persisted.Detalles = grid.Rows.Cast<DataGridViewRow>()
                .Select(row => Assert.IsType<DetallePedido>(row.DataBoundItem))
                .ToList();
            await ctx.App.SavePedidoAsync(persisted, esNuevo: false);
            PedidoImportacion saved = Assert.IsType<PedidoImportacion>(await ctx.App.GetPedidoCompletoAsync("PE-EDIT-1"));
            DetallePedido savedLine = Assert.Single(saved.Detalles, line => line.CodSap == "10099009");
            Assert.Equal(2, savedLine.Posicion);
            Assert.Equal("UI-EDIT-09", savedLine.CodProveedor);
            Assert.Equal("REPUESTO EDITADO EN PRUEBA", savedLine.Descripcion);
            Assert.Equal("DESTINO PRUEBA", savedLine.Destino);
            Assert.Equal("PROFORMA-TEST-9", savedLine.Proforma);
            Assert.Equal(3.5m, savedLine.Cantidad);
            Assert.Equal(20.125m, savedLine.CostoUnitario);
            Assert.Equal(MonedaCodigo.USD, savedLine.Moneda);

            bool doubleClickEditorOpened = false;
            Exception? doubleClickError = null;
            using System.Windows.Forms.Timer doubleClickAutomation = new() { Interval = 30 };
            doubleClickAutomation.Tick += (_, _) =>
            {
                DetallePedidoDialog? dialog = System.Windows.Forms.Application.OpenForms
                    .OfType<DetallePedidoDialog>()
                    .FirstOrDefault();
                if (dialog is null) return;

                doubleClickAutomation.Stop();
                doubleClickEditorOpened = true;
                try
                {
                    Assert.Single(CollectTyped<Button>(dialog), button => button.Text.Trim() == "Cancelar").PerformClick();
                }
                catch (Exception ex)
                {
                    doubleClickError = ex;
                    dialog.Close();
                }
            };
            doubleClickAutomation.Start();
            MethodInfo onCellDoubleClick = typeof(DataGridView).GetMethod("OnCellDoubleClick", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("No se encontró el evento de doble clic de DataGridView.");
            onCellDoubleClick.Invoke(grid, [new DataGridViewCellEventArgs(0, 0)]);
            Assert.True(doubleClickEditorOpened);
            Assert.Null(doubleClickError);

            main.Close();
        });
    }

    [Fact]
    public async Task InformesYModeracionFiltroFechasPorDefectoYLimpiarEsPrimerDiaMesHastaHoy()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        await TestAppContext.RunOnStaAsync(async () =>
        {
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask);
            main.ShowInTaskbar = false;
            main.Opacity = 0;
            main.Show();
            System.Windows.Forms.Application.DoEvents();

            Assert.True(await main.SelectModuleAsync(2));
            UserControl mod = main.Modules[2];

            CheckBox chkFechas = CollectTyped<CheckBox>(mod).First(c => c.Text.Contains("Fechas", StringComparison.OrdinalIgnoreCase));
            List<DateTimePicker> pickers = CollectTyped<DateTimePicker>(mod).OrderBy(p => p.Left).ToList();
            Assert.Equal(2, pickers.Count);
            DateTimePicker dtpDesde = pickers[0];
            DateTimePicker dtpHasta = pickers[1];

            DateTime hoy = DateTime.Today;
            DateTime primerDiaMes = new(hoy.Year, hoy.Month, 1);

            Assert.True(chkFechas.Checked);
            Assert.True(dtpDesde.Enabled);
            Assert.True(dtpHasta.Enabled);
            Assert.Equal(primerDiaMes, dtpDesde.Value.Date);
            Assert.Equal(hoy, dtpHasta.Value.Date);

            // Cambiar manualmente y pulsar Limpiar -> debe restablecer checked + [1° del mes .. hoy]
            chkFechas.Checked = false;
            dtpDesde.Value = hoy.AddMonths(-6);
            dtpHasta.Value = hoy.AddDays(-1);
            System.Windows.Forms.Application.DoEvents();

            Button btnLimpiar = CollectButtons(mod).First(b => b.Text.Trim().Equals("Limpiar", StringComparison.OrdinalIgnoreCase));
            btnLimpiar.PerformClick();
            await Task.Delay(120);
            System.Windows.Forms.Application.DoEvents();

            Assert.True(chkFechas.Checked);
            Assert.True(dtpDesde.Enabled);
            Assert.True(dtpHasta.Enabled);
            Assert.Equal(primerDiaMes, dtpDesde.Value.Date);
            Assert.Equal(hoy, dtpHasta.Value.Date);

            main.Close();
        });
    }

    [Fact]
    public async Task SeguridadAdminCrudYModuloProformasUiFuncionanCorrectamente()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();

        await ctx.App.SaveUsuarioAsync(new Usuario
        {
            NombreUsuario = "operador1",
            NombreCompleto = "Operador Uno",
            PerfilId = 2,
            Activo = true,
            DebeCambiarClave = false
        }, "Operador2026");

        RepuestoItem item = await ctx.App.SaveItemAsync(new RepuestoItem
        {
            CodSap = "PRF-UI-01",
            CodProveedor = "PROV-UI",
            Descripcion = "RODAMIENTO PRUEBA UI",
            Prioridad = 1
        });

        await ctx.App.SavePedidoAsync(new PedidoImportacion
        {
            IdPedido = "TE-UI-900",
            Planta = PlantaCodigo.TE,
            FechaPedido = DateOnly.FromDateTime(DateTime.Today),
            AsuntoProveedor = "PROVEEDOR UI",
            Tramite = TipoTramite.Repuesto,
            MonedaPrincipal = MonedaCodigo.EURO,
            EstadoPedido = EstadoPedido.Activo,
            TasaClp = 1000m,
            Detalles =
            [
                new DetallePedido
                {
                    Posicion = 1,
                    IdItem = item.IdItem,
                    CodSap = item.CodSap,
                    CodProveedor = item.CodProveedor,
                    Descripcion = item.Descripcion,
                    Destino = "LÍNEA UI",
                    Cantidad = 2m,
                    CostoUnitario = 1234.567m,
                    Moneda = MonedaCodigo.EURO,
                    Proforma = "PF-UI-001"
                }
            ]
        }, esNuevo: true);

        await TestAppContext.RunOnStaAsync(async () =>
        {
            using MainForm main = new(ctx.App, ctx.Session, ctx.SettingsStore, ctx.Settings, "wal", _ => Task.CompletedTask);
            main.ShowInTaskbar = false;
            main.Opacity = 0;
            main.Show();
            System.Windows.Forms.Application.DoEvents();

            // Verificar orden sidebar: Análisis Proformas justo debajo de Informes y Moderación (índice 2 -> 3)
            Assert.IsType<PedidosGestionTab>(main.Modules[2]);
            Assert.IsType<ProformasTab>(main.Modules[3]);

            // Verificar KPIs modernizados visibles en Dashboard Ejecutivo (índice 0)
            await main.SelectModuleAsync(0);
            DashboardTab dash = Assert.IsType<DashboardTab>(main.Modules[0]);
            Assert.Contains("PROVEEDOR UI", GetField<Label>(dash, "_lblKpiProveedorVal").Text, StringComparison.OrdinalIgnoreCase);

            // 1. Seguridad y Auditoría (índice 8): CRUD de usuarios
            Assert.True(await main.SelectModuleAsync(8));
            SeguridadAuditoriaTab seg = Assert.IsType<SeguridadAuditoriaTab>(main.Modules[8]);

            TextBox txtUsername = GetField<TextBox>(seg, "_txtUsername");
            TextBox txtFullName = GetField<TextBox>(seg, "_txtFullName");
            TextBox txtPassword = GetField<TextBox>(seg, "_txtPassword");
            TextBox txtBuscarUsuario = GetField<TextBox>(seg, "_txtBuscarUsuario");
            DataGridView gridUsuarios = GetField<DataGridView>(seg, "_gridUsuarios");
            Button btnVer = GetField<Button>(seg, "_btnVerClave");
            Button btnGenerar = GetField<Button>(seg, "_btnGenerarClave");
            Button btnDesbloquear = GetField<Button>(seg, "_btnDesbloquearUsuario");
            Button btnEliminar = GetField<Button>(seg, "_btnEliminarUsuario");

            Assert.False(txtUsername.ReadOnly);
            Assert.True(txtPassword.UseSystemPasswordChar);
            Assert.NotNull(gridUsuarios.ContextMenuStrip);
            Assert.True(gridUsuarios.Rows.Count >= 2);

            btnVer.PerformClick();
            Assert.False(txtPassword.UseSystemPasswordChar);
            btnGenerar.PerformClick();
            Assert.True(txtPassword.Text.Length >= 10);

            txtBuscarUsuario.Text = "operador1";
            System.Windows.Forms.Application.DoEvents();
            Assert.Equal(1, gridUsuarios.Rows.Count);
            gridUsuarios.Rows[0].Selected = true;
            System.Windows.Forms.Application.DoEvents();
            Assert.Equal("operador1", txtUsername.Text);
            Assert.Equal("Operador Uno", txtFullName.Text);
            Assert.True(btnDesbloquear.Enabled);
            Assert.True(btnEliminar.Enabled);

            // 2. Módulo Análisis de Proformas (índice 3, debajo de Informes y Moderación)
            Assert.True(await main.SelectModuleAsync(3));
            ProformasTab prof = Assert.IsType<ProformasTab>(main.Modules[3]);

            DataGridView gridProformas = GetField<DataGridView>(prof, "_gridProformas");
            DataGridView gridDetalle = GetField<DataGridView>(prof, "_gridDetalle");
            Label lblKpi = GetField<Label>(prof, "_lblKpiResumen");

            Assert.NotNull(gridProformas.ContextMenuStrip);
            Assert.NotNull(gridDetalle.ContextMenuStrip);
            Assert.True(gridProformas.Rows.Count >= 1);
            Assert.Contains("PF-UI-001", gridProformas.Rows[0].Cells[0].Value?.ToString() ?? string.Empty);
            Assert.Equal(1, gridDetalle.Rows.Count);
            Assert.Contains("Proformas: 1", lblKpi.Text);
            Assert.Contains(",000", lblKpi.Text);

            main.Close();
        });
    }

    [Fact]
    public async Task CorporatePrintPreviewDialogRenderizaEnMemoriaYPriorizaMicrosoftPrintToPdf()
    {
        using TestAppContext ctx = await TestAppContext.CreateAsync();
        PedidoImportacion pedido = new()
        {
            IdPedido = "PE-PRT-PREVIEW",
            Planta = PlantaCodigo.PE,
            FechaPedido = DateOnly.FromDateTime(DateTime.Today),
            AsuntoProveedor = "PROVEEDOR VISTA PREVIA",
            MonedaPrincipal = MonedaCodigo.EURO,
            TasaClp = 1000m,
            Detalles =
            [
                new DetallePedido
                {
                    Posicion = 1,
                    CodSap = "1001",
                    CodProveedor = "PR-1",
                    Descripcion = "REPUESTO IMPRESIÓN RÁPIDA",
                    Destino = "LÍNEA 1",
                    Cantidad = 2m,
                    CostoUnitario = 500m,
                    Moneda = MonedaCodigo.EURO
                },
                new DetallePedido
                {
                    Posicion = 2,
                    CodSap = string.Empty,
                    CodProveedor = "DESC",
                    Descripcion = "DESCUENTO ESPECIAL",
                    Cantidad = -1m,
                    CostoUnitario = 100m,
                    Moneda = MonedaCodigo.EURO
                }
            ]
        };

        await TestAppContext.RunOnStaAsync(() =>
        {
            using PrintDocument doc = DirectPrintService.CreatePedidoPrintDocument(pedido, new PlantaConfiguracion { Planta = PlantaCodigo.PE });
            using CorporatePrintPreviewDialog dlg = new(doc, "Vista Previa — PE-PRT-PREVIEW");
            dlg.ShowInTaskbar = false;
            dlg.Opacity = 0;
            dlg.Show();
            System.Windows.Forms.Application.DoEvents();

            Assert.True(dlg.PageCount >= 1);
            Assert.Equal(AutoScaleMode.Dpi, dlg.AutoScaleMode);
            AuditButtons(dlg, requireButtons: true, requireContextMenus: true);

            IReadOnlyList<string> printers = dlg.AvailablePrinters;
            if (printers.Any(p => p.Equals("Microsoft Print to PDF", StringComparison.OrdinalIgnoreCase)))
            {
                Assert.Equal("Microsoft Print to PDF", printers[0], ignoreCase: true);
                Assert.Equal("Microsoft Print to PDF", dlg.SelectedPrinterName, ignoreCase: true);
            }

            PictureBox pic = CollectTyped<PictureBox>(dlg).Single();
            Assert.NotNull(pic.Image);
            Assert.True(pic.Image.Width >= 1000);

            dlg.Close();
            return Task.CompletedTask;
        });
    }

    private static List<T> CollectTyped<T>(Control parent) where T : Control
    {
        List<T> list = [];
        foreach (Control c in parent.Controls)
        {
            if (c is T match) list.Add(match);
            if (c.HasChildren) list.AddRange(CollectTyped<T>(c));
        }

        return list;
    }

    private static T GetField<T>(object instance, string name) where T : class
    {
        FieldInfo field = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"No se encontró el campo UI '{name}'.");
        return field.GetValue(instance) as T
            ?? throw new InvalidOperationException($"El campo UI '{name}' no es del tipo esperado.");
    }

    private static List<TextBox> CollectTextBoxes(Control parent)
    {
        List<TextBox> list = [];
        foreach (Control c in parent.Controls)
        {
            if (c is TextBox t) list.Add(t);
            else if (c.HasChildren) list.AddRange(CollectTextBoxes(c));
        }

        return list;
    }

    private static void AssertNoSiblingControlOverlapsAndFitsClient(Control container, string ownerName)
    {
        List<Control> siblings = container.Controls.Cast<Control>().Where(c => c.Visible).ToList();
        for (int i = 0; i < siblings.Count; i++)
        {
            Control a = siblings[i];
            if (a.HasChildren && a is not DataGridView and not NumericUpDown and not DateTimePicker)
            {
                AssertNoSiblingControlOverlapsAndFitsClient(a, $"{ownerName}.{a.GetType().Name}");
            }

            if (container is Form f && a.Dock == DockStyle.None)
            {
                Assert.True(a.Right <= f.ClientSize.Width + 2, $"Control '{a.Name}/{a.Text}' se desborda a la derecha ({a.Right} > {f.ClientSize.Width}) en {ownerName}.");
                Assert.True(a.Bottom <= f.ClientSize.Height + 2, $"Control '{a.Name}/{a.Text}' se desborda abajo ({a.Bottom} > {f.ClientSize.Height}) en {ownerName}.");
            }

            if (container is FlowLayoutPanel flp && a.Dock == DockStyle.None)
            {
                Assert.True(a.Right <= flp.ClientSize.Width + 2, $"Control '{a.Text}' excede contenedor FlowLayoutPanel ({a.Right} > {flp.ClientSize.Width}) en {ownerName}.");
            }

            if (a.Dock != DockStyle.None) continue;
            for (int j = i + 1; j < siblings.Count; j++)
            {
                Control b = siblings[j];
                if (b.Dock != DockStyle.None) continue;
                Assert.False(
                    a.Bounds.IntersectsWith(b.Bounds),
                    $"Solapamiento entre controles '{a.GetType().Name}({a.Text})' {a.Bounds} y '{b.GetType().Name}({b.Text})' {b.Bounds} en {ownerName}.");
            }
        }
    }

    private static readonly string? LocalVirtualPrinter = FindLocalVirtualPrinter();

    private static string? FindLocalVirtualPrinter()
    {
        List<string> candidates = [];
        foreach (string printer in PrinterSettings.InstalledPrinters)
        {
            if (!string.IsNullOrWhiteSpace(printer) && !printer.StartsWith(@"\\", StringComparison.Ordinal))
            {
                candidates.Add(printer);
            }
        }

        string? preferred = candidates
            .OrderByDescending(p =>
                p.Equals("Microsoft Print to PDF", StringComparison.OrdinalIgnoreCase) ? 4 :
                p.Contains("Microsoft XPS", StringComparison.OrdinalIgnoreCase) ? 3 :
                p.Contains("PDF", StringComparison.OrdinalIgnoreCase) ? 2 :
                p.Contains("OneNote", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .FirstOrDefault(p =>
            {
                PrinterSettings ps = new() { PrinterName = p };
                return ps.IsValid;
            });

        return preferred;
    }

    private static PreviewPageInfo[] RenderPrintPreviewPages(PrintDocument doc)
    {
        if (!string.IsNullOrEmpty(LocalVirtualPrinter))
        {
            doc.PrinterSettings.PrinterName = LocalVirtualPrinter;
        }

        PreviewPrintController controller = new();
        doc.PrintController = controller;
        doc.Print();
        return controller.GetPreviewPageInfo();
    }
}
