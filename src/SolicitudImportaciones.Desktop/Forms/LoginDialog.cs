using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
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

    private readonly TextBox _txtUser;
    private readonly TextBox _txtPass;
    private readonly Label _lblError;
    private readonly Label _lblDbInfo;
    private readonly Button _btnLogin;
    private readonly Button _btnDbConfig;
    private readonly Button _btnCancel;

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
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(510, 400);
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
            Font = new Font("Segoe UI", 13.5F, FontStyle.Bold),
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
        _txtUser = AppTheme.CreateTextBox(390, "Ej: barriagada");
        _txtUser.Location = new Point(26, 42);
        _txtUser.Text = string.IsNullOrWhiteSpace(settings.UltimoUsuario) ? "barriagada" : settings.UltimoUsuario;

        Label lblP = new() { Text = "Contraseña :", Font = AppTheme.FontBodyBold, Location = new Point(26, 78), AutoSize = true };
        _txtPass = AppTheme.CreateTextBox(390, "Ingrese su contraseña");
        _txtPass.Location = new Point(26, 102);
        _txtPass.UseSystemPasswordChar = true;

        _lblDbInfo = new Label
        {
            Text = $"BD: {Path.GetFileName(settings.DatabasePath)} ({(_settingsStore.IsPortableMode ? "Portable" : "Local/Red")})",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(26, 136),
            Size = new Size(390, 20)
        };

        _lblError = new Label
        {
            Text = string.Empty,
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.AccentRed,
            Location = new Point(26, 160),
            Size = new Size(390, 34)
        };

        FlowLayoutPanel actions = new()
        {
            Location = new Point(26, 202),
            Size = new Size(446, 44),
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
        _btnLogin.Enabled = false;
        _lblError.Text = string.Empty;
        try
        {
            LoginResult res = await _session.LoginAsync(_txtUser.Text, _txtPass.Text);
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
            _lblError.Text = $"Error al iniciar sesión: {ex.Message}";
        }
        finally
        {
            if (!IsDisposed)
            {
                _btnLogin.Enabled = true;
            }
        }
    }

    private void OnConfigDbClick(object? sender, EventArgs e)
    {
        using ConfiguracionDbDialog dlg = new(_settingsStore, _settings, null, _onDatabasePathChanged);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _lblDbInfo.Text = $"BD: {Path.GetFileName(_settings.DatabasePath)} ({(_settingsStore.IsPortableMode ? "Portable" : "Local/Red")})";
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
