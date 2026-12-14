using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Forms;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Infrastructure.Configuration;
using SolicitudImportaciones.Infrastructure.Diagnostics;
using SolicitudImportaciones.Infrastructure.Export;
using SolicitudImportaciones.Infrastructure.Migration;
using SolicitudImportaciones.Infrastructure.Persistence;

namespace SolicitudImportaciones.Desktop;

internal static class Program
{
    private sealed class RuntimeServices : IDisposable
    {
        public required SqliteImportacionesRepository Repository { get; init; }
        public required AuthSessionService Session { get; init; }
        public required ImportacionesAppService App { get; init; }
        public required string WalMode { get; init; }
        public bool RequiresAdminSetup { get; set; }

        public void Dispose() => Repository.Dispose();
    }

    [STAThread]
    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
            {
                AppLogger.Error("Runtime", "UnhandledDomainException", $"Excepción no controlada; terminando={e.IsTerminating}.", ex);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppLogger.Error("Runtime", "UnobservedTaskException", "Excepción no observada en una tarea asíncrona.", e.Exception);
            e.SetObserved();
        };

        try
        {
            ApplicationConfiguration.Initialize();
        }
        catch (Exception ex)
        {
            AppLogger.Error("Runtime", "ApplicationInitialization", "No se pudo inicializar Windows Forms.", ex);
            throw;
        }

        AppSettingsStore settingsStore = new();
        AppLogger.ConfigureDirectory(settingsStore.LogsDirectory);
        AppSettings settings = settingsStore.Load();

        System.Windows.Forms.Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        bool isInteractiveUi = args.Length == 0;
        System.Windows.Forms.Application.ThreadException += (_, e) =>
        {
            string? errorLogPath = AppLogger.Error("Runtime", "UiThreadException", "Excepción no controlada en el hilo de interfaz.", e.Exception);
            if (isInteractiveUi)
            {
                string logReference = errorLogPath is null
                    ? "No se pudo guardar un registro detallado en Logs ni en su carpeta de respaldo."
                    : $"Registro: {errorLogPath}";
                MessageBox.Show($"Error inesperado en interfaz:\n{e.Exception.Message}\n\n{logReference}", "Error del Sistema", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
        if (args.Length > 0)
        {
            string cmd = args[0].ToLowerInvariant();
            if (cmd is "--probe-db" or "--audit-mdb" or "--import-mdb" or "--verify-portable" or "--capture-screenshots")
            {
                return RunCliCommandAsync(cmd, args, settingsStore, settings).GetAwaiter().GetResult();
            }
        }

        RunInteractiveApplication(settingsStore, settings);
        return 0;
    }

    private static void RunInteractiveApplication(AppSettingsStore settingsStore, AppSettings settings)
    {
        RuntimeServices? runtime = null;
        while (runtime is null)
        {
            try
            {
                runtime = BuildAndInitWithSplash(settingsStore, settings.DatabasePath);
            }
            catch (Exception ex)
            {
                string? errorLogPath = AppLogger.Error("Sqlite", "InitializeDatabase", "No se pudo inicializar la base de datos SQLite.", ex);
                string logReference = errorLogPath is null
                    ? "No se pudo guardar un registro detallado en Logs ni en su carpeta de respaldo."
                    : $"Registro: {errorLogPath}";
                DialogResult retry = MessageBox.Show(
                    $"No se pudo abrir la base de datos SQLite:\n{settings.DatabasePath}\n\nDetalle: {ex.Message}\n{logReference}\n\n¿Desea seleccionar o configurar otro archivo SQLite?",
                    "Error de Inicialización de Base de Datos",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Error);
                if (retry != DialogResult.Yes)
                {
                    return;
                }

                using ConfiguracionDbDialog cfg = new(
                    settingsStore,
                    settings,
                    null,
                    newPath =>
                    {
                        settings.DatabasePath = newPath;
                        settingsStore.Save(settings);
                        return Task.CompletedTask;
                    });
                if (cfg.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
            }
        }

        try
        {
            while (true)
            {
                if (runtime.RequiresAdminSetup)
                {
                    using FirstAdminSetupDialog setup = new(runtime.Repository);
                    if (setup.ShowDialog() != DialogResult.OK)
                    {
                        break;
                    }

                    settings.UltimoUsuario = setup.CreatedUsername;
                    try
                    {
                        settingsStore.Save(settings);
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Warn("No se pudo guardar el usuario para autocompletar el inicio de sesión: " + ex.Message);
                    }

                    runtime.RequiresAdminSetup = false;
                }

                RuntimeServices? pendingReplacement = null;
                async Task OnDatabasePathChangedAsync(string newPath)
                {
                    RuntimeServices next = await InitializeRuntimeAsync(newPath);
                    try
                    {
                        settings.DatabasePath = newPath;
                        settingsStore.Save(settings);
                    }
                    catch
                    {
                        next.Dispose();
                        throw;
                    }

                    pendingReplacement?.Dispose();
                    pendingReplacement = next;
                }

                try
                {
                    using LoginDialog login = new(runtime.Session, settingsStore, settings, OnDatabasePathChangedAsync);
                    DialogResult loginResult = login.ShowDialog();
                    if (pendingReplacement is not null)
                    {
                        runtime.Dispose();
                        runtime = pendingReplacement;
                        pendingReplacement = null;
                        if (login.DatabaseReloadRequested || loginResult == DialogResult.Retry)
                        {
                            continue;
                        }
                    }

                    if (loginResult != DialogResult.OK)
                    {
                        break;
                    }

                    using MainForm main = new(runtime.App, runtime.Session, settingsStore, settings, runtime.WalMode, OnDatabasePathChangedAsync);
                    System.Windows.Forms.Application.Run(main);

                    if (pendingReplacement is not null)
                    {
                        runtime.Dispose();
                        runtime = pendingReplacement;
                        pendingReplacement = null;
                    }

                    if (!main.LogoutRequested && !main.ReloadRuntimeRequested)
                    {
                        break;
                    }
                }
                catch
                {
                    pendingReplacement?.Dispose();
                    throw;
                }
            }
        }
        finally
        {
            runtime.Dispose();
        }
    }

    private static RuntimeServices BuildAndInitWithSplash(AppSettingsStore settingsStore, string dbPath)
    {
        using SplashForm splash = new();
        splash.SetProgressMessage(settingsStore.IsPortableMode
            ? "Modo Portable activo — inicializando SQLite WAL v3..."
            : "Inicializando base de datos SQLite WAL v3...");

        RuntimeServices? ready = null;
        Exception? initError = null;
        splash.Shown += async (_, _) =>
        {
            try
            {
                Task<RuntimeServices> initTask = Task.Run(() => InitializeRuntimeAsync(dbPath));
                await Task.WhenAll(initTask, Task.Delay(450));
                ready = await initTask;
            }
            catch (Exception ex)
            {
                initError = ex;
            }
            finally
            {
                if (!splash.IsDisposed)
                {
                    splash.Close();
                }
            }
        };

        System.Windows.Forms.Application.Run(splash);
        if (initError is not null)
        {
            ExceptionDispatchInfo.Capture(initError).Throw();
        }

        return ready ?? throw new InvalidOperationException("No se pudo inicializar el motor de datos.");
    }

    private static async Task<RuntimeServices> InitializeRuntimeAsync(string databasePath)
    {
        SqliteImportacionesRepository repo = new(databasePath);
        try
        {
            await repo.InitializeAsync().ConfigureAwait(false);
            bool requiresAdminSetup = (await repo.GetUsuariosAsync().ConfigureAwait(false)).Count == 0;
            string wal = await repo.GetJournalModeAsync().ConfigureAwait(false);

            AuthSessionService session = new(repo);
            MdbMigrationService mdb = new(repo);
            ClosedXmlExportService exp = new();
            ImportacionesAppService app = new(repo, repo, session, mdb, exp);

            AppLogger.Info($"Runtime inicializado en '{databasePath}' (journal_mode={wal}).");
            return new RuntimeServices
            {
                Repository = repo,
                Session = session,
                App = app,
                WalMode = wal,
                RequiresAdminSetup = requiresAdminSetup
            };
        }
        catch
        {
            repo.Dispose();
            throw;
        }
    }

    private static async Task<int> RunCliCommandAsync(string cmd, string[] args, AppSettingsStore store, AppSettings settings)
    {
        switch (cmd)
        {
            case "--verify-portable":
            {
                Console.OutputEncoding = Encoding.UTF8;
                Console.WriteLine($"PortableMode={store.IsPortableMode}");
                Console.WriteLine($"SettingsPath={store.SettingsFilePath}");
                Console.WriteLine($"DatabasePath={settings.DatabasePath}");
                Console.WriteLine($"LogsDirectory={store.LogsDirectory}");
                return 0;
            }
            case "--probe-db":
            {
                string path = args.Length > 1 ? args[1] : settings.DatabasePath;
                DatabaseProbeResult probe = SettingsDiagnosticsService.ValidateSqliteTargetPath(path);
                Console.WriteLine(probe.Summary);
                if (!probe.Ok)
                {
                    foreach (string err in probe.Errors) Console.Error.WriteLine(err);
                    return 2;
                }

                using RuntimeServices rt = await InitializeRuntimeAsync(path);
                string quick = await rt.App.QuickCheckAsync();
                Console.WriteLine($"JournalMode={rt.WalMode}; QuickCheck={quick}");
                return 0;
            }
            case "--audit-mdb":
            {
                if (args.Length < 2)
                {
                    Console.Error.WriteLine("Uso: --audit-mdb <ruta_BDPañol.mdb>");
                    return 2;
                }

                using RuntimeServices rt = await InitializeRuntimeAsync(settings.DatabasePath);
                if (!await AuthenticateCliAsync(rt))
                {
                    return 3;
                }

                MdbAuditReport rep = await rt.App.AuditMdbAsync(args[1]);
                Console.WriteLine($"Motor={rep.ProveedorOleDb}; Tablas={rep.ConteoTablas.Count}; Huerfanos={rep.DetallePedidosHuerfanos}");
                foreach (KeyValuePair<string, int> kv in rep.ConteoTablas)
                {
                    Console.WriteLine($"  {kv.Key,-24} {kv.Value,8}");
                }
                return 0;
            }
            case "--import-mdb":
            {
                if (args.Length < 2)
                {
                    Console.Error.WriteLine("Uso: --import-mdb <ruta_BDPañol.mdb> [ruta_sqlite]");
                    return 2;
                }

                string targetDb = args.Length > 2 ? args[2] : settings.DatabasePath;
                using RuntimeServices rt = await InitializeRuntimeAsync(targetDb);
                if (!await AuthenticateCliAsync(rt))
                {
                    return 3;
                }

                MdbMigrationSummary sum = await rt.App.ImportFromMdbAsync(args[1]);
                Console.WriteLine($"Items={sum.ItemsImportados}; Pedidos={sum.PedidosImportados}; Detalles={sum.DetallesPedidoImportados}; Anomalias={sum.AnomaliasCorregidas}");
                return 0;
            }
            case "--capture-screenshots":
            {
                string outDir = args.Length > 1 ? args[1] : Path.Combine(AppContext.BaseDirectory, "screenshots");
                string dbPath = args.Length > 2 ? args[2] : settings.DatabasePath;
                Directory.CreateDirectory(outDir);
                return await CaptureScreenshotsAsync(outDir, store, settings, dbPath);
            }
            default:
                return 1;
        }
    }

    private static async Task<bool> AuthenticateCliAsync(RuntimeServices runtime)
    {
        string? username = Environment.GetEnvironmentVariable("SOLICITUD_IMPORTACIONES_ADMIN_USER");
        string? password = Environment.GetEnvironmentVariable("SOLICITUD_IMPORTACIONES_ADMIN_PASSWORD");
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            Console.Error.WriteLine(
                "Configure SOLICITUD_IMPORTACIONES_ADMIN_USER y SOLICITUD_IMPORTACIONES_ADMIN_PASSWORD para autenticar este comando.");
            return false;
        }

        LoginResult result = await runtime.Session.LoginAsync(username, password);
        if (!result.Success)
        {
            Console.Error.WriteLine($"Autenticación CLI denegada: {result.Message}");
            return false;
        }

        return true;
    }

    private static Task<int> CaptureScreenshotsAsync(string outDir, AppSettingsStore store, AppSettings settings, string dbPath)
    {
        SynchronizationContext? prevCtx = SynchronizationContext.Current;
        using WindowsFormsSynchronizationContext syncCtx = new();
        SynchronizationContext.SetSynchronizationContext(syncCtx);
        using ApplicationContext appCtx = new();
        int exitCode = 0;

        async Task ExecuteCaptureAsync()
        {
            await Task.Yield();
            try
            {
                settings.DatabasePath = dbPath;
                using RuntimeServices rt = await InitializeRuntimeAsync(dbPath);
                if (rt.RequiresAdminSetup)
                {
                    string? cliUser = Environment.GetEnvironmentVariable("SOLICITUD_IMPORTACIONES_ADMIN_USER");
                    string? cliPass = Environment.GetEnvironmentVariable("SOLICITUD_IMPORTACIONES_ADMIN_PASSWORD");
                    if (!string.IsNullOrWhiteSpace(cliUser) && !string.IsNullOrEmpty(cliPass))
                    {
                        await rt.Repository.CreateInitialAdminAsync(cliUser, "Administrador", cliPass);
                    }
                }

                if (!await AuthenticateCliAsync(rt))
                {
                    exitCode = 3;
                    return;
                }

                // Capturar LoginDialog
                using (LoginDialog loginDlg = new(rt.Session, store, settings, _ => Task.CompletedTask))
                {
                    loginDlg.StartPosition = FormStartPosition.Manual;
                    loginDlg.Location = new Point(60, 60);
                    loginDlg.Show();
                    System.Windows.Forms.Application.DoEvents();
                    await Task.Delay(120);
                    SaveFormScreenshot(loginDlg, Path.Combine(outDir, "login.png"));
                    loginDlg.Close();
                }

                // Capturar EntityPreviewDialog (Visualizador Corporativo)
                using (EntityPreviewDialog prevDlg = new(
                    "Solicitud PE-111444 (Planta PE)",
                    "AMUTEC · Repuesto · Estado: Activo",
                    [
                        ("N° Solicitud", "PE-111444"),
                        ("Planta", "PE (Planta PE)"),
                        ("Proveedor / Asunto", "AMUTEC"),
                        ("Trámite", "Repuesto"),
                        ("Moneda Principal", "EURO"),
                        ("Sub-Total Origen", "414,000"),
                        ("Total Pesos CLP", "$ 466.893,000"),
                        ("Estado", "Activo")
                    ]))
                {
                    prevDlg.StartPosition = FormStartPosition.Manual;
                    prevDlg.Location = new Point(90, 90);
                    prevDlg.Show();
                    System.Windows.Forms.Application.DoEvents();
                    await Task.Delay(120);
                    SaveFormScreenshot(prevDlg, Path.Combine(outDir, "entity_preview.png"));
                    prevDlg.Close();
                }

                // Capturar MainForm y sus 8 módulos sobre contexto STA activo
                using MainForm main = new(rt.App, rt.Session, store, settings, rt.WalMode, _ => Task.CompletedTask);
                main.StartPosition = FormStartPosition.Manual;
                main.Location = new Point(20, 20);
                main.Size = new Size(1380, 860);
                main.Show();

                string[] fileNames =
                [
                    "dashboard.png",
                    "pedidos.png",
                    "gestion_pedidos.png",
                    "cotizaciones.png",
                    "recepciones.png",
                    "catalogos.png",
                    "migracion_mdb.png",
                    "seguridad.png",
                    "proformas.png"
                ];

                for (int i = 0; i < fileNames.Length; i++)
                {
                    await main.SelectModuleAsync(i);
                    for (int p = 0; p < 5; p++)
                    {
                        System.Windows.Forms.Application.DoEvents();
                        await Task.Delay(80);
                    }

                    SaveFormScreenshot(main, Path.Combine(outDir, fileNames[i]));
                }

                main.Close();
                Console.WriteLine($"Capturas generadas en {outDir}");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.ToString());
                exitCode = 4;
            }
            finally
            {
                appCtx.ExitThread();
            }
        }

        try
        {
            Task runTask = ExecuteCaptureAsync();
            System.Windows.Forms.Application.Run(appCtx);
            runTask.GetAwaiter().GetResult();
            return Task.FromResult(exitCode);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(prevCtx);
        }
    }

    private static void SaveFormScreenshot(Form form, string path)
    {
        using Bitmap bmp = new(form.Width, form.Height, PixelFormat.Format32bppArgb);
        form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
        bmp.Save(path, ImageFormat.Png);
    }
}
