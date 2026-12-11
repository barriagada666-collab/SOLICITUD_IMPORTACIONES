using System.Diagnostics;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Clase base para todos los módulos de navegación con control seguro de tareas asíncronas y permisos.</summary>
public abstract class TabControlBase : UserControl
{
    private readonly List<System.Windows.Forms.Timer> _managedTimers = [];
    private int _busyDepth;
    private Cursor? _savedCursor;

    protected ToolTip ToolTipControl { get; } = new();

    protected TabControlBase()
    {
        Dock = DockStyle.Fill;
        BackColor = AppTheme.CanvasLight;
        Padding = new Padding(12);
    }

    public event Action<string>? StatusChanged;

    public abstract Task ActivateAsync();

    public virtual void RefreshPermissions()
    {
    }

    /// <summary>Permite confirmar si es seguro abandonar o cerrar el módulo cuando hay cambios pendientes.</summary>
    public virtual bool CanLeaveTab() => true;

    protected bool ShouldPromptInteractiveDirty()
    {
        if (!Environment.UserInteractive || IsDisposed) return false;
        Form? host = FindForm();
        return host is not null && host.Visible && host.ShowInTaskbar && host.Opacity > 0.05;
    }

    protected void SetStatus(string message) => StatusChanged?.Invoke(message);

    /// <summary>Crea un temporizador debounce con disposición automática garantizada al destruir la pestaña.</summary>
    protected System.Windows.Forms.Timer CreateDebounceTimer(int intervalMs, Action onElapsed)
    {
        System.Windows.Forms.Timer timer = new() { Interval = intervalMs };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!IsDisposed)
            {
                onElapsed();
            }
        };
        _managedTimers.Add(timer);
        return timer;
    }

    /// <summary>Ejecuta una operación asíncrona desde eventos WinForms evitando <c>async void</c> y reentrancia.</summary>
    protected void RunSafe(Func<Task> action, Control? triggerControl = null)
    {
        _ = RunSafeInternalAsync(action, triggerControl, triggerItem: null);
    }

    /// <summary>Ejecuta una operación asíncrona disparada por un menú o ítem de barra.</summary>
    protected void RunSafe(Func<Task> action, ToolStripItem triggerItem)
    {
        _ = RunSafeInternalAsync(action, triggerControl: null, triggerItem);
    }

    private async Task RunSafeInternalAsync(Func<Task> action, Control? triggerControl, ToolStripItem? triggerItem)
    {
        if (triggerControl is not null && !triggerControl.Enabled) return;
        if (triggerItem is not null && !triggerItem.Enabled) return;

        if (triggerControl is not null) triggerControl.Enabled = false;
        if (triggerItem is not null) triggerItem.Enabled = false;

        if (_busyDepth == 0)
        {
            _savedCursor = Cursor;
            Cursor = Cursors.WaitCursor;
        }

        _busyDepth++;
        try
        {
            await action();
        }
        catch (UnauthorizedAccessException ex)
        {
            AppLogger.Warn(GetType().Name, "RunSafe", $"Acceso restringido: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (ArgumentException ex)
        {
            AppLogger.Warn(GetType().Name, "RunSafe", $"Validación de datos: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Validación de Datos", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (InvalidOperationException ex)
        {
            AppLogger.Warn(GetType().Name, "RunSafe", $"Operación no permitida: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Operación No Permitida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            string? errorLogPath = AppLogger.Error(GetType().Name, "RunSafe", "Error no controlado en el módulo.", ex);
            string logReference = errorLogPath is null
                ? "No se pudo guardar un registro detallado en Logs ni en su carpeta de respaldo."
                : $"Registro: {errorLogPath}";
            MessageBox.Show(this, $"Ocurrió un error inesperado:\n{ex.Message}\n\n{logReference}", "Error del Sistema", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _busyDepth = Math.Max(0, _busyDepth - 1);
            if (!IsDisposed)
            {
                if (_busyDepth == 0)
                {
                    Cursor = _savedCursor ?? Cursors.Default;
                    _savedCursor = null;
                }

                if (triggerControl is not null && !triggerControl.IsDisposed) triggerControl.Enabled = true;
                if (triggerItem is not null && !triggerItem.IsDisposed) triggerItem.Enabled = true;
            }
        }
    }

    protected static async Task<string?> ResolveSafeInitialDirectoryAsync(string? configuredDir)
    {
        if (string.IsNullOrWhiteSpace(configuredDir)) return null;
        try
        {
            using CancellationTokenSource cts = new(1200);
            bool exists = await Task.Run(() => Directory.Exists(configuredDir), cts.Token).WaitAsync(cts.Token);
            return exists ? configuredDir : null;
        }
        catch (OperationCanceledException)
        {
            AppLogger.Warn($"Tiempo de espera agotado verificando carpeta '{configuredDir}'.");
            return null;
        }
        catch (Exception ex)
        {
            AppLogger.Warn($"No se pudo acceder a carpeta de exportación '{configuredDir}': {ex.Message}");
            return null;
        }
    }

    protected async Task RunExportDialogAsync(
        string filter,
        string defaultExt,
        string suggestedFileName,
        AppSettings? settings,
        IAppSettingsStore? settingsStore,
        Func<string, Task> exportAsync)
    {
        string? initialDir = await ResolveSafeInitialDirectoryAsync(settings?.CarpetaExportacion);
        string cleanName = AppTheme.SanitizeFileName(Path.GetFileNameWithoutExtension(suggestedFileName), "Exportacion");
        string ext = defaultExt.TrimStart('.');

        using SaveFileDialog sfd = new()
        {
            Filter = filter,
            DefaultExt = ext,
            FileName = $"{cleanName}.{ext}"
        };
        if (!string.IsNullOrWhiteSpace(initialDir))
        {
            sfd.InitialDirectory = initialDir;
        }

        if (sfd.ShowDialog(this) != DialogResult.OK) return;

        if (settings is not null)
        {
            string? dir = Path.GetDirectoryName(sfd.FileName);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                settings.CarpetaExportacion = dir;
                if (settingsStore is not null)
                {
                    await Task.Run(() => settingsStore.Save(settings));
                }
            }
        }

        await exportAsync(sfd.FileName);
        SetStatus($"Archivo exportado: {sfd.FileName}");
        AppLogger.Info($"Exportación completada: {sfd.FileName}");

        if (MessageBox.Show(this, $"Archivo guardado en:\n{sfd.FileName}\n\n¿Desea abrirlo ahora?", "Exportación Exitosa", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            using Process? p = Process.Start(new ProcessStartInfo { FileName = sfd.FileName, UseShellExecute = true });
        }
    }

    protected static void EnsureAdminOrWarn(AuthSessionService session, Domain.Enums.PermisoSistema permiso, params Control[] controls)
    {
        bool allowed = session.HasPermission(permiso);
        foreach (Control c in controls)
        {
            c.Enabled = allowed;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (System.Windows.Forms.Timer timer in _managedTimers)
            {
                timer.Stop();
                timer.Dispose();
            }

            _managedTimers.Clear();
            ToolTipControl.Dispose();
        }

        base.Dispose(disposing);
    }
}
