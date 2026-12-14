using System.Reflection;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Controls;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Ventana principal corporativa con navegación lateral de 8 módulos prioritarios PE/TE, RBAC y SQLite WAL.</summary>
public sealed class MainForm : Form, INavigationBridge
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly IAppSettingsStore _settingsStore;
    private readonly AppSettings _settings;
    private readonly Func<string, Task> _onDatabasePathChanged;
    private readonly ToolTip _tip = new();

    private readonly Panel _contentHost;
    private readonly Panel _sidebarPanel;
    private readonly List<(Button Button, int Index, PermisoSistema RequiredPerm, IconKind Icon)> _navEntries = [];
    private readonly TabControlBase[] _modules;

    private readonly Label _lblWalBadge;
    private readonly Label _lblUserBadge;
    private readonly Label _lblStatus;
    private readonly Label _lblModeBadge;
    private readonly Button _btnChangePwd;
    private readonly Button _btnDbConfig;
    private readonly Button _btnAbout;
    private readonly Button _btnLogout;

    private int _activeIndex = -1;

    public bool LogoutRequested { get; private set; }
    public bool ReloadRuntimeRequested { get; private set; }
    public int ActiveModuleIndex => _activeIndex;
    public IReadOnlyList<TabControlBase> Modules => _modules;

    public MainForm(
        ImportacionesAppService app,
        AuthSessionService session,
        IAppSettingsStore settingsStore,
        AppSettings settings,
        string initialWalMode,
        Func<string, Task> onDatabasePathChanged)
    {
        _app = app;
        _session = session;
        _settingsStore = settingsStore;
        _settings = settings;
        _onDatabasePathChanged = onDatabasePathChanged;

        string ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.1.0";
        Text = $"Solicitud de Importaciones v{ver} — Cambiaso Hnos. S.A.C. (.NET 11)";
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1240, 740);
        Size = new Size(1380, 860);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();
        KeyPreview = true;
        DoubleBuffered = true;

        // 1. Header corporativo superior
        Panel header = new()
        {
            Dock = DockStyle.Top,
            Height = 60,
            BackColor = AppTheme.HeaderDark,
            Padding = new Padding(14, 8, 14, 8)
        };

        PictureBox wordmark = new()
        {
            Dock = DockStyle.Left,
            Width = 148,
            SizeMode = PictureBoxSizeMode.Zoom,
            Image = AppTheme.LoadEmbeddedImage("cambiaso_wordmark.png")
        };

        Label lblAppHeader = new()
        {
            Dock = DockStyle.Left,
            Width = 224,
            Text = $"  SOLICITUD DE IMPORTACIONES\n  v{ver} · Gestión PE / TE",
            Font = AppTheme.FontSmallBold,
            ForeColor = Color.FromArgb(226, 232, 240),
            TextAlign = ContentAlignment.MiddleLeft
        };

        FlowLayoutPanel headerRight = new()
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0)
        };

        _lblWalBadge = new Label
        {
            Text = $"SQLite {initialWalMode.ToUpperInvariant()} v3",
            Font = AppTheme.FontSmallBold,
            ForeColor = Color.FromArgb(110, 231, 183),
            BackColor = Color.FromArgb(6, 78, 59),
            AutoSize = true,
            Padding = new Padding(8, 6, 8, 6),
            Margin = new Padding(0, 4, 8, 0)
        };

        _lblUserBadge = new Label
        {
            Text = FormatUserBadge(),
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.AccentGold,
            AutoSize = true,
            Padding = new Padding(6, 6, 10, 6),
            Margin = new Padding(0, 4, 6, 0)
        };

        _btnChangePwd = AppTheme.CreateButton("Clave", IconKind.Key, ButtonVariant.GhostDark, (_, _) => OpenChangePassword(), "Cambiar contraseña de usuario actual", _tip, height: 32);
        _btnDbConfig = AppTheme.CreateButton("Base SQLite", IconKind.Database, ButtonVariant.GhostDark, (_, _) => RunSafeHost(OpenDbConfigAsync), "Configurar ruta SQLite WAL y respaldos", _tip, height: 32);
        _btnAbout = AppTheme.CreateButton("Acerca de", IconKind.Info, ButtonVariant.GhostDark, (_, _) => OpenAbout(), "Versión, entorno .NET 11 y estado de BD", _tip, height: 32);
        _btnLogout = AppTheme.CreateButton("Salir", IconKind.Logout, ButtonVariant.Danger, (_, _) => PerformLogout(), "Cerrar sesión actual y volver al inicio", _tip, height: 32);

        headerRight.Controls.AddRange([_lblWalBadge, _lblUserBadge, _btnChangePwd, _btnDbConfig, _btnAbout, _btnLogout]);
        header.Controls.Add(headerRight);
        header.Controls.Add(lblAppHeader);
        header.Controls.Add(wordmark);

        // 2. Barra lateral de navegación (9 módulos prioritarios PE/TE)
        _sidebarPanel = new Panel
        {
            Dock = DockStyle.Left,
            Width = 232,
            BackColor = AppTheme.SidebarDark,
            Padding = new Padding(10, 14, 10, 12)
        };

        Label lblNavHeader = new()
        {
            Text = "MÓDULOS DEL SISTEMA",
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.AccentGold,
            Dock = DockStyle.Top,
            Height = 26,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _sidebarPanel.Controls.Add(lblNavHeader);

        // 3. Contenedor de módulos
        _contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.CanvasLight
        };

        _modules =
        [
            new DashboardTab(_app, _session, this),
            new PedidosTab(_app, _session, _settings, _settingsStore),
            new PedidosGestionTab(_app, _session, _settings, this, _settingsStore),
            new ProformasTab(_app, _session, _settings, this, _settingsStore),
            new CotizacionesTab(_app, _session, this, _settings, _settingsStore),
            new RecepcionesTab(_app, _session, _settings, _settingsStore),
            new CatalogosTab(_app, _session),
            new MigracionMdbTab(_app, _session, _settingsStore, _settings),
            new SeguridadAuditoriaTab(_app, _session, _settings, _settingsStore)
        ];

        for (int i = 0; i < _modules.Length; i++)
        {
            _modules[i].Visible = false;
            _modules[i].StatusChanged += msg => SetStatus(msg);
            _contentHost.Controls.Add(_modules[i]);
        }

        (int Index, string Title, IconKind Icon, PermisoSistema Perm, string Tip)[] navSpecs =
        [
            (0, "Dashboard Ejecutivo", IconKind.Dashboard, PermisoSistema.VerDashboard, "KPIs y resumen ejecutivo (Ctrl+1)"),
            (1, "Solicitudes PE / TE", IconKind.Order, PermisoSistema.ConsultarInformacion, "Emisión, edición, impresión y cálculo PE/TE (Ctrl+2)"),
            (2, "Informes y Moderación", IconKind.Report, PermisoSistema.ConsultarInformacion, "CRUD completo, moderación e informes PE/TE (Ctrl+3)"),
            (3, "Análisis Proformas", IconKind.Link, PermisoSistema.ConsultarInformacion, "Informe y seguimiento de proformas asociadas a solicitudes (Ctrl+4)"),
            (4, "Cotizaciones", IconKind.Quote, PermisoSistema.ConsultarInformacion, "Solicitudes de cotización a proveedores (Ctrl+5)"),
            (5, "Recepción Bodega", IconKind.Package, PermisoSistema.ConsultarInformacion, "Ingresos parciales y N° Pedido SAP (Ctrl+6)"),
            (6, "Catálogos y Plantas", IconKind.Catalog, PermisoSistema.ConsultarInformacion, "Repuestos, grupos, destinos y firmantes (Ctrl+7)"),
            (7, "Migración Access", IconKind.Database, PermisoSistema.MigrarBaseDatos, "Auditoría y migración desde BDPañol.mdb (Ctrl+8)"),
            (8, "Seguridad y Auditoría", IconKind.Shield, PermisoSistema.AdministrarSeguridad, "Usuarios, perfiles RBAC y bitácora (Ctrl+9)")
        ];

        // Se agregan en orden inverso para DockStyle.Top ordenado de arriba hacia abajo
        for (int i = navSpecs.Length - 1; i >= 0; i--)
        {
            var spec = navSpecs[i];
            Button btn = CreateNavButton(spec.Index, spec.Title, spec.Icon, spec.Tip);
            _sidebarPanel.Controls.Add(btn);
            _navEntries.Add((btn, spec.Index, spec.Perm, spec.Icon));
        }

        _navEntries.Reverse();
        lblNavHeader.SendToBack();

        // 4. Barra de estado inferior
        Panel statusStrip = new()
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            BackColor = Color.FromArgb(226, 232, 240),
            Padding = new Padding(12, 0, 12, 0)
        };
        _lblStatus = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Sistema listo.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _lblModeBadge = new Label
        {
            Dock = DockStyle.Right,
            Width = 340,
            Text = $"{(_settingsStore.IsPortableMode ? "MODO PORTABLE" : "MODO INSTALADO")} | {Path.GetFileName(_settings.DatabasePath)}",
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.SidebarDark,
            TextAlign = ContentAlignment.MiddleRight
        };
        statusStrip.Controls.Add(_lblStatus);
        statusStrip.Controls.Add(_lblModeBadge);

        Controls.Add(_contentHost);
        Controls.Add(_sidebarPanel);
        Controls.Add(statusStrip);
        Controls.Add(header);

        KeyDown += OnMainKeyDown;
        FormClosing += OnMainFormClosing;
        Load += (_, _) => RunSafeHost(InitializeUiAsync);
    }

    public void NavigateTo(int tabIndex)
    {
        RunSafeHost(() => SelectModuleAsync(tabIndex));
    }

    public void NavigateToModule<T>() where T : TabControlBase
    {
        int idx = FindModuleIndex<T>();
        if (idx >= 0)
        {
            NavigateTo(idx);
        }
    }

    private int FindModuleIndex<T>() where T : TabControlBase =>
        Array.FindIndex(_modules, static m => m is T);

    public async Task<bool> SelectModuleAsync(int tabIndex)
    {
        if (tabIndex < 0 || tabIndex >= _modules.Length)
        {
            return false;
        }

        var entry = _navEntries[tabIndex];
        if (!_session.HasPermission(entry.RequiredPerm))
        {
            SetStatus($"Acceso restringido RBAC ({_session.CurrentUser?.NombrePerfil}): requiere {entry.RequiredPerm} para '{entry.Button.Text.Trim()}'.");
            return false;
        }

        _activeIndex = tabIndex;
        for (int i = 0; i < _modules.Length; i++)
        {
            _modules[i].Visible = i == tabIndex;
        }

        UpdateNavVisualStates();
        await _modules[tabIndex].ActivateAsync();
        return true;
    }

    public void SendItemsToQuote(IReadOnlyList<ItemTransferenciaPedido> items)
    {
        if (!_session.HasPermission(PermisoSistema.GestionarCotizaciones))
        {
            SetStatus("Acceso restringido RBAC: requiere GestionarCotizaciones.");
            MessageBox.Show(this, "Su perfil actual no tiene permiso para gestionar cotizaciones.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        int cotIdx = FindModuleIndex<CotizacionesTab>();
        if (cotIdx >= 0 && _modules[cotIdx] is CotizacionesTab cotTab)
        {
            RunSafeHost(async () =>
            {
                if (await SelectModuleAsync(cotIdx))
                {
                    await cotTab.AppendItemsAsync(items);
                }
            });
        }
    }

    public void SendItemsToNewOrder(IReadOnlyList<ItemTransferenciaPedido> items, string? proveedor = null)
    {
        if (!_session.HasPermission(PermisoSistema.CrearPedidos))
        {
            SetStatus("Acceso restringido RBAC: requiere CrearPedidos.");
            MessageBox.Show(this, "Su perfil actual no tiene permiso para crear solicitudes PE/TE.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        int pedIdx = FindModuleIndex<PedidosTab>();
        if (pedIdx >= 0 && _modules[pedIdx] is PedidosTab pedTab)
        {
            RunSafeHost(async () =>
            {
                if (await SelectModuleAsync(pedIdx))
                {
                    await pedTab.AppendItemsAsync(items, switchToNew: true, proveedor);
                }
            });
        }
    }

    public void SendItemsToModifyOrder(IReadOnlyList<ItemTransferenciaPedido> items)
    {
        if (!_session.HasPermission(PermisoSistema.ModificarPedidos))
        {
            SetStatus("Acceso restringido RBAC: requiere ModificarPedidos.");
            MessageBox.Show(this, "Su perfil actual no tiene permiso para modificar solicitudes PE/TE.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        int pedIdx = FindModuleIndex<PedidosTab>();
        if (pedIdx >= 0 && _modules[pedIdx] is PedidosTab pedTab)
        {
            RunSafeHost(async () =>
            {
                if (await SelectModuleAsync(pedIdx))
                {
                    await pedTab.AppendItemsAsync(items, switchToNew: false, proveedor: null);
                }
            });
        }
    }

    public void OpenOrderInEditor(string idPedido)
    {
        int pedIdx = FindModuleIndex<PedidosTab>();
        if (pedIdx >= 0 && _modules[pedIdx] is PedidosTab pedTab)
        {
            RunSafeHost(async () =>
            {
                if (await SelectModuleAsync(pedIdx))
                {
                    await pedTab.OpenExistingOrderAsync(idPedido);
                }
            });
        }
    }

    public void OpenReceptionForOrder(string idPedido)
    {
        if (!_session.HasPermission(PermisoSistema.GestionarRecepciones))
        {
            SetStatus("Acceso restringido RBAC: requiere GestionarRecepciones.");
            MessageBox.Show(this, "Su perfil actual no tiene permiso para registrar recepciones de bodega.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        int recIdx = FindModuleIndex<RecepcionesTab>();
        if (recIdx >= 0 && _modules[recIdx] is RecepcionesTab recTab)
        {
            RunSafeHost(async () =>
            {
                if (await SelectModuleAsync(recIdx))
                {
                    await recTab.OpenOrderAsync(idPedido);
                }
            });
        }
    }

    private Button CreateNavButton(int index, string title, IconKind icon, string tooltip)
    {
        Button btn = new()
        {
            Dock = DockStyle.Top,
            Height = 40,
            Text = "  " + title,
            Image = IconFactory.GetIcon(icon, Color.FromArgb(203, 213, 225), 18),
            ImageAlign = ContentAlignment.MiddleLeft,
            TextAlign = ContentAlignment.MiddleLeft,
            TextImageRelation = TextImageRelation.ImageBeforeText,
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.SidebarDark,
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = AppTheme.FontBodyBold,
            Cursor = Cursors.Hand,
            Padding = new Padding(8, 0, 6, 0),
            Margin = new Padding(0, 2, 0, 2)
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = AppTheme.AccentBlue;
        btn.Click += (_, _) => NavigateTo(index);
        _tip.SetToolTip(btn, tooltip);
        return btn;
    }

    private async Task InitializeUiAsync()
    {
        ApplyRbacNavigationState();
        await SelectModuleAsync(0);
    }

    private void ApplyRbacNavigationState()
    {
        _btnDbConfig.Enabled = _session.HasPermission(PermisoSistema.ConfigurarSistema);
        foreach (var entry in _navEntries)
        {
            bool allowed = _session.HasPermission(entry.RequiredPerm);
            entry.Button.Enabled = allowed;
            entry.Button.ForeColor = allowed ? Color.FromArgb(226, 232, 240) : Color.FromArgb(100, 116, 139);
        }

        UpdateNavVisualStates();
    }

    private void UpdateNavVisualStates()
    {
        foreach (var entry in _navEntries)
        {
            bool isActive = entry.Index == _activeIndex;
            bool allowed = entry.Button.Enabled;
            Color fg = !allowed
                ? Color.FromArgb(100, 116, 139)
                : isActive ? Color.White : Color.FromArgb(226, 232, 240);

            entry.Button.BackColor = isActive ? AppTheme.AccentCyan : AppTheme.SidebarDark;
            entry.Button.ForeColor = fg;
            entry.Button.Image = IconFactory.GetIcon(entry.Icon, fg, 18);
        }
    }

    private string FormatUserBadge()
    {
        string nombre = _session.CurrentUser?.NombreCompleto ?? _session.CurrentUsername;
        string perfil = _session.CurrentUser?.NombrePerfil ?? "Sin perfil";
        return nombre.Contains(perfil, StringComparison.OrdinalIgnoreCase)
            ? nombre
            : $"{nombre} · {perfil}";
    }

    private void SetStatus(string msg)
    {
        if (InvokeRequired)
        {
            Invoke(() => SetStatus(msg));
            return;
        }

        _lblStatus.Text = msg;
    }

    private void OnMainKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F5 && _activeIndex >= 0)
        {
            e.SuppressKeyPress = true;
            RunSafeHost(() => _modules[_activeIndex].ActivateAsync());
            return;
        }

        if (e.Control && e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D9)
        {
            e.SuppressKeyPress = true;
            int idx = e.KeyCode - Keys.D1;
            NavigateTo(idx);
        }
    }

    private void OpenChangePassword()
    {
        using ChangePasswordDialog dlg = new(_session, forced: false);
        dlg.ShowDialog(this);
    }

    private async Task OpenDbConfigAsync()
    {
        if (!_session.HasPermission(PermisoSistema.ConfigurarSistema))
        {
            MessageBox.Show(this, "Su perfil no tiene permisos para modificar la base de datos.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string prevPath = _settings.DatabasePath;
        using ConfiguracionDbDialog dlg = new(_settingsStore, _settings, _app, _onDatabasePathChanged);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            if (!string.Equals(prevPath, _settings.DatabasePath, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(
                    this,
                    $"Base de datos cambiada a:\n{_settings.DatabasePath}\n\nSe cerrará la sesión actual para reconectar todos los módulos a la nueva base.",
                    "Reinicio de Sesión Requerido",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                ReloadRuntimeRequested = true;
                Close();
                return;
            }

            string wal = await _app.GetJournalModeAsync();
            _lblWalBadge.Text = $"SQLite {wal.ToUpperInvariant()} v3";
            _lblModeBadge.Text = $"{(_settingsStore.IsPortableMode ? "MODO PORTABLE" : "MODO INSTALADO")} | {Path.GetFileName(_settings.DatabasePath)}";
            SetStatus("Configuración de base de datos verificada.");
        }
    }

    private void OpenAbout()
    {
        RunSafeHost(async () =>
        {
            string wal = await _app.GetJournalModeAsync();
            using AboutDialog dlg = new(_settingsStore, _settings, wal);
            dlg.ShowDialog(this);
        });
    }

    private void PerformLogout()
    {
        if (ShowInTaskbar && Opacity > 0.05 && !_modules.All(m => m.CanLeaveTab()))
        {
            return;
        }

        LogoutRequested = true;
        _session.Logout();
        Close();
    }

    private void OnMainFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason != CloseReason.UserClosing || LogoutRequested || ReloadRuntimeRequested)
        {
            return;
        }

        if (ShowInTaskbar && Opacity > 0.05 && !_modules.All(m => m.CanLeaveTab()))
        {
            e.Cancel = true;
        }
    }

    private void RunSafeHost(Func<Task> action)
    {
        _ = RunSafeHostInternalAsync(action);
    }

    private async Task RunSafeHostInternalAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            string? errorLogPath = AppLogger.Error(
                "MainForm",
                "RunSafeHost",
                "Error no controlado en una acción principal de la interfaz.",
                ex);
            string logReference = errorLogPath is null
                ? "No se pudo guardar un registro detallado en Logs ni en su carpeta de respaldo."
                : $"Registro: {errorLogPath}";
            SetStatus($"Error: {ex.Message}");
            MessageBox.Show(
                this,
                $"{ex.Message}\n\n{logReference}",
                "Solicitud de Importaciones",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tip.Dispose();
        }

        base.Dispose(disposing);
    }
}
