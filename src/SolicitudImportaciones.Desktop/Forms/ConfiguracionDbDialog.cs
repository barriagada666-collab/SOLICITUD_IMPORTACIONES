using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Configuración, prueba de conectividad y respaldo de base de datos SQLite WAL v3.</summary>
public sealed class ConfiguracionDbDialog : Form
{
    private readonly IAppSettingsStore _settingsStore;
    private readonly AppSettings _settings;
    private readonly ImportacionesAppService? _appService;
    private readonly Func<string, Task>? _onDatabasePathChanged;
    private readonly ToolTip _tip = new();

    private readonly TextBox _txtDbPath;
    private readonly TextBox _txtLog;
    private readonly Button _btnBrowse;
    private readonly Button _btnTest;
    private readonly Button _btnBackup;
    private readonly Button _btnSave;
    private readonly Button _btnClose;

    public ConfiguracionDbDialog(
        IAppSettingsStore settingsStore,
        AppSettings settings,
        ImportacionesAppService? appService,
        Func<string, Task>? onDatabasePathChanged = null)
    {
        _settingsStore = settingsStore;
        _settings = settings;
        _appService = appService;
        _onDatabasePathChanged = onDatabasePathChanged;

        Text = "Configuración de Base de Datos (SQLite WAL v3)";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(640, 400);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        Label lblModo = new()
        {
            Text = $"Modo de ejecución: {(_settingsStore.IsPortableMode ? "PORTABLE (portable.flag activo)" : "INSTALADO (%LocalAppData%)")}",
            Font = AppTheme.FontBodyBold,
            ForeColor = AppTheme.SidebarDark,
            Location = new Point(18, 16),
            AutoSize = true
        };

        Label lblDb = new()
        {
            Text = "Ruta archivo SQLite (.db) — Local o carpeta compartida UNC :",
            Font = AppTheme.FontBody,
            Location = new Point(18, 46),
            AutoSize = true
        };

        _txtDbPath = AppTheme.CreateTextBox(486, @"C:\...\solicitud_importaciones.db");
        _txtDbPath.Location = new Point(18, 70);
        _txtDbPath.Text = _settings.DatabasePath;

        _btnBrowse = AppTheme.CreateButton("Examinar", IconKind.Folder, ButtonVariant.Secondary, OnBrowseClick, "Seleccionar o crear archivo SQLite (.db)", _tip, width: 102, height: 29);
        _btnBrowse.Location = new Point(512, 68);

        _txtLog = new TextBox
        {
            Location = new Point(18, 112),
            Size = new Size(596, 178),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = AppTheme.FontMono,
            BackColor = Color.White,
            Text = $"Configuración: {_settingsStore.SettingsFilePath}{Environment.NewLine}Base activa: {_settings.DatabasePath}"
        };

        FlowLayoutPanel bar = new()
        {
            Location = new Point(18, 304),
            Size = new Size(596, 44),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };

        _btnClose = AppTheme.CreateButton("Cerrar", IconKind.Close, ButtonVariant.Secondary, (_, _) => { DialogResult = DialogResult.Cancel; Close(); }, "Cerrar sin cambios", _tip);
        _btnSave = AppTheme.CreateButton("Guardar y Aplicar", IconKind.Save, ButtonVariant.Success, OnSaveClick, "Guardar configuración y reconectar base SQLite", _tip);
        _btnBackup = AppTheme.CreateButton("Respaldar BD", IconKind.Import, ButtonVariant.Gold, OnBackupClick, "Crear copia de seguridad consistente SQLite", _tip);
        _btnBackup.Enabled = _appService is not null;
        _btnTest = AppTheme.CreateButton("Probar Ruta", IconKind.Check, ButtonVariant.Primary, OnTestClick, "Verificar integridad WAL v3 y accesibilidad", _tip);

        bar.Controls.AddRange([_btnClose, _btnSave, _btnBackup, _btnTest]);
        Controls.AddRange([lblModo, lblDb, _txtDbPath, _btnBrowse, _txtLog, bar]);

        ContextMenuHelper.AttachContainerMenu(
            this,
            this,
            "Configuración Base SQLite WAL v3",
            () => Path.GetFileName(_txtDbPath.Text.Trim()),
            () =>
            [
                ("Modo Ejecución", _settingsStore.IsPortableMode ? "PORTABLE" : "INSTALADO"),
                ("Archivo Settings", _settingsStore.SettingsFilePath),
                ("Ruta Base SQLite", _txtDbPath.Text.Trim()),
                ("Resultado Diagnóstico", _txtLog.Text)
            ],
            null,
            new ContextMenuEntry("Examinar Archivo...", IconKind.Folder, () => OnBrowseClick(null, EventArgs.Empty)),
            new ContextMenuEntry("Probar Ruta y WAL", IconKind.Check, () => OnTestClick(null, EventArgs.Empty)),
            new ContextMenuEntry("Respaldar BD...", IconKind.Import, () => OnBackupClick(null, EventArgs.Empty), () => _appService is not null),
            new ContextMenuEntry("Guardar y Aplicar", IconKind.Save, () => OnSaveClick(null, EventArgs.Empty)));
    }

    private void OnBrowseClick(object? sender, EventArgs e)
    {
        using SaveFileDialog sfd = new()
        {
            Title = "Seleccionar o crear base de datos SQLite",
            Filter = "Base SQLite (*.db;*.sqlite)|*.db;*.sqlite|Todos (*.*)|*.*",
            CheckFileExists = false,
            FileName = string.IsNullOrWhiteSpace(_txtDbPath.Text) ? "solicitud_importaciones.db" : Path.GetFileName(_txtDbPath.Text)
        };
        if (sfd.ShowDialog(this) == DialogResult.OK)
        {
            _txtDbPath.Text = sfd.FileName;
        }
    }

    private void OnTestClick(object? sender, EventArgs e)
    {
        DatabaseProbeResult res = SettingsDiagnosticsService.ValidateSqliteTargetPath(_txtDbPath.Text);
        List<string> lines = [res.Summary];
        lines.AddRange(res.Checks.Select(c => $"[OK] {c}"));
        lines.AddRange(res.Errors.Select(err => $"[ERROR] {err}"));

        if (res.Ok && _appService is not null && string.Equals(Path.GetFullPath(_txtDbPath.Text), Path.GetFullPath(_settings.DatabasePath), StringComparison.OrdinalIgnoreCase))
        {
            _ = AppendLiveWalDiagnosticsAsync(lines);
        }
        else
        {
            _txtLog.Text = string.Join(Environment.NewLine, lines);
        }
    }

    private async Task AppendLiveWalDiagnosticsAsync(List<string> lines)
    {
        if (_appService is null) return;
        try
        {
            string mode = await _appService.GetJournalModeAsync();
            string chk = await _appService.QuickCheckAsync();
            lines.Add($"[WAL] PRAGMA journal_mode = {mode}");
            lines.Add($"[WAL] PRAGMA quick_check = {chk}");
        }
        catch (Exception ex)
        {
            lines.Add($"[ERROR] Diagnóstico activo: {ex.Message}");
        }

        if (!IsDisposed)
        {
            _txtLog.Text = string.Join(Environment.NewLine, lines);
        }
    }

    private void OnBackupClick(object? sender, EventArgs e)
    {
        if (_appService is null) return;
        using SaveFileDialog sfd = new()
        {
            Title = "Guardar respaldo de base de datos SQLite",
            Filter = "Respaldo SQLite (*.db)|*.db",
            FileName = $"BKP_SolicitudImportaciones_{DateTime.Now:yyyyMMdd_HHmm}.db"
        };
        if (sfd.ShowDialog(this) == DialogResult.OK)
        {
            _ = ExecuteBackupAsync(sfd.FileName);
        }
    }

    private async Task ExecuteBackupAsync(string dest)
    {
        if (_appService is null) return;
        try
        {
            await _appService.BackupDatabaseAsync(dest);
            _txtLog.Text = $"Respaldo generado correctamente en:{Environment.NewLine}{dest}";
        }
        catch (Exception ex)
        {
            _txtLog.Text = $"Error al respaldar: {ex.Message}";
        }
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        DatabaseProbeResult res = SettingsDiagnosticsService.ValidateSqliteTargetPath(_txtDbPath.Text);
        if (!res.Ok)
        {
            _txtLog.Text = string.Join(Environment.NewLine, res.Errors);
            return;
        }

        _ = ExecuteSaveAsync(Path.GetFullPath(_txtDbPath.Text.Trim()));
    }

    private async Task ExecuteSaveAsync(string newPath)
    {
        _btnSave.Enabled = false;
        try
        {
            _settings.DatabasePath = newPath;
            _settingsStore.Save(_settings);
            if (_onDatabasePathChanged is not null)
            {
                await _onDatabasePathChanged(newPath);
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            _txtLog.Text = $"Error al guardar configuración: {ex.Message}";
        }
        finally
        {
            if (!IsDisposed) _btnSave.Enabled = true;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
