using System.Drawing.Imaging;
using System.Globalization;
using System.Text;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Forms;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Infrastructure.Configuration;
using SolicitudImportaciones.Infrastructure.Diagnostics;
using SolicitudImportaciones.Infrastructure.Export;
using SolicitudImportaciones.Infrastructure.Import;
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
        public required ISapConnectorService SapConnector { get; init; }
        public required string WalMode { get; init; }

        public void Dispose() => Repository.Dispose();
    }

    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        AppSettingsStore settingsStore = new();
        AppLogger.ConfigureDirectory(settingsStore.LogsDirectory);
        AppSettings settings = settingsStore.Load();

        System.Windows.Forms.Application.ThreadException += (_, e) =>
        {
            AppLogger.Error("Excepción de hilo UI no controlada", e.Exception);
            MessageBox.Show($"Error inesperado en interfaz:\n{e.Exception.Message}", "Error del Sistema", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
            {
                AppLogger.Error("Excepción de dominio no controlada", ex);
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
        RuntimeServices runtime = BuildAndInitWithSplash(settingsStore, settings.DatabasePath);
        try
        {
            while (true)
            {
                async Task OnDatabasePathChangedAsync(string newPath)
                {
                    settings.DatabasePath = newPath;
                    settingsStore.Save(settings);
                    RuntimeServices next = await InitializeRuntimeAsync(newPath);
                    runtime.Dispose();
                    runtime = next;
                }

                using LoginDialog login = new(runtime.Session, settingsStore, settings, OnDatabasePathChangedAsync);
                if (login.ShowDialog() != DialogResult.OK)
                {
                    break;
                }

                using MainForm main = new(runtime.App, runtime.Session, settingsStore, settings, runtime.SapConnector, runtime.WalMode, OnDatabasePathChangedAsync);
                System.Windows.Forms.Application.Run(main);

                if (!main.LogoutRequested)
                {
                    break;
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
        splash.Show();
        splash.SetProgressMessage(settingsStore.IsPortableMode
            ? "Modo Portable activo — inicializando SQLite WAL v3..."
            : "Inicializando base de datos SQLite WAL v3...");
        System.Windows.Forms.Application.DoEvents();

        Task<RuntimeServices> initTask = Task.Run(() => InitializeRuntimeAsync(dbPath));
        DateTime minUntil = DateTime.UtcNow.AddMilliseconds(700);
        while (!initTask.IsCompleted || DateTime.UtcNow < minUntil)
        {
            System.Windows.Forms.Application.DoEvents();
            Thread.Sleep(25);
        }

        splash.Close();
        return initTask.GetAwaiter().GetResult();
    }

    private static async Task<RuntimeServices> InitializeRuntimeAsync(string databasePath)
    {
        SqliteImportacionesRepository repo = new(databasePath);
        await repo.InitializeAsync().ConfigureAwait(false);
        string wal = await repo.GetJournalModeAsync().ConfigureAwait(false);

        AuthSessionService session = new(repo);
        MdbMigrationService mdb = new(repo);
        SapStockExcelReader sap = new();
        SapGuiConnectorService sapConnector = new();
        ClosedXmlExportService exp = new();
        ImportacionesAppService app = new(repo, repo, session, mdb, sap, exp);

        AppLogger.Info($"Runtime inicializado en '{databasePath}' (journal_mode={wal}).");
        return new RuntimeServices
        {
            Repository = repo,
            Session = session,
            App = app,
            SapConnector = sapConnector,
            WalMode = wal
        };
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
                await rt.Session.LoginAsync("barriagada", "Cambias0");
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
                await rt.Session.LoginAsync("barriagada", "Cambias0");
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

    private static Task<int> CaptureScreenshotsAsync(string outDir, AppSettingsStore store, AppSettings settings, string dbPath)
    {
        WindowsFormsSynchronizationContext syncCtx = new();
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
                LoginResult loginRes = await rt.Session.LoginAsync("barriagada", "Cambias0");
                if (!loginRes.Success)
                {
                    Console.Error.WriteLine($"No se pudo autenticar para captura: {loginRes.Message}");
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

                // Capturar SapConexionDialog
                using (SapConexionDialog sapDlg = new(store, settings, rt.SapConnector))
                {
                    sapDlg.StartPosition = FormStartPosition.Manual;
                    sapDlg.Location = new Point(80, 80);
                    sapDlg.Show();
                    System.Windows.Forms.Application.DoEvents();
                    await Task.Delay(120);
                    SaveFormScreenshot(sapDlg, Path.Combine(outDir, "sap_conexion.png"));
                    sapDlg.Close();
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
                        ("Sub-Total Origen", "414,00"),
                        ("Total Pesos CLP", "$ 466.893"),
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

                // Capturar MainForm y sus 9 módulos sobre contexto STA activo
                using MainForm main = new(rt.App, rt.Session, store, settings, rt.SapConnector, rt.WalMode, _ => Task.CompletedTask);
                main.StartPosition = FormStartPosition.Manual;
                main.Location = new Point(20, 20);
                main.Size = new Size(1380, 860);
                main.Show();

                string[] fileNames =
                [
                    "dashboard.png",
                    "pedidos.png",
                    "gestion_pedidos.png",
                    "consulta_sap.png",
                    "cotizaciones.png",
                    "recepciones.png",
                    "catalogos.png",
                    "migracion_mdb.png",
                    "seguridad.png"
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

        Task runTask = ExecuteCaptureAsync();
        System.Windows.Forms.Application.Run(appCtx);
        runTask.GetAwaiter().GetResult();
        return Task.FromResult(exitCode);
    }

    private static void SaveFormScreenshot(Form form, string path)
    {
        using Bitmap bmp = new(form.Width, form.Height, PixelFormat.Format32bppArgb);
        form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
        bmp.Save(path, ImageFormat.Png);
    }
}
