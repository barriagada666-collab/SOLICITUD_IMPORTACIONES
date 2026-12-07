using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Infrastructure.Diagnostics;
using SolicitudImportaciones.Infrastructure.Persistence;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Inicio de sesión corporativo con selector de base SQLite WAL v3.</summary>
public sealed class LoginDialog : Form
{
    private readonly AuthSessionService _session;
    private readonly IAppSettingsStore _settingsStore;
    private readonly AppSettings _settings;
    private readonly Func<string, Task> _onDatabasePathChanged;
    private readonly ToolTip _tip = new();
    private readonly Font _titleFont = new("Segoe UI", 13.5F, FontStyle.Bold);

    private readonly TextBox _txtUser;
    private readonly TextBox _txtPass;
    private readonly Label _lblError;
    private readonly Label _lblDbInfo;
    private readonly Button _btnLogin;
    private readonly Button _btnDbConfig;
    private readonly Button _btnCancel;

    public bool DatabaseReloadRequested { get; private set; }

    public LoginDialog(
        AuthSessionService session,
        IAppSettingsStore settingsStore,
        AppSettings settings,
        Func<string, Task> onDatabasePathChanged)
    {
        _session = session;
        _settingsStore = settingsStore;
        _settings = settings;
        _onDatabasePathChanged = onDatabasePathChanged;

        Text = "Solicitud de Importaciones — Iniciar Sesión";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(540, 415);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        Panel banner = new()
        {
            Dock = DockStyle.Top,
            Height = 96,
            BackColor = AppTheme.HeaderDark,
            Padding = new Padding(18, 14, 18, 12)
        };

        PictureBox emblem = new()
        {
            Size = new Size(56, 56),
            Location = new Point(18, 18),
            SizeMode = PictureBoxSizeMode.Zoom,
            Image = AppTheme.LoadEmbeddedImage("app_logo.png")
        };

        Label lblHdr = new()
        {
            Text = "Solicitud de Importaciones",
            Font = _titleFont,
            ForeColor = Color.White,
            Location = new Point(88, 18),
            AutoSize = true
        };

        Label lblSub = new()
        {
            Text = "Cambiaso Hnos. S.A.C. · SQLite WAL v3 (.NET 11)",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.AccentGold,
            Location = new Point(88, 48),
            AutoSize = true
        };

        banner.Controls.AddRange([emblem, lblHdr, lblSub]);

        Panel body = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(26, 18, 26, 16)
        };

        Label lblU = new() { Text = "Usuario :", Font = AppTheme.FontBodyBold, Location = new Point(26, 18), AutoSize = true };
        _txtUser = AppTheme.CreateTextBox(454, "Ej: barriagada");
        _txtUser.Location = new Point(26, 42);
        _txtUser.Text = string.IsNullOrWhiteSpace(settings.UltimoUsuario) ? "barriagada" : settings.UltimoUsuario;

        Label lblP = new() { Text = "Contraseña :", Font = AppTheme.FontBodyBold, Location = new Point(26, 78), AutoSize = true };
        _txtPass = AppTheme.CreateTextBox(454, "Ingrese su contraseña");
        _txtPass.Location = new Point(26, 102);
        _txtPass.UseSystemPasswordChar = true;

        _lblDbInfo = new Label
        {
            Text = $"BD: {Path.GetFileName(settings.DatabasePath)} ({(_settingsStore.IsPortableMode ? "Portable" : "Local/Red")})",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(26, 136),
            Size = new Size(454, 20)
        };

        _lblError = new Label
        {
            Text = string.Empty,
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.AccentRed,
            Location = new Point(26, 160),
            Size = new Size(454, 34)
        };

        FlowLayoutPanel actions = new()
        {
            Location = new Point(26, 206),
            Size = new Size(462, 46),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };

        _btnLogin = AppTheme.CreateButton("Ingresar", IconKind.Key, ButtonVariant.Primary, OnLoginClick, "Autenticar e ingresar al sistema", _tip);
        _btnCancel = AppTheme.CreateButton("Salir", IconKind.Close, ButtonVariant.Secondary, (_, _) => { DialogResult = DialogResult.Cancel; Close(); }, "Cerrar la aplicación", _tip);
        _btnDbConfig = AppTheme.CreateButton("Base de Datos", IconKind.Database, ButtonVariant.Gold, OnConfigDbClick, "Cambiar ruta de SQLite WAL v3", _tip);

        actions.Controls.AddRange([_btnLogin, _btnCancel, _btnDbConfig]);
        body.Controls.AddRange([lblU, _txtUser, lblP, _txtPass, _lblDbInfo, _lblError, actions]);

        Controls.Add(body);
        Controls.Add(banner);

        AcceptButton = _btnLogin;
        CancelButton = _btnCancel;

        ContextMenuHelper.AttachContainerMenu(
            this,
            this,
            "Inicio de Sesión — Solicitud de Importaciones",
            () => Path.GetFileName(_settings.DatabasePath),
            () =>
            [
                ("Usuario", _txtUser.Text.Trim()),
                ("Modo Ejecución", _settingsStore.IsPortableMode ? "Portable" : "Instalado"),
                ("Base de Datos Activa", _settings.DatabasePath),
                ("Archivo Settings", _settingsStore.SettingsFilePath)
            ],
            null,
            new ContextMenuEntry("Ingresar al Sistema", IconKind.Key, () => _ = ExecuteLoginAsync()),
            new ContextMenuEntry("Configurar Base de Datos...", IconKind.Database, () => OnConfigDbClick(null, EventArgs.Empty)));
    }

    private void OnLoginClick(object? sender, EventArgs e)
    {
        _ = ExecuteLoginAsync();
    }

    private async Task ExecuteLoginAsync()
    {
        if (!_btnLogin.Enabled) return;
        _btnLogin.Enabled = false;
        _btnDbConfig.Enabled = false;
        _lblError.Text = string.Empty;
        try
        {
            string user = _txtUser.Text;
            string pass = _txtPass.Text;
            LoginResult res = await Task.Run(() => _session.LoginAsync(user, pass));
            if (!res.Success)
            {
                _lblError.Text = res.Message;
                _txtPass.SelectAll();
                _txtPass.Focus();
                return;
            }

            _settings.UltimoUsuario = _txtUser.Text.Trim();
            _settingsStore.Save(_settings);

            if (res.RequiresPasswordChange)
            {
                using ChangePasswordDialog chg = new(_session, forced: true);
                if (chg.ShowDialog(this) != DialogResult.OK)
                {
                    _session.Logout();
                    _lblError.Text = "Debe actualizar su contraseña inicial para continuar.";
                    return;
                }
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Error al iniciar sesión para '{_txtUser.Text.Trim()}'", ex);
            _lblError.Text = $"Error al iniciar sesión: {ex.Message}";
        }
        finally
        {
            if (!IsDisposed)
            {
                _btnLogin.Enabled = true;
                _btnDbConfig.Enabled = true;
            }
        }
    }

    private void OnConfigDbClick(object? sender, EventArgs e)
    {
        string prevPath = _settings.DatabasePath;
        using ConfiguracionDbDialog dlg = new(_settingsStore, _settings, null, _onDatabasePathChanged);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            if (!string.Equals(prevPath, _settings.DatabasePath, StringComparison.OrdinalIgnoreCase))
            {
                DatabaseReloadRequested = true;
                DialogResult = DialogResult.Retry;
                Close();
                return;
            }

            _lblDbInfo.Text = $"BD: {Path.GetFileName(_settings.DatabasePath)} ({(_settingsStore.IsPortableMode ? "Portable" : "Local/Red")})";
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _tip.Dispose();
        }

        base.Dispose(disposing);
    }
}
