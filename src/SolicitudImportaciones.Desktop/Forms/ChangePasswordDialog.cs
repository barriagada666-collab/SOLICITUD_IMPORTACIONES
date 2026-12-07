using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Diálogo seguro para cambiar la contraseña del usuario autenticado.</summary>
public sealed class ChangePasswordDialog : Form
{
    private readonly AuthSessionService _session;
    private readonly ToolTip _tip = new();
    private readonly TextBox _txtActual;
    private readonly TextBox _txtNueva;
    private readonly TextBox _txtConfirm;
    private readonly Label _lblError;
    private readonly Button _btnSave;
    private readonly Button _btnCancel;

    public ChangePasswordDialog(AuthSessionService session, bool forced = false)
    {
        _session = session;
        Text = forced ? "Cambio Obligatorio de Contraseña" : "Cambiar Contraseña";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(456, 336);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        Label lblInfo = new()
        {
            Text = forced
                ? "Por seguridad, debe definir una nueva contraseña personal (mín. 8 caracteres, letras y números)."
                : "Defina una nueva contraseña (mín. 8 caracteres con letras y dígitos).",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.SidebarDark,
            Location = new Point(20, 14),
            Size = new Size(400, 34)
        };

        Label l1 = new() { Text = "Contraseña Actual :", Font = AppTheme.FontBodyBold, Location = new Point(20, 56), AutoSize = true };
        _txtActual = AppTheme.CreateTextBox(400); _txtActual.Location = new Point(20, 78); _txtActual.UseSystemPasswordChar = true;

        Label l2 = new() { Text = "Nueva Contraseña :", Font = AppTheme.FontBodyBold, Location = new Point(20, 110), AutoSize = true };
        _txtNueva = AppTheme.CreateTextBox(400); _txtNueva.Location = new Point(20, 132); _txtNueva.UseSystemPasswordChar = true;

        Label l3 = new() { Text = "Confirmar Nueva Contraseña :", Font = AppTheme.FontBodyBold, Location = new Point(20, 164), AutoSize = true };
        _txtConfirm = AppTheme.CreateTextBox(400); _txtConfirm.Location = new Point(20, 186); _txtConfirm.UseSystemPasswordChar = true;

        _lblError = new Label { Font = AppTheme.FontSmallBold, ForeColor = AppTheme.AccentRed, Location = new Point(20, 214), Size = new Size(400, 34) };

        FlowLayoutPanel bar = new()
        {
            Location = new Point(20, 252),
            Size = new Size(400, 42),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        _btnSave = AppTheme.CreateButton("Guardar", IconKind.Save, ButtonVariant.Success, OnSaveClick, "Actualizar contraseña", _tip);
        _btnCancel = AppTheme.CreateButton("Cancelar", IconKind.Close, ButtonVariant.Secondary, (_, _) => { DialogResult = DialogResult.Cancel; Close(); }, "Cancelar", _tip);
        bar.Controls.AddRange([_btnSave, _btnCancel]);

        Controls.AddRange([lblInfo, l1, _txtActual, l2, _txtNueva, l3, _txtConfirm, _lblError, bar]);
        AcceptButton = _btnSave;
        CancelButton = _btnCancel;

        ContextMenuHelper.AttachContainerMenu(
            this,
            this,
            "Seguridad — Cambio de Contraseña",
            () => _session.CurrentUsername,
            () =>
            [
                ("Usuario Actual", _session.CurrentUsername),
                ("Perfil RBAC", _session.CurrentUser?.NombrePerfil ?? "—"),
                ("Política", "Mínimo 8 caracteres, letras y dígitos (PBKDF2-HMAC-SHA256)"),
                ("Estado", string.IsNullOrWhiteSpace(_lblError.Text) ? "Listo" : _lblError.Text)
            ],
            null,
            new ContextMenuEntry("Guardar Nueva Contraseña", IconKind.Save, () => _ = ExecuteChangeAsync()));
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        _ = ExecuteChangeAsync();
    }

    private async Task ExecuteChangeAsync()
    {
        _btnSave.Enabled = false;
        _lblError.Text = string.Empty;
        try
        {
            string actual = _txtActual.Text;
            string nueva = _txtNueva.Text;
            string confirm = _txtConfirm.Text;
            await Task.Run(() => _session.ChangeOwnPasswordAsync(actual, nueva, confirm));
            MessageBox.Show(this, "Contraseña actualizada correctamente.", "Seguridad", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            AppLogger.Warn($"Error al cambiar contraseña de '{_session.CurrentUsername}': {ex.Message}");
            _lblError.Text = ex.Message;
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
