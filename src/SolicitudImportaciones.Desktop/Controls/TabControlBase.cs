using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Clase base para todos los módulos de navegación con control seguro de tareas asíncronas y permisos.</summary>
public abstract class TabControlBase : UserControl
{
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

    protected void SetStatus(string message) => StatusChanged?.Invoke(message);

    /// <summary>Ejecuta una operación asíncrona desde eventos WinForms evitando <c>async void</c>.</summary>
    protected void RunSafe(Func<Task> action, Control? triggerControl = null)
    {
        _ = RunSafeInternalAsync(action, triggerControl);
    }

    private async Task RunSafeInternalAsync(Func<Task> action, Control? triggerControl)
    {
        if (triggerControl is not null)
        {
            triggerControl.Enabled = false;
        }

        Cursor? prevCursor = Cursor;
        Cursor = Cursors.WaitCursor;
        try
        {
            await action();
        }
        catch (UnauthorizedAccessException ex)
        {
            MessageBox.Show(this, ex.Message, "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(this, ex.Message, "Validación de Datos", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, ex.Message, "Operación No Permitida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Error en módulo {GetType().Name}", ex);
            MessageBox.Show(this, $"Ocurrió un error inesperado:\n{ex.Message}", "Error del Sistema", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed)
            {
                Cursor = prevCursor ?? Cursors.Default;
                if (triggerControl is not null && !triggerControl.IsDisposed)
                {
                    triggerControl.Enabled = true;
                }
            }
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
            ToolTipControl.Dispose();
        }

        base.Dispose(disposing);
    }
}
