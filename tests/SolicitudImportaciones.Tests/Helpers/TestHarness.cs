using System.Runtime.ExceptionServices;
using Microsoft.Data.Sqlite;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Infrastructure.Configuration;
using SolicitudImportaciones.Infrastructure.Export;
using SolicitudImportaciones.Infrastructure.Import;
using SolicitudImportaciones.Infrastructure.Migration;
using SolicitudImportaciones.Infrastructure.Persistence;

namespace SolicitudImportaciones.Tests.Helpers;

internal sealed class TestAppContext : IDisposable
{
    public string TempDirectory { get; }
    public string SettingsPath { get; }
    public string DatabasePath { get; }
    public AppSettingsStore SettingsStore { get; }
    public AppSettings Settings { get; }
    public SqliteImportacionesRepository Repository { get; }
    public AuthSessionService Session { get; }
    public ImportacionesAppService App { get; }
    public ISapConnectorService SapConnector { get; }

    private TestAppContext(string tempDirectory)
    {
        TempDirectory = tempDirectory;
        Directory.CreateDirectory(tempDirectory);
        SettingsPath = Path.Combine(tempDirectory, "settings.json");
        DatabasePath = Path.Combine(tempDirectory, "panol_test.db");

        SettingsStore = new AppSettingsStore(SettingsPath);
        Settings = new AppSettings
        {
            DatabasePath = DatabasePath,
            CarpetaExportacion = tempDirectory,
            UltimaCarpetaSap = tempDirectory,
            UltimoMdbPath = Path.Combine(tempDirectory, "BDPañol.mdb"),
            UltimaPlanta = "PE",
            UltimoUsuario = "barriagada"
        };
        SettingsStore.Save(Settings);

        Repository = new SqliteImportacionesRepository(DatabasePath);
        Session = new AuthSessionService(Repository);
        MdbMigrationService mdb = new(Repository);
        SapStockExcelReader sap = new();
        ClosedXmlExportService exp = new();
        SapConnector = new SapGuiConnectorService();
        App = new ImportacionesAppService(Repository, Repository, Session, mdb, sap, exp);
    }

    public static async Task<TestAppContext> CreateAsync(bool loginAdmin = true)
    {
        string dir = Path.Combine(Path.GetTempPath(), "SolImpTests", Guid.NewGuid().ToString("N"));
        TestAppContext ctx = new(dir);
        await ctx.App.InitializeDatabaseAsync();
        if (loginAdmin)
        {
            LoginResult res = await ctx.Session.LoginAsync("barriagada", "Cambias0");
            if (!res.Success)
            {
                throw new InvalidOperationException($"Error al autenticar usuario admin en test: {res.Message}");
            }
        }

        return ctx;
    }

    public static Task RunOnStaAsync(Func<Task> action)
    {
        TaskCompletionSource tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ExceptionDispatchInfo? captured = null;

        Thread sta = new(() =>
        {
            WindowsFormsSynchronizationContext sync = new();
            SynchronizationContext.SetSynchronizationContext(sync);
            using ApplicationContext appCtx = new();

            async Task ExecuteAsync()
            {
                await Task.Yield();
                try
                {
                    await action();
                }
                catch (Exception ex)
                {
                    captured = ExceptionDispatchInfo.Capture(ex);
                }
                finally
                {
                    appCtx.ExitThread();
                }
            }

            Task execution = ExecuteAsync();
            System.Windows.Forms.Application.Run(appCtx);
            execution.GetAwaiter().GetResult();

            if (captured is not null)
            {
                tcs.SetException(captured.SourceException);
            }
            else
            {
                tcs.SetResult();
            }
        });

        sta.SetApartmentState(ApartmentState.STA);
        sta.IsBackground = true;
        sta.Start();
        return tcs.Task;
    }

    public void Dispose()
    {
        Repository.Dispose();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(TempDirectory))
        {
            try
            {
                Directory.Delete(TempDirectory, recursive: true);
            }
            catch
            {
                // Ignora bloqueos transitorios de handles SO en teardown
            }
        }
    }
}
