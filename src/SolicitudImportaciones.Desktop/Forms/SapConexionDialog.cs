using System.Globalization;
using System.Text.RegularExpressions;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Configuración y diagnóstico de conexión SAP R/3 / ECC (p. ej. Produccion_PE 192.168.3.87 Inst. 01 PRD).</summary>
public sealed class SapConexionDialog : Form
{
    private readonly IAppSettingsStore _settingsStore;
    private readonly AppSettings _settings;
    private readonly ISapConnectorService _connector;
    private readonly bool _canSaveSettings;
    private readonly ToolTip _tip = new();

    private readonly TextBox _txtDesc;
    private readonly TextBox _txtServer;
    private readonly TextBox _txtInst;
    private readonly TextBox _txtSid;
    private readonly TextBox _txtMandante;
    private readonly TextBox _txtRouter;
    private readonly TextBox _txtUser;
    private readonly TextBox _txtPassword;
    private readonly TextBox _txtTrx;
    private readonly Label _lblDiag;

    private readonly Button _btnTest;
    private readonly Button _btnLaunch;
    private readonly Button _btnSave;
    private readonly Button _btnClose;

    public SapConexionDialog(IAppSettingsStore settingsStore, AppSettings settings, ISapConnectorService connector, bool canSaveSettings = true)
    {
        _settingsStore = settingsStore;
        _settings = settings;
        _connector = connector;
        _canSaveSettings = canSaveSettings;

        Text = "Conexión SAP PRD (SAP GUI / ZMM_PAP)";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(610, 510);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        SapConnectionSettings cfg = _settings.SapConfig;

        Panel top = AppTheme.CreateCard("PARÁMETROS DE CONEXIÓN AL SISTEMA SAP");
        top.Location = new Point(16, 12);
        top.Size = new Size(562, 315);

        TableLayoutPanel tbl = new() { Dock = DockStyle.Fill, ColumnCount = 4, Padding = new Padding(4, 24, 4, 4) };
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));

        _txtDesc = AppTheme.CreateTextBox(160); _txtDesc.Dock = DockStyle.Fill; _txtDesc.Text = cfg.Descripcion;
        _txtServer = AppTheme.CreateTextBox(160); _txtServer.Dock = DockStyle.Fill; _txtServer.Text = cfg.ServidorAplicacion;
        _txtInst = AppTheme.CreateTextBox(80); _txtInst.Dock = DockStyle.Fill; _txtInst.Text = cfg.NumeroInstancia;
        _txtSid = AppTheme.CreateTextBox(80); _txtSid.Dock = DockStyle.Fill; _txtSid.Text = cfg.IdSistema;
        _txtMandante = AppTheme.CreateTextBox(80); _txtMandante.Dock = DockStyle.Fill; _txtMandante.Text = cfg.Mandante;
        _txtRouter = AppTheme.CreateTextBox(160, "(opcional)"); _txtRouter.Dock = DockStyle.Fill; _txtRouter.Text = cfg.SapRouter;
        _txtUser = AppTheme.CreateTextBox(140); _txtUser.Dock = DockStyle.Fill; _txtUser.Text = cfg.UsuarioSap;
        _txtPassword = AppTheme.CreateTextBox(140, string.IsNullOrEmpty(cfg.PasswordEncryptedBase64) ? "Ingrese clave SAP..." : "(Clave DPAPI guardada — dejar vacía para conservar)");
        _txtPassword.Dock = DockStyle.Fill;
        _txtPassword.UseSystemPasswordChar = true;
        _txtTrx = AppTheme.CreateTextBox(120); _txtTrx.Dock = DockStyle.Fill; _txtTrx.Text = cfg.TransaccionStock;

        AddRow(tbl, 0, "Descripción :", _txtDesc, "ID Sistema :", _txtSid);
        AddRow(tbl, 1, "Servidor SAP :", _txtServer, "Instancia :", _txtInst);
        AddRow(tbl, 2, "Mandante :", _txtMandante, "Transacción :", _txtTrx);
        AddRow(tbl, 3, "SAProuter :", _txtRouter, "Usuario SAP :", _txtUser);

        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.Controls.Add(new Label { Text = "Clave SAP (DPAPI) :", Font = AppTheme.FontSmallBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 4);
        tbl.SetColumnSpan(_txtPassword, 3);
        tbl.Controls.Add(_txtPassword, 1, 4);

        Label lblInfoSec = new()
        {
            Text = "Nota: La clave SAP jamás se guarda en código ni en repositorio; se cifra localmente por usuario Windows mediante DPAPI.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.TextSecondary,
            Dock = DockStyle.Fill
        };
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.SetColumnSpan(lblInfoSec, 4);
        tbl.Controls.Add(lblInfoSec, 0, 5);

        top.Controls.Add(tbl);
        tbl.BringToFront();

        string? sapExe = _connector.FindSapShortcutExecutable();
        _lblDiag = new Label
        {
            Location = new Point(16, 336),
            Size = new Size(562, 56),
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.SidebarDark,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(8),
            Text = sapExe is not null
                ? $"Cliente SAP GUI detectado: {sapExe}\nPuerto TCP objetivo: {_txtServer.Text}:{cfg.PuertoDispatcher.ToString(CultureInfo.InvariantCulture)}"
                : $"SAP GUI no detectado localmente. Puede importar planillas P020 (.xls/.xlsx/.csv) directamente sin SAP GUI."
        };

        FlowLayoutPanel bar = new()
        {
            Location = new Point(16, 404),
            Size = new Size(562, 46),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        _btnClose = AppTheme.CreateButton("Cerrar", IconKind.Close, ButtonVariant.Secondary, (_, _) => Close(), "Cerrar configuración SAP", _tip);
        _btnSave = AppTheme.CreateButton("Guardar", IconKind.Save, ButtonVariant.Success, (_, _) => SaveConfig(showToast: true), "Guardar parámetros y clave cifrada DPAPI", _tip);
        _btnLaunch = AppTheme.CreateButton("Abrir SAP GUI", IconKind.Move, ButtonVariant.Gold, (_, _) => LaunchSap(), "Abrir transacción P020 / ZMM_PAP en SAP GUI", _tip);
        _btnTest = AppTheme.CreateButton("Probar TCP", IconKind.Audit, ButtonVariant.Primary, (_, _) => _ = AppTheme.RunDialogSafeAsync(this, nameof(SapConexionDialog), TestTcpAsync, _btnTest, _btnLaunch, _btnSave), "Verificar conectividad TCP hacia servidor SAP", _tip);
        bar.Controls.AddRange([_btnClose, _btnSave, _btnLaunch, _btnTest]);

        _btnSave.Enabled = _canSaveSettings;
        foreach (TextBox tb in new[] { _txtDesc, _txtServer, _txtInst, _txtSid, _txtMandante, _txtRouter, _txtUser, _txtPassword, _txtTrx })
        {
            tb.ReadOnly = !_canSaveSettings;
        }

        Controls.AddRange([top, _lblDiag, bar]);
        AcceptButton = _btnSave.Enabled ? _btnSave : _btnClose;
        CancelButton = _btnClose;

        ContextMenuHelper.AttachContainerMenu(
            this,
            this,
            "Configuración Conexión SAP PRD",
            () => $"{_txtDesc.Text.Trim()} · {_txtServer.Text.Trim()}",
            () =>
            [
                ("Descripción", _txtDesc.Text.Trim()),
                ("Servidor SAP", _txtServer.Text.Trim()),
                ("Instancia", _txtInst.Text.Trim()),
                ("ID Sistema", _txtSid.Text.Trim()),
                ("Mandante", _txtMandante.Text.Trim()),
                ("Transacción", _txtTrx.Text.Trim()),
                ("SAProuter", string.IsNullOrWhiteSpace(_txtRouter.Text) ? "(Vacío)" : _txtRouter.Text.Trim()),
                ("Usuario SAP", _txtUser.Text.Trim()),
                ("Protección Clave", "Windows DPAPI Local (sin texto plano)"),
                ("Diagnóstico", _lblDiag.Text)
            ],
            null,
            new ContextMenuEntry("Probar Conectividad TCP", IconKind.Audit, () => _ = AppTheme.RunDialogSafeAsync(this, nameof(SapConexionDialog), TestTcpAsync, _btnTest, _btnLaunch, _btnSave)),
            new ContextMenuEntry("Abrir SAP GUI...", IconKind.Move, LaunchSap),
            new ContextMenuEntry("Guardar Configuración SAP", IconKind.Save, () => SaveConfig(showToast: true), () => _canSaveSettings));
    }

    private static void AddRow(TableLayoutPanel tbl, int row, string l1, Control c1, string l2, Control c2)
    {
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        c1.Margin = new Padding(0, 4, 8, 4);
        c2.Margin = new Padding(0, 4, 0, 4);
        tbl.Controls.Add(new Label { Text = l1, Font = AppTheme.FontSmallBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
        tbl.Controls.Add(c1, 1, row);
        tbl.Controls.Add(new Label { Text = l2, Font = AppTheme.FontSmallBold, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 2, row);
        tbl.Controls.Add(c2, 3, row);
    }

    private bool TryBuildSettingsFromUi(bool protectNewSecret, out SapConnectionSettings candidate, out string error)
    {
        candidate = new SapConnectionSettings();
        string server = _txtServer.Text.Trim();
        string instRaw = _txtInst.Text.Trim();
        string sid = _txtSid.Text.Trim().ToUpperInvariant();
        string mandante = string.IsNullOrWhiteSpace(_txtMandante.Text) ? "300" : _txtMandante.Text.Trim();
        string trx = string.IsNullOrWhiteSpace(_txtTrx.Text) ? "ZMM_PAP" : _txtTrx.Text.Trim();

        if (string.IsNullOrWhiteSpace(server) || server.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            error = "Ingrese una IP o nombre de servidor SAP válido sin espacios.";
            return false;
        }

        if (!int.TryParse(instRaw, NumberStyles.None, CultureInfo.InvariantCulture, out int instNum) || instNum < 0 || instNum > 99)
        {
            error = "Número de instancia SAP debe estar entre 00 y 99.";
            return false;
        }

        if (!Regex.IsMatch(sid, @"^[A-Z0-9]{3}$"))
        {
            error = "El ID Sistema SAP debe tener exactamente 3 caracteres alfanuméricos (Ej: PRD).";
            return false;
        }

        if (!Regex.IsMatch(mandante, @"^[0-9]{1,3}$"))
        {
            error = "El Mandante SAP debe ser numérico de hasta 3 dígitos (Ej: 300).";
            return false;
        }

        if (trx.Any(char.IsControl) || _txtUser.Text.Any(char.IsControl) || _txtRouter.Text.Any(char.IsControl))
        {
            error = "Los parámetros SAP no deben contener caracteres de control.";
            return false;
        }

        SapConnectionSettings current = _settings.SapConfig;
        candidate = new SapConnectionSettings
        {
            Descripcion = _txtDesc.Text.Trim(),
            ServidorAplicacion = server,
            NumeroInstancia = instNum.ToString("00", CultureInfo.InvariantCulture),
            IdSistema = sid,
            Mandante = mandante,
            SapRouter = _txtRouter.Text.Trim(),
            UsuarioSap = _txtUser.Text.Trim(),
            TransaccionStock = trx,
            PasswordEncryptedBase64 = protectNewSecret && !string.IsNullOrWhiteSpace(_txtPassword.Text)
                ? _connector.ProtectSecret(_txtPassword.Text)
                : current.PasswordEncryptedBase64
        };
        error = string.Empty;
        return true;
    }

    private void SaveConfig(bool showToast)
    {
        if (!_canSaveSettings)
        {
            MessageBox.Show(this, "Su perfil actual solo permite consultar o probar conexión SAP.", "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!TryBuildSettingsFromUi(protectNewSecret: true, out SapConnectionSettings cfg, out string error))
        {
            _lblDiag.ForeColor = AppTheme.AccentRed;
            _lblDiag.Text = error;
            return;
        }

        _settings.SapConfig = cfg;
        _settingsStore.Save(_settings);
        if (showToast)
        {
            _lblDiag.ForeColor = AppTheme.AccentEmerald;
            _lblDiag.Text = $"Configuración SAP PRD guardada localmente (usuario {cfg.UsuarioSap}, servidor {cfg.ServidorAplicacion}:{cfg.PuertoDispatcher.ToString(CultureInfo.InvariantCulture)}).";
        }
    }

    private async Task TestTcpAsync()
    {
        if (!TryBuildSettingsFromUi(protectNewSecret: false, out SapConnectionSettings cfg, out string error))
        {
            _lblDiag.ForeColor = AppTheme.AccentRed;
            _lblDiag.Text = error;
            return;
        }

        try
        {
            _lblDiag.ForeColor = AppTheme.SidebarDark;
            _lblDiag.Text = $"Probando conectividad TCP hacia {cfg.ServidorAplicacion}:{cfg.PuertoDispatcher.ToString(CultureInfo.InvariantCulture)}...";
            (bool ok, _, string msg) = await _connector.TestConnectionAsync(cfg);
            _lblDiag.ForeColor = ok ? AppTheme.AccentEmerald : AppTheme.AccentAmber;
            _lblDiag.Text = msg;
        }
        catch (Exception ex)
        {
            AppLogger.Error("Error probando conectividad TCP SAP", ex);
            _lblDiag.ForeColor = AppTheme.AccentRed;
            _lblDiag.Text = $"Error al probar conexión: {ex.Message}";
        }
    }

    private void LaunchSap()
    {
        if (!TryBuildSettingsFromUi(protectNewSecret: _canSaveSettings, out SapConnectionSettings cfg, out string error))
        {
            _lblDiag.ForeColor = AppTheme.AccentRed;
            _lblDiag.Text = error;
            return;
        }

        if (_canSaveSettings)
        {
            _settings.SapConfig = cfg;
            _settingsStore.Save(_settings);
        }

        string? typedPwd = string.IsNullOrWhiteSpace(_txtPassword.Text) ? null : _txtPassword.Text;
        if (_connector.TryLaunchSapGuiTransaction(cfg, typedPwd, out string msg))
        {
            _lblDiag.ForeColor = AppTheme.AccentEmerald;
            _lblDiag.Text = msg;
        }
        else
        {
            _lblDiag.ForeColor = AppTheme.AccentRed;
            _lblDiag.Text = msg;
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
