using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using SolicitudImportaciones.Desktop.Theme;

namespace SolicitudImportaciones.Desktop.Forms;

/// <summary>Pantalla inicial corporativa durante la verificación de base SQLite WAL v3.</summary>
public sealed class SplashForm : Form
{
    private readonly Font _titleFont = new("Segoe UI", 18F, FontStyle.Bold);
    private readonly Label _lblStatus;
    private readonly ProgressBar _progress;

    public SplashForm()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(540, 320);
        BackColor = AppTheme.HeaderDark;
        Icon = AppTheme.LoadAppIcon();
        DoubleBuffered = true;
        ShowInTaskbar = true;

        Panel topCard = new()
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Padding = new Padding(28)
        };
        topCard.Paint += OnPaintBackground;

        PictureBox logo = new()
        {
            Size = new Size(92, 92),
            Location = new Point(28, 34),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
            Image = AppTheme.LoadEmbeddedImage("app_logo.png")
        };

        string ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        Label lblBrand = new()
        {
            Text = "CAMBIASO HNOS. S.A.C. · DESDE 1875",
            Font = AppTheme.FontSmallBold,
            ForeColor = AppTheme.AccentGold,
            Location = new Point(138, 42),
            AutoSize = true,
            BackColor = Color.Transparent
        };

        Label lblTitle = new()
        {
            Text = "Solicitud de Importaciones",
            Font = _titleFont,
            ForeColor = Color.White,
            Location = new Point(136, 66),
            AutoSize = true,
            BackColor = Color.Transparent
        };

        Label lblSub = new()
        {
            Text = $"Gestión Integral de Solicitudes PE/TE, Cotizaciones, Bodega e Informes\nVersión v{ver} · .NET 11 x64 · SQLite WAL",
            Font = AppTheme.FontSubtitle,
            ForeColor = Color.FromArgb(203, 213, 225),
            Location = new Point(138, 106),
            Size = new Size(370, 48),
            BackColor = Color.Transparent
        };

        _lblStatus = new Label
        {
            Text = "Inicializando entorno corporativo...",
            Font = AppTheme.FontSmall,
            ForeColor = Color.FromArgb(186, 230, 253),
            Location = new Point(28, 240),
            Size = new Size(484, 22),
            BackColor = Color.Transparent
        };

        _progress = new ProgressBar
        {
            Location = new Point(28, 268),
            Size = new Size(484, 12),
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 24
        };

        topCard.Controls.AddRange([logo, lblBrand, lblTitle, lblSub, _lblStatus, _progress]);
        Controls.Add(topCard);
    }

    public void SetProgressMessage(string msg)
    {
        if (InvokeRequired)
        {
            Invoke(() => SetProgressMessage(msg));
            return;
        }

        _lblStatus.Text = msg;
        _lblStatus.Refresh();
    }

    private static void OnPaintBackground(object? sender, PaintEventArgs e)
    {
        if (sender is not Control c) return;
        using LinearGradientBrush brush = new(c.ClientRectangle, AppTheme.SidebarDark, AppTheme.HeaderDark, 135f);
        e.Graphics.FillRectangle(brush, c.ClientRectangle);
        using Pen goldPen = new(AppTheme.AccentGold, 3f);
        e.Graphics.DrawRectangle(goldPen, 1, 1, c.Width - 3, c.Height - 3);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
