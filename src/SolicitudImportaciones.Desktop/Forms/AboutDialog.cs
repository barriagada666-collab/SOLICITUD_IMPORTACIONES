using System.Reflection;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Desktop.Helpers;
using SolicitudImportaciones.Desktop.Theme;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Información corporativa de versión, runtime .NET 11 y estado SQLite WAL v3.</summary>
public sealed class AboutDialog : Form
{
    private readonly ToolTip _tip = new();
    private readonly Font _titleFont = new("Segoe UI", 14F, FontStyle.Bold);

    public AboutDialog(IAppSettingsStore settingsStore, AppSettings settings, string walMode)
    {
        Text = "Acerca de Solicitud de Importaciones";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(560, 380);
        BackColor = AppTheme.CanvasLight;
        Icon = AppTheme.LoadAppIcon();

        Panel top = new() { Dock = DockStyle.Top, Height = 100, BackColor = AppTheme.HeaderDark, Padding = new Padding(18) };
        PictureBox pic = new()
        {
            Size = new Size(64, 64),
            Location = new Point(18, 18),
            SizeMode = PictureBoxSizeMode.Zoom,
            Image = AppTheme.LoadEmbeddedImage("app_logo.png")
        };

        string ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        Label title = new()
        {
            Text = $"Solicitud de Importaciones v{ver}",
            Font = _titleFont,
            ForeColor = Color.White,
            Location = new Point(96, 20),
            AutoSize = true
        };
        Label sub = new()
        {
            Text = "Cambiaso Hnos. S.A.C. — Departamento Mantención e Importaciones",
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.AccentGold,
            Location = new Point(96, 52),
            AutoSize = true
        };
        top.Controls.AddRange([pic, title, sub]);

        Label info = new()
        {
            Location = new Point(20, 118),
            Size = new Size(504, 160),
            Font = AppTheme.FontBody,
            Text =
                $"Plataforma: Microsoft .NET 11 (Windows x64 Zero-Dependencias){Environment.NewLine}" +
                $"Empaquetado: Inno Setup 7 & Paquete Portable ZIP{Environment.NewLine}" +
                $"Motor BD: SQLite WAL v3 (journal_mode = {walMode}){Environment.NewLine}" +
                $"Modo Ejecución: {(settingsStore.IsPortableMode ? "Portable (portable.flag)" : "Instalado")}{Environment.NewLine}" +
                $"Base de Datos: {settings.DatabasePath}{Environment.NewLine}" +
                $"Exportación Nativa: Excel (.xlsx) y PDF sin dependencias de Office."
        };

        Button btnClose = AppTheme.CreateButton("Cerrar", IconKind.Close, ButtonVariant.Primary, (_, _) => Close(), "Cerrar ventana", _tip);
        btnClose.Location = new Point(416, 290);

        Controls.AddRange([top, info, btnClose]);
        AcceptButton = btnClose;
        CancelButton = btnClose;

        ContextMenuHelper.AttachContainerMenu(
            this,
            this,
            $"Acerca de Solicitud de Importaciones v{ver}",
            () => "Cambiaso Hnos. S.A.C.",
            () =>
            [
                ("Versión", ver),
                ("Plataforma", "Microsoft .NET 11 (Windows x64 Zero-Dependencias)"),
                ("Motor BD", $"SQLite WAL v3 ({walMode})"),
                ("Modo Ejecución", settingsStore.IsPortableMode ? "Portable" : "Instalado"),
                ("Base de Datos", settings.DatabasePath)
            ]);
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
