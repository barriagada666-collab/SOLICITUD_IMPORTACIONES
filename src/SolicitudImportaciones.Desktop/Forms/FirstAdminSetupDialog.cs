using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Infrastructure.Diagnostics;
using SolicitudImportaciones.Infrastructure.Persistence;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Asistente de alta del primer administrador sin credenciales predeterminadas.</summary>
public sealed class FirstAdminSetupDialog : Form
{
    private readonly SqliteImportacionesRepository _repository;
    private readonly ToolTip _tip = new();
    private readonly TextBox _txtUsername;
    private readonly TextBox _txtFullName;
    private readonly TextBox _txtPassword;
    private readonly TextBox _txtConfirmPassword;
    private readonly Label _lblError;
    private readonly Button _btnCreate;

    public string CreatedUsername { get; private set; } = string.Empty;

    public FirstAdminSetupDialog(SqliteImportacionesRepository repository)
    {
        _repository = repository;
        Text = "Configuración inicial del administrador";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(540, 476);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        Label title = new()
        {
            Text = "Crear administrador inicial",
            Font = AppTheme.FontTitle,
            ForeColor = AppTheme.SidebarDark,
            Location = new Point(24, 20),
            AutoSize = true
        };
        Label info = new()
        {
            Text = "Esta base de datos aún no tiene usuarios. Elija una cuenta y una contraseña personal; no se configura ninguna clave predeterminada.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Location = new Point(24, 58),
            Size = new Size(488, 42)
        };

        Label userLabel = MakeLabel("Usuario", 24, 112);
        _txtUsername = AppTheme.CreateTextBox(488, "3 a 64 caracteres");
        _txtUsername.Location = new Point(24, 134);

        Label nameLabel = MakeLabel("Nombre completo", 24, 174);
        _txtFullName = AppTheme.CreateTextBox(488, "Nombre de la persona responsable");
        _txtFullName.Location = new Point(24, 196);

        Label passwordLabel = MakeLabel("Contraseña (mínimo 8 caracteres, letras y números)", 24, 236);
        _txtPassword = AppTheme.CreateTextBox(488, "Contraseña personal");
        _txtPassword.Location = new Point(24, 258);
        _txtPassword.UseSystemPasswordChar = true;

        Label confirmLabel = MakeLabel("Confirmar contraseña", 24, 298);
        _txtConfirmPassword = AppTheme.CreateTextBox(488, "Repita la contraseña");
        _txtConfirmPassword.Location = new Point(24, 320);
        _txtConfirmPassword.UseSystemPasswordChar = true;

        _lblError = new Label
        {
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.AccentRed,
            Location = new Point(24, 358),
            Size = new Size(488, 34),
            AutoEllipsis = true
        };

        _btnCreate = AppTheme.CreateButton(
            "Crear Administrador",
            IconKind.Save,
            ButtonVariant.Success,
            OnCreateClick,
            "Crear el primer usuario con perfil Administrador",
            _tip);
        _btnCreate.Location = new Point(252, 412);
        Button btnCancel = AppTheme.CreateButton(
            "Salir",
            IconKind.Close,
            ButtonVariant.Secondary,
            (_, _) => { DialogResult = DialogResult.Cancel; Close(); },
            "Salir sin crear usuarios",
            _tip);
        btnCancel.Location = new Point(430, 412);

        Controls.AddRange([title, info, userLabel, _txtUsername, nameLabel, _txtFullName, passwordLabel, _txtPassword, confirmLabel, _txtConfirmPassword, _lblError, _btnCreate, btnCancel]);
        AcceptButton = _btnCreate;
        CancelButton = btnCancel;

        ContextMenuHelper.AttachContainerMenu(
            this,
            this,
            "Alta inicial segura del administrador",
            () => "Configuración inicial",
            () =>
            [
                ("Base de Datos", Path.GetFileName(_repository.DatabasePath)),
                ("Usuarios existentes", "Ninguno; la creación se valida transaccionalmente")
            ]);
    }

    private static Label MakeLabel(string text, int x, int y) => new()
    {
        Text = text,
        Font = AppTheme.FontBodyBold,
        Location = new Point(x, y),
        AutoSize = true
    };

    private void OnCreateClick(object? sender, EventArgs e) => _ = CreateInitialAdminAsync();

    private async Task CreateInitialAdminAsync()
    {
        if (!_btnCreate.Enabled)
        {
            return;
        }

        _btnCreate.Enabled = false;
        _lblError.Text = string.Empty;
        try
        {
            if (!string.Equals(_txtPassword.Text, _txtConfirmPassword.Text, StringComparison.Ordinal))
            {
                throw new ArgumentException("La confirmación no coincide con la contraseña.");
            }

            Usuario admin = await _repository.CreateInitialAdminAsync(_txtUsername.Text, _txtFullName.Text, _txtPassword.Text);
            CreatedUsername = admin.NombreUsuario;
            ClearPasswordFields();
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            AppLogger.Warn("No se pudo completar el alta del administrador inicial.");
            _lblError.Text = ex.Message;
            _txtPassword.Clear();
            _txtConfirmPassword.Clear();
            _txtPassword.Focus();
        }
        finally
        {
            if (!IsDisposed)
            {
                _btnCreate.Enabled = true;
            }
        }
    }

    private void ClearPasswordFields()
    {
        _txtPassword.Clear();
        _txtConfirmPassword.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ClearPasswordFields();
            _tip.Dispose();
        }

        base.Dispose(disposing);
    }
}
