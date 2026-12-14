using SolicitudImportaciones.Application.Services;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;
using SolicitudImportaciones.Domain.Services;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Editor modal de remitentes (DE) y destinatarios (PARA / CC) para una solicitud PE / TE.</summary>
public sealed class RemitentesDestinatariosDialog : Form
{
    private readonly ImportacionesAppService _app;
    private readonly AuthSessionService _session;
    private readonly PlantaCodigo _planta;
    private readonly ToolTip _tip = new();

    private readonly TextBox _txtDe;
    private readonly TextBox _txtPara;
    private readonly TextBox _txtCc;
    private readonly CheckBox _chkSaveDefault;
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

        Text = $"Remitentes y Destinatarios — Planta {planta}";
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(640, 390);
        BackColor = AppTheme.CanvasLight;
        Font = AppTheme.FontBody;
        Icon = AppTheme.LoadAppIcon();

        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            ColumnCount = 1,
            RowCount = 3
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        Label lblInfo = new()
        {
            Text = $"Configure los firmantes (DE), destinatario principal (PARA) y copia (CC) impresos en la solicitud de Planta {planta}.",
            Font = AppTheme.FontSmall,
            ForeColor = AppTheme.SidebarDark,
            AutoSize = true,
            MaximumSize = new Size(600, 0),
            Margin = new Padding(0, 0, 0, 10)
        };

        Panel card = AppTheme.CreateCard("BLOQUE DE ENCABEZADO OFICIAL (DE / PARA / CC)");
        card.Dock = DockStyle.Fill;

        TableLayoutPanel tbl = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4
        };
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _txtDe = AppTheme.CreateTextBox(480, "Ej: Rubén Urrejola (Gerente de Planta Te)\r\nArturo Romero (Sub-Gerente de Mantención)");
        _txtDe.Multiline = true;
        _txtDe.AcceptsReturn = true;
        _txtDe.ScrollBars = ScrollBars.Vertical;
        _txtDe.Dock = DockStyle.Fill;
        _txtDe.Margin = new Padding(0, 0, 0, 8);
        _txtDe.Text = (currentDe ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", Environment.NewLine, StringComparison.Ordinal);

        _txtPara = AppTheme.CreateTextBox(480, "Ej: Catalina Nieto");
        _txtPara.Dock = DockStyle.Fill;
        _txtPara.Margin = new Padding(0, 0, 0, 8);
        _txtPara.Text = (currentPara ?? string.Empty).Trim();

        _txtCc = AppTheme.CreateTextBox(480, "Destinatarios en copia (opcional)");
        _txtCc.Dock = DockStyle.Fill;
        _txtCc.Margin = new Padding(0, 0, 0, 8);
        _txtCc.Text = (currentCc ?? string.Empty).Trim();

        bool canAdmin = _session.HasPermission(PermisoSistema.AdministrarCatalogos);
        _chkSaveDefault = new CheckBox
        {
            Text = $"Guardar también PARA y CC como predeterminados para Planta {planta}",
            Font = AppTheme.FontSmall,
            AutoSize = true,
            Enabled = canAdmin,
            Checked = false,
            Margin = new Padding(0, 2, 0, 2)
        };

        tbl.Controls.Add(new Label { Text = "DE (Firmantes) :", Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.TopRight, Dock = DockStyle.Fill, Padding = new Padding(0, 6, 4, 0) }, 0, 0);
        tbl.Controls.Add(_txtDe, 1, 0);
        tbl.Controls.Add(new Label { Text = "PARA :", Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill, Padding = new Padding(0, 0, 4, 0) }, 0, 1);
        tbl.Controls.Add(_txtPara, 1, 1);
        tbl.Controls.Add(new Label { Text = "CC :", Font = AppTheme.FontSmallBold, TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill, Padding = new Padding(0, 0, 4, 0) }, 0, 2);
        tbl.Controls.Add(_txtCc, 1, 2);
        tbl.Controls.Add(_chkSaveDefault, 1, 3);

        card.Controls.Add(tbl);
        tbl.BringToFront();

        FlowLayoutPanel actions = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 0)
        };

        _btnSave = AppTheme.CreateButton("Aplicar Cambios", IconKind.Save, ButtonVariant.Success, (_, _) => RunSafe("Aplicar DE/PARA/CC", SaveAsync), "Aplicar DE, PARA y CC a la solicitud", _tip);
        _btnCancel = AppTheme.CreateButton("Cancelar", IconKind.Close, ButtonVariant.Secondary, (_, _) => { DialogResult = DialogResult.Cancel; Close(); }, "Cerrar sin aplicar cambios", _tip);
        _btnRestore = AppTheme.CreateButton("Restaurar Planta", IconKind.Refresh, ButtonVariant.Primary, (_, _) => RunSafe("Restaurar DE/PARA/CC", RestoreDefaultsAsync), "Cargar firmantes y destinatarios predeterminados de la planta", _tip);
        actions.Controls.AddRange([_btnSave, _btnCancel, _btnRestore]);

        AcceptButton = _btnSave;
        CancelButton = _btnCancel;

        ContextMenuHelper.AttachContainerMenu(
            this,
            this,
            $"DE / PARA / CC — Planta {planta}",
            () => $"PARA: {_txtPara.Text.Trim()} | CC: {_txtCc.Text.Trim()}",
            () =>
            [
                ("Planta", _planta.ToString()),
                ("DE", _txtDe.Text.Replace("\r\n", " / ", StringComparison.Ordinal).Trim()),
                ("PARA", _txtPara.Text.Trim()),
                ("CC", _txtCc.Text.Trim())
            ],
            null,
            [
                new ContextMenuEntry("Aplicar Cambios", IconKind.Save, () => RunSafe("Aplicar DE/PARA/CC", SaveAsync)),
                new ContextMenuEntry("Restaurar Predeterminados de Planta", IconKind.Refresh, () => RunSafe("Restaurar DE/PARA/CC", RestoreDefaultsAsync))
            ]);
        card.ContextMenuStrip = ContextMenuStrip;

        root.Controls.Add(lblInfo, 0, 0);
        root.Controls.Add(card, 0, 1);
        root.Controls.Add(actions, 0, 2);
        Controls.Add(root);
    }

    private async Task RestoreDefaultsAsync()
    {
        IReadOnlyList<PlantaConfiguracion> plantas = await _app.GetPlantasConfigAsync();
        PlantaConfiguracion cfg = plantas.FirstOrDefault(p => p.Planta == _planta) ?? new PlantaConfiguracion { Planta = _planta };
        _txtDe.Text = DomainNormalizer.BuildDefaultDeRemitentes(cfg).Replace("\n", Environment.NewLine, StringComparison.Ordinal);
        _txtPara.Text = cfg.DestinatarioPara.Trim();
        _txtCc.Text = cfg.DestinatarioCc.Trim();
    }

    private async Task SaveAsync()
    {
        string de = _txtDe.Text.Trim().Replace("\r\n", "\n", StringComparison.Ordinal);
        string para = _txtPara.Text.Trim();
        string cc = _txtCc.Text.Trim();

        if (_chkSaveDefault.Checked && _session.HasPermission(PermisoSistema.AdministrarCatalogos))
        {
            IReadOnlyList<PlantaConfiguracion> plantas = await _app.GetPlantasConfigAsync();
            PlantaConfiguracion cfg = plantas.FirstOrDefault(p => p.Planta == _planta) ?? new PlantaConfiguracion { Planta = _planta };
            cfg.DestinatarioPara = para;
            cfg.DestinatarioCc = cc;
            await _app.SavePlantaConfigAsync(cfg);
        }

        DeRemitentes = de;
        ParaDestinatario = para;
        CcDestinatario = cc;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void RunSafe(string operationName, Func<Task> action) => _ = AppTheme.RunDialogSafeAsync(this, operationName, action, _btnSave, _btnRestore);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tip.Dispose();
        }

        base.Dispose(disposing);
    }
}
