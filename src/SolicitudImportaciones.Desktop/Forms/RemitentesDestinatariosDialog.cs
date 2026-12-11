using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Editor modal de Remitentes (DE) y Destinatarios (PARA / CC) para la solicitud actual.</summary>
public sealed class RemitentesDestinatariosDialog : Form
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly PlantaCodigo _planta;
    private readonly ToolTip _tip = new();

    private readonly TextBox _txtDe;
    private readonly TextBox _txtPara;
    private readonly TextBox _txtCc;
    private readonly CheckBox _chkSavePlantDefaults;
    private readonly Button _btnRestore;
    private readonly Button _btnSave;
    private readonly Button _btnCancel;

    public string DeRemitentes { get; private set; } = string.Empty;
    public string ParaDestinatario { get; private set; } = string.Empty;
    public string CcDestinatario { get; private set; } = string.Empty;

    public RemitentesDestinatariosDialog(
        ImportacionesAppService app,
        AuthSessionService session,
        PlantaCodigo planta,
        string currentDe,
        string currentPara,
        string currentCc)
    {
        _app = app;
        _session = session;
        _planta = planta;

        Text = $"Remitentes (DE) y Destinatarios (PARA / CC) — Planta {planta}";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(640, 382);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        TableLayoutPanel layout = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 6
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        Label lblDe = new()
        {
            Text = "DE (Remitentes y cargos — una firma por línea, tal como en el impreso) :",
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.SidebarDark,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4)
        };
        _txtDe = new TextBox
        {
            Dock = DockStyle.Top,
            Multiline = true,
            Height = 76,
            ScrollBars = ScrollBars.Vertical,
            Font = AppTheme.FontBody,
            BorderStyle = BorderStyle.FixedSingle,
            Text = currentDe.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", Environment.NewLine, StringComparison.Ordinal)
        };

        Label lblPara = new()
        {
            Text = "PARA (Destinatario Principal) :",
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.SidebarDark,
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 4)
        };
        _txtPara = AppTheme.CreateTextBox(580, "Ej: Catalina Nieto");
        _txtPara.Dock = DockStyle.Top;
        _txtPara.Text = currentPara;

        Label lblCc = new()
        {
            Text = "CC (Con Copia — opcional) :",
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.SidebarDark,
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 4)
        };
        _txtCc = AppTheme.CreateTextBox(580, "Opcional");
        _txtCc.Dock = DockStyle.Top;
        _txtCc.Text = currentCc;

        _chkSavePlantDefaults = new CheckBox
        {
            Text = $"Actualizar también PARA y CC predeterminados de Planta {planta}",
            Font = AppTheme.FontSmall,
            AutoSize = true,
            Enabled = _session.HasPermission(PermisoSistema.AdministrarCatalogos),
            Margin = new Padding(0, 10, 0, 4)
        };

        FlowLayoutPanel bar = new()
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0, 8, 0, 0)
        };
        _btnSave = AppTheme.CreateButton("Aplicar a Solicitud", IconKind.Check, ButtonVariant.Success, (_, _) => RunSafeDlg(ApplyAsync, _btnSave, _btnRestore), "Aplicar DE / PARA / CC a la solicitud actual", _tip);
        _btnRestore = AppTheme.CreateButton("Restaurar de Planta", IconKind.Refresh, ButtonVariant.Secondary, (_, _) => RunSafeDlg(RestoreFromPlantAsync, _btnRestore, _btnSave), "Cargar firmantes y destinatarios configurados para la planta", _tip);
        _btnCancel = AppTheme.CreateButton("Cancelar", IconKind.Close, ButtonVariant.Secondary, (_, _) => { DialogResult = DialogResult.Cancel; Close(); }, "Cancelar", _tip);
        bar.Controls.AddRange([_btnSave, _btnRestore, _btnCancel]);

        Panel dePanel = new() { Dock = DockStyle.Top, AutoSize = true };
        dePanel.Controls.Add(_txtDe);
        dePanel.Controls.Add(lblDe);

        Panel paraPanel = new() { Dock = DockStyle.Top, AutoSize = true };
        paraPanel.Controls.Add(_txtPara);
        paraPanel.Controls.Add(lblPara);

        Panel ccPanel = new() { Dock = DockStyle.Top, AutoSize = true };
        ccPanel.Controls.Add(_txtCc);
        ccPanel.Controls.Add(lblCc);

        layout.Controls.Add(dePanel, 0, 0);
        layout.Controls.Add(paraPanel, 0, 1);
        layout.Controls.Add(ccPanel, 0, 2);
        layout.Controls.Add(_chkSavePlantDefaults, 0, 3);
        layout.Controls.Add(new Panel { Dock = DockStyle.Fill }, 0, 4);
        layout.Controls.Add(bar, 0, 5);
        Controls.Add(layout);

        CancelButton = _btnCancel;

        ContextMenuHelper.AttachContainerMenu(
            this,
            this,
            Text,
            () => $"Planta {_planta} · {_txtPara.Text.Trim()}",
            () =>
            [
                ("Planta", _planta.ToString()),
                ("DE", _txtDe.Text.Trim()),
                ("PARA", _txtPara.Text.Trim()),
                ("CC", _txtCc.Text.Trim())
            ],
            null,
            new ContextMenuEntry("Aplicar a Solicitud", IconKind.Check, () => RunSafeDlg(ApplyAsync, _btnSave, _btnRestore)),
            new ContextMenuEntry("Restaurar Valores de Planta", IconKind.Refresh, () => RunSafeDlg(RestoreFromPlantAsync, _btnRestore, _btnSave)));
    }

    private void RunSafeDlg(Func<Task> action, params Control?[] locked)
    {
        _ = AppTheme.RunDialogSafeAsync(this, nameof(RemitentesDestinatariosDialog), action, locked);
    }

    private async Task RestoreFromPlantAsync()
    {
        IReadOnlyList<PlantaConfiguracion> plantas = await _app.GetPlantasConfigAsync();
        if (IsDisposed) return;
        PlantaConfiguracion cfg = plantas.FirstOrDefault(p => p.Planta == _planta) ?? new PlantaConfiguracion { Planta = _planta };
        _txtDe.Text = DomainNormalizer.BuildDefaultDeRemitentes(cfg).Replace("\n", Environment.NewLine, StringComparison.Ordinal);
        _txtPara.Text = cfg.DestinatarioPara;
        _txtCc.Text = cfg.DestinatarioCc;
    }

    private async Task ApplyAsync()
    {
        string para = _txtPara.Text.Trim();
        if (string.IsNullOrWhiteSpace(para))
        {
            MessageBox.Show(this, "Ingrese al menos el destinatario PARA.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _txtPara.Focus();
            return;
        }

        DeRemitentes = _txtDe.Text.Trim().Replace("\r\n", "\n", StringComparison.Ordinal);
        ParaDestinatario = para;
        CcDestinatario = _txtCc.Text.Trim();

        if (_chkSavePlantDefaults.Checked && _session.HasPermission(PermisoSistema.AdministrarCatalogos))
        {
            IReadOnlyList<PlantaConfiguracion> plantas = await _app.GetPlantasConfigAsync();
            PlantaConfiguracion cfg = plantas.FirstOrDefault(p => p.Planta == _planta) ?? new PlantaConfiguracion { Planta = _planta };
            cfg.DestinatarioPara = ParaDestinatario;
            cfg.DestinatarioCc = CcDestinatario;
            await _app.SavePlantaConfigAsync(cfg);
        }

        if (!IsDisposed)
        {
            DialogResult = DialogResult.OK;
            Close();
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
