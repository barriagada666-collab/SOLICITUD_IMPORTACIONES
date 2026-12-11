using System.Drawing;
using System.Drawing.Drawing2D;

namespace SolicitudImportaciones.Desktop.Theme;

/// <summary>Catálogo de iconos vectoriales corporativos para botones y navegación.</summary>
public enum IconKind
{
    Dashboard,
    Search,
    Quote,
    Order,
    Package,
    Catalog,
    Database,
    Shield,
    Plus,
    Save,
    Trash,
    Edit,
    Excel,
    Pdf,
    Import,
    Check,
    Close,
    Refresh,
    Filter,
    Group,
    Tag,
    Dollar,
    Folder,
    Link,
    Key,
    Logout,
    Settings,
    Info,
    Ban,
    Move,
    Audit,
    Print,
    Copy,
    Report,
    ArrowUp,
    ArrowDown
}

/// <summary>Fábrica GDI+ en caché de iconos vectoriales nítidos High-DPI sin dependencias externas.</summary>
public static class IconFactory
{
    private static readonly Dictionary<(IconKind, int, int), Bitmap> Cache = [];
    private static readonly Lock Sync = new();

    public static Bitmap GetIcon(IconKind kind, Color color, int size = 16)
    {
        (IconKind, int, int) key = (kind, color.ToArgb(), size);
        lock (Sync)
        {
            if (Cache.TryGetValue(key, out Bitmap? existing))
            {
                return existing;
            }

            Bitmap bmp = Render(kind, color, size);
            Cache[key] = bmp;
            return bmp;
        }
    }

    private static Bitmap Render(IconKind kind, Color color, int size)
    {
        Bitmap bmp = new(size, size);
        using Graphics g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        float u = size / 16f;
        using Pen pen = new(color, Math.Max(1.4f, 1.55f * u))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        using SolidBrush brush = new(color);
        static PointF P(float x, float y) => new(x, y);

        switch (kind)
        {
            case IconKind.Dashboard:
                g.DrawRectangle(pen, 2 * u, 2 * u, 5 * u, 5 * u);
                g.DrawRectangle(pen, 9 * u, 2 * u, 5 * u, 5 * u);
                g.DrawRectangle(pen, 2 * u, 9 * u, 5 * u, 5 * u);
                g.DrawRectangle(pen, 9 * u, 9 * u, 5 * u, 5 * u);
                break;

            case IconKind.Search:
                g.DrawEllipse(pen, 2.2f * u, 2.2f * u, 8.2f * u, 8.2f * u);
                g.DrawLine(pen, 9.2f * u, 9.2f * u, 13.8f * u, 13.8f * u);
                break;

            case IconKind.Quote:
                g.DrawRectangle(pen, 3 * u, 2 * u, 10 * u, 12 * u);
                g.DrawLine(pen, 5.2f * u, 5.5f * u, 10.8f * u, 5.5f * u);
                g.DrawLine(pen, 5.2f * u, 8.2f * u, 10.8f * u, 8.2f * u);
                g.DrawLine(pen, 5.2f * u, 10.9f * u, 8.5f * u, 10.9f * u);
                break;

            case IconKind.Order:
                g.DrawPolygon(pen, [P(3 * u, 2 * u), P(10.5f * u, 2 * u), P(13 * u, 4.5f * u), P(13 * u, 14 * u), P(3 * u, 14 * u)]);
                g.DrawLine(pen, 5 * u, 7 * u, 11 * u, 7 * u);
                g.DrawLine(pen, 5 * u, 9.8f * u, 11 * u, 9.8f * u);
                g.DrawLine(pen, 5 * u, 12.2f * u, 8.5f * u, 12.2f * u);
                break;

            case IconKind.Package:
                g.DrawPolygon(pen, [P(8 * u, 2 * u), P(14 * u, 5 * u), P(14 * u, 11 * u), P(8 * u, 14 * u), P(2 * u, 11 * u), P(2 * u, 5 * u)]);
                g.DrawLine(pen, 2 * u, 5 * u, 8 * u, 8 * u);
                g.DrawLine(pen, 14 * u, 5 * u, 8 * u, 8 * u);
                g.DrawLine(pen, 8 * u, 8 * u, 8 * u, 14 * u);
                break;

            case IconKind.Catalog:
                g.DrawRectangle(pen, 2.5f * u, 2.5f * u, 11 * u, 3 * u);
                g.DrawRectangle(pen, 2.5f * u, 6.8f * u, 11 * u, 3 * u);
                g.DrawRectangle(pen, 2.5f * u, 11 * u, 11 * u, 3 * u);
                break;

            case IconKind.Database:
                g.DrawEllipse(pen, 3 * u, 2 * u, 10 * u, 3.6f * u);
                g.DrawLine(pen, 3 * u, 3.8f * u, 3 * u, 12.2f * u);
                g.DrawLine(pen, 13 * u, 3.8f * u, 13 * u, 12.2f * u);
                g.DrawArc(pen, 3 * u, 6.2f * u, 10 * u, 3.4f * u, 0, 180);
                g.DrawArc(pen, 3 * u, 10.4f * u, 10 * u, 3.6f * u, 0, 180);
                break;

            case IconKind.Shield:
                g.DrawPolygon(pen, [P(8 * u, 1.8f * u), P(13.2f * u, 3.8f * u), P(12.2f * u, 10 * u), P(8 * u, 14.2f * u), P(3.8f * u, 10 * u), P(2.8f * u, 3.8f * u)]);
                g.DrawLines(pen, [P(5.6f * u, 8 * u), P(7.4f * u, 9.8f * u), P(10.8f * u, 6 * u)]);
                break;

            case IconKind.Plus:
                g.DrawLine(pen, 8 * u, 3 * u, 8 * u, 13 * u);
                g.DrawLine(pen, 3 * u, 8 * u, 13 * u, 8 * u);
                break;

            case IconKind.Save:
                g.DrawPolygon(pen, [P(2.2f * u, 2.2f * u), P(11.5f * u, 2.2f * u), P(13.8f * u, 4.5f * u), P(13.8f * u, 13.8f * u), P(2.2f * u, 13.8f * u)]);
                g.DrawRectangle(pen, 4.8f * u, 2.2f * u, 5.2f * u, 4 * u);
                g.DrawRectangle(pen, 4.5f * u, 9 * u, 7 * u, 4.8f * u);
                break;

            case IconKind.Trash:
                g.DrawLine(pen, 2.5f * u, 4.2f * u, 13.5f * u, 4.2f * u);
                g.DrawRectangle(pen, 6 * u, 2 * u, 4 * u, 2.2f * u);
                g.DrawPolygon(pen, [P(3.8f * u, 4.2f * u), P(12.2f * u, 4.2f * u), P(11.4f * u, 14 * u), P(4.6f * u, 14 * u)]);
                g.DrawLine(pen, 6.8f * u, 6.5f * u, 6.8f * u, 11.8f * u);
                g.DrawLine(pen, 9.2f * u, 6.5f * u, 9.2f * u, 11.8f * u);
                break;

            case IconKind.Edit:
                g.DrawPolygon(pen, [P(2.5f * u, 13.5f * u), P(3.5f * u, 10 * u), P(11 * u, 2.5f * u), P(13.5f * u, 5 * u), P(6 * u, 12.5f * u)]);
                break;

            case IconKind.Excel:
                g.DrawRectangle(pen, 2.5f * u, 2 * u, 11 * u, 12 * u);
                g.DrawLine(pen, 5 * u, 5 * u, 11 * u, 11 * u);
                g.DrawLine(pen, 11 * u, 5 * u, 5 * u, 11 * u);
                break;

            case IconKind.Pdf:
                g.DrawRectangle(pen, 2.5f * u, 2 * u, 11 * u, 12 * u);
                g.DrawLine(pen, 4.5f * u, 6 * u, 11.5f * u, 6 * u);
                g.DrawLine(pen, 4.5f * u, 9 * u, 11.5f * u, 9 * u);
                g.DrawLine(pen, 4.5f * u, 12 * u, 8.5f * u, 12 * u);
                break;

            case IconKind.Import:
                g.DrawLine(pen, 8 * u, 2 * u, 8 * u, 10.5f * u);
                g.DrawLines(pen, [P(4.8f * u, 7.5f * u), P(8 * u, 10.8f * u), P(11.2f * u, 7.5f * u)]);
                g.DrawLines(pen, [P(2.5f * u, 11 * u), P(2.5f * u, 13.8f * u), P(13.5f * u, 13.8f * u), P(13.5f * u, 11 * u)]);
                break;

            case IconKind.Check:
                g.DrawLines(pen, [P(2.5f * u, 8.5f * u), P(6.2f * u, 12.2f * u), P(13.5f * u, 4 * u)]);
                break;

            case IconKind.Close:
                g.DrawLine(pen, 3.2f * u, 3.2f * u, 12.8f * u, 12.8f * u);
                g.DrawLine(pen, 12.8f * u, 3.2f * u, 3.2f * u, 12.8f * u);
                break;

            case IconKind.Refresh:
                g.DrawArc(pen, 2.5f * u, 2.5f * u, 11 * u, 11 * u, 30, 290);
                g.FillPolygon(brush, [P(12.5f * u, 2.5f * u), P(14 * u, 6 * u), P(10.5f * u, 5.5f * u)]);
                break;

            case IconKind.Filter:
                g.DrawPolygon(pen, [P(2 * u, 3 * u), P(14 * u, 3 * u), P(9.5f * u, 8.2f * u), P(9.5f * u, 13.5f * u), P(6.5f * u, 12 * u), P(6.5f * u, 8.2f * u)]);
                break;

            case IconKind.Group:
                g.DrawEllipse(pen, 2 * u, 3 * u, 4.5f * u, 4.5f * u);
                g.DrawEllipse(pen, 9.5f * u, 3 * u, 4.5f * u, 4.5f * u);
                g.DrawArc(pen, 1.5f * u, 8.5f * u, 5.5f * u, 5 * u, 180, 180);
                g.DrawArc(pen, 9 * u, 8.5f * u, 5.5f * u, 5 * u, 180, 180);
                break;

            case IconKind.Tag:
                g.DrawPolygon(pen, [P(2.5f * u, 2.5f * u), P(8 * u, 2.5f * u), P(13.5f * u, 8 * u), P(8 * u, 13.5f * u), P(2.5f * u, 8 * u)]);
                g.FillEllipse(brush, 4.6f * u, 4.6f * u, 1.8f * u, 1.8f * u);
                break;

            case IconKind.Dollar:
                g.DrawLine(pen, 8 * u, 1.8f * u, 8 * u, 14.2f * u);
                g.DrawArc(pen, 4.2f * u, 3.5f * u, 7.6f * u, 4.2f * u, 20, 220);
                g.DrawArc(pen, 4.2f * u, 8.2f * u, 7.6f * u, 4.2f * u, 200, 220);
                break;

            case IconKind.Folder:
                g.DrawPolygon(pen, [P(2 * u, 3.5f * u), P(6.5f * u, 3.5f * u), P(8 * u, 5.2f * u), P(14 * u, 5.2f * u), P(14 * u, 13 * u), P(2 * u, 13 * u)]);
                break;

            case IconKind.Link:
                g.DrawArc(pen, 2.2f * u, 5 * u, 6 * u, 6 * u, 90, 180);
                g.DrawArc(pen, 7.8f * u, 5 * u, 6 * u, 6 * u, 270, 180);
                g.DrawLine(pen, 5.5f * u, 8 * u, 10.5f * u, 8 * u);
                break;

            case IconKind.Key:
                g.DrawEllipse(pen, 2 * u, 5 * u, 5.5f * u, 5.5f * u);
                g.DrawLine(pen, 7.5f * u, 7.8f * u, 14 * u, 7.8f * u);
                g.DrawLine(pen, 11.5f * u, 7.8f * u, 11.5f * u, 10.8f * u);
                g.DrawLine(pen, 13.5f * u, 7.8f * u, 13.5f * u, 10.8f * u);
                break;

            case IconKind.Logout:
                g.DrawLines(pen, [P(7 * u, 2.5f * u), P(2.5f * u, 2.5f * u), P(2.5f * u, 13.5f * u), P(7 * u, 13.5f * u)]);
                g.DrawLine(pen, 6 * u, 8 * u, 13.5f * u, 8 * u);
                g.DrawLines(pen, [P(10.5f * u, 5.2f * u), P(13.5f * u, 8 * u), P(10.5f * u, 10.8f * u)]);
                break;

            case IconKind.Settings:
                g.DrawEllipse(pen, 5.5f * u, 5.5f * u, 5 * u, 5 * u);
                g.DrawEllipse(pen, 2.5f * u, 2.5f * u, 11 * u, 11 * u);
                break;

            case IconKind.Info:
                g.DrawEllipse(pen, 2.2f * u, 2.2f * u, 11.6f * u, 11.6f * u);
                g.DrawLine(pen, 8 * u, 7 * u, 8 * u, 11.5f * u);
                g.FillEllipse(brush, 7.1f * u, 4.2f * u, 1.8f * u, 1.8f * u);
                break;

            case IconKind.Ban:
                g.DrawEllipse(pen, 2.2f * u, 2.2f * u, 11.6f * u, 11.6f * u);
                g.DrawLine(pen, 4.2f * u, 4.2f * u, 11.8f * u, 11.8f * u);
                break;

            case IconKind.Move:
                g.DrawLine(pen, 3 * u, 8 * u, 13 * u, 8 * u);
                g.DrawLines(pen, [P(9.5f * u, 4.5f * u), P(13 * u, 8 * u), P(9.5f * u, 11.5f * u)]);
                g.DrawLine(pen, 3 * u, 3.5f * u, 3 * u, 12.5f * u);
                break;

            case IconKind.Audit:
                g.DrawRectangle(pen, 3 * u, 2 * u, 10 * u, 12 * u);
                g.DrawLines(pen, [P(5.2f * u, 8 * u), P(7.2f * u, 10 * u), P(11 * u, 6 * u)]);
                break;

            case IconKind.Print:
                g.DrawRectangle(pen, 4 * u, 2 * u, 8 * u, 3.5f * u);
                g.DrawRectangle(pen, 2 * u, 5.5f * u, 12 * u, 5.5f * u);
                g.DrawRectangle(pen, 4.2f * u, 9.5f * u, 7.6f * u, 4.5f * u);
                break;

            case IconKind.Copy:
                g.DrawRectangle(pen, 5 * u, 4.5f * u, 8.5f * u, 9.5f * u);
                g.DrawLines(pen, [P(10.5f * u, 4.5f * u), P(10.5f * u, 2.2f * u), P(2.5f * u, 2.2f * u), P(2.5f * u, 11 * u), P(5 * u, 11 * u)]);
                break;

            case IconKind.Report:
                g.DrawRectangle(pen, 2.5f * u, 2 * u, 11 * u, 12 * u);
                g.DrawLine(pen, 5 * u, 11 * u, 5 * u, 8 * u);
                g.DrawLine(pen, 8 * u, 11 * u, 8 * u, 5.5f * u);
                g.DrawLine(pen, 11 * u, 11 * u, 11 * u, 6.8f * u);
                break;

            case IconKind.ArrowUp:
                g.DrawLine(pen, 8 * u, 13 * u, 8 * u, 3 * u);
                g.DrawLines(pen, [P(4 * u, 7 * u), P(8 * u, 3 * u), P(12 * u, 7 * u)]);
                break;

            case IconKind.ArrowDown:
                g.DrawLine(pen, 8 * u, 3 * u, 8 * u, 13 * u);
                g.DrawLines(pen, [P(4 * u, 9 * u), P(8 * u, 13 * u), P(12 * u, 9 * u)]);
                break;
        }

        return bmp;
    }
}
