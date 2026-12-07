using System.Collections.Concurrent;
using System.Drawing;
using System.Reflection;
using System.Text;
using SolicitudImportaciones.Infrastructure.Diagnostics;

namespace SolicitudImportaciones.Desktop.Theme;

/// <summary>Variante semántica visual para botones corporativos.</summary>
public enum ButtonVariant
{
    Primary,
    Success,
    Secondary,
    Warning,
    Danger,
    Gold,
    GhostDark
}

/// <summary>
/// Sistema de diseño visual Cambiaso (Azul Petróleo + Cian Técnico + Dorado 1875)
/// garantizando botones estandarizados con icono, texto legible, tooltip y alta compatibilidad DPI.
/// </summary>
public static class AppTheme
{
    public static readonly Color HeaderDark = Color.FromArgb(11, 37, 58);      // #0B253A
    public static readonly Color SidebarDark = Color.FromArgb(11, 60, 93);     // #0B3C5D
    public static readonly Color CanvasLight = Color.FromArgb(241, 245, 249);  // #F1F5F9
    public static readonly Color CardSurface = Color.White;
    public static readonly Color CardBorder = Color.FromArgb(203, 213, 225);   // #CBD5E1
    public static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);     // #0F172A
    public static readonly Color TextSecondary = Color.FromArgb(71, 85, 105);  // #475569
    public static readonly Color AccentCyan = Color.FromArgb(8, 145, 178);     // #0891B2
    public static readonly Color AccentBlue = Color.FromArgb(14, 96, 138);     // #0E608A
    public static readonly Color AccentGold = Color.FromArgb(201, 164, 110);   // #C9A46E
    public static readonly Color AccentEmerald = Color.FromArgb(5, 150, 105);  // #059669
    public static readonly Color AccentAmber = Color.FromArgb(217, 119, 6);    // #D97706
    public static readonly Color AccentRed = Color.FromArgb(220, 38, 38);      // #DC2626
    public static readonly Color GridAltRow = Color.FromArgb(248, 250, 252);   // #F8FAFC
    public static readonly Color GridSelRow = Color.FromArgb(224, 242, 254);   // #E0F2FE
    public static readonly Color CriticalRowBg = Color.FromArgb(254, 226, 226);
    public static readonly Color CriticalRowFg = Color.FromArgb(153, 27, 27);

    public static readonly Font FontTitle = new("Segoe UI", 13F, FontStyle.Bold);
    public static readonly Font FontSubtitle = new("Segoe UI", 9.25F, FontStyle.Regular);
    public static readonly Font FontSection = new("Segoe UI", 10F, FontStyle.Bold);
    public static readonly Font FontBody = new("Segoe UI", 9.25F, FontStyle.Regular);
    public static readonly Font FontBodyBold = new("Segoe UI", 9.25F, FontStyle.Bold);
    public static readonly Font FontButton = new("Segoe UI", 8.85F, FontStyle.Bold);
    public static readonly Font FontSmall = new("Segoe UI", 8.5F, FontStyle.Regular);
    public static readonly Font FontSmallBold = new("Segoe UI", 8.5F, FontStyle.Bold);
    public static readonly Font FontMono = new("Consolas", 9.25F, FontStyle.Regular);
    public static readonly Font FontKpiValue = new("Segoe UI", 15F, FontStyle.Bold);

    private static readonly Lazy<Icon> CachedAppIcon = new(() =>
    {
        Assembly asm = typeof(AppTheme).Assembly;
        using Stream? s = asm.GetManifestResourceStream("SolicitudImportaciones.Desktop.Assets.app_icon.ico");
        return s is not null ? new Icon(s) : SystemIcons.Application;
    });

    private static readonly ConcurrentDictionary<string, Image> CachedImages = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Retorna el ícono corporativo cacheado en memoria (sin recrear handles GDI+ en cada ventana).</summary>
    public static Icon LoadAppIcon() => CachedAppIcon.Value;

    /// <summary>Carga una imagen embebida y la mantiene en caché de proceso evitando fugas GDI+.</summary>
    public static Image? LoadEmbeddedImage(string resourceName)
    {
        if (string.IsNullOrWhiteSpace(resourceName)) return null;
        if (CachedImages.TryGetValue(resourceName, out Image? cached)) return cached;

        Assembly asm = typeof(AppTheme).Assembly;
        using Stream? s = asm.GetManifestResourceStream($"SolicitudImportaciones.Desktop.Assets.{resourceName}");
        if (s is null) return null;

        using Image tmp = Image.FromStream(s);
        Bitmap owned = new(tmp);
        if (CachedImages.TryAdd(resourceName, owned))
        {
            return owned;
        }

        owned.Dispose();
        return CachedImages[resourceName];
    }

    public static Button CreateButton(
        string text,
        IconKind icon,
        ButtonVariant variant,
        EventHandler onClick,
        string? tooltip = null,
        ToolTip? tipControl = null,
        int width = 0,
        int height = 33,
        Font? font = null)
    {
        (Color bg, Color fg, Color border, Color hover) = variant switch
        {
            ButtonVariant.Primary => (AccentCyan, Color.White, AccentCyan, Color.FromArgb(14, 116, 144)),
            ButtonVariant.Success => (AccentEmerald, Color.White, AccentEmerald, Color.FromArgb(4, 120, 87)),
            ButtonVariant.Warning => (AccentAmber, Color.White, AccentAmber, Color.FromArgb(180, 83, 9)),
            ButtonVariant.Danger => (AccentRed, Color.White, AccentRed, Color.FromArgb(185, 28, 28)),
            ButtonVariant.Gold => (Color.FromArgb(180, 140, 82), Color.White, AccentGold, Color.FromArgb(156, 118, 64)),
            ButtonVariant.GhostDark => (Color.FromArgb(17, 52, 82), Color.FromArgb(226, 232, 240), Color.FromArgb(30, 80, 115), Color.FromArgb(24, 72, 108)),
            _ => (Color.White, TextPrimary, CardBorder, Color.FromArgb(241, 245, 249))
        };

        string cleanText = text.Trim();
        int iconSize = height <= 30 ? 14 : 16;
        int finalH = Math.Max(height, 34);
        Font btnFont = font ?? FontButton;
        int measuredW = TextRenderer.MeasureText(
            cleanText,
            btnFont,
            new Size(int.MaxValue, finalH),
            TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + iconSize + 44;
        int finalW = width > 0 ? Math.Max(width, measuredW) : measuredW;

        Button btn = new()
        {
            Text = " " + cleanText,
            Image = IconFactory.GetIcon(icon, fg, iconSize),
            ImageAlign = ContentAlignment.MiddleLeft,
            TextAlign = ContentAlignment.MiddleLeft,
            TextImageRelation = TextImageRelation.ImageBeforeText,
            FlatStyle = FlatStyle.Flat,
            BackColor = bg,
            ForeColor = fg,
            Font = btnFont,
            Cursor = Cursors.Hand,
            Size = new Size(finalW, finalH),
            MinimumSize = new Size(finalW, finalH),
            Margin = new Padding(0, 0, 6, 4),
            Padding = new Padding(8, 0, 8, 0),
            AutoEllipsis = false,
            UseVisualStyleBackColor = false
        };

        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = border;
        btn.FlatAppearance.MouseOverBackColor = hover;
        btn.FlatAppearance.MouseDownBackColor = hover;
        btn.Click += onClick;

        if (tipControl is not null)
        {
            tipControl.SetToolTip(btn, string.IsNullOrWhiteSpace(tooltip) ? cleanText : tooltip);
        }

        return btn;
    }

    public static void StyleGrid(DataGridView grid, bool readOnly = true)
    {
        grid.ReadOnly = readOnly;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.AutoGenerateColumns = false;
        grid.BackgroundColor = CardSurface;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = Color.FromArgb(226, 232, 240);
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.EnableHeadersVisualStyles = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = true;
        grid.RowTemplate.Height = 29;
        grid.ColumnHeadersHeight = 34;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = SidebarDark,
            ForeColor = Color.White,
            SelectionBackColor = SidebarDark,
            SelectionForeColor = Color.White,
            Font = FontSmallBold,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(6, 0, 6, 0)
        };

        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = CardSurface,
            ForeColor = TextPrimary,
            Font = FontSmall,
            SelectionBackColor = GridSelRow,
            SelectionForeColor = TextPrimary,
            Padding = new Padding(6, 2, 6, 2)
        };

        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = GridAltRow,
            ForeColor = TextPrimary,
            Font = FontSmall,
            SelectionBackColor = GridSelRow,
            SelectionForeColor = TextPrimary,
            Padding = new Padding(6, 2, 6, 2)
        };
    }

    /// <summary>Carga masiva rápida sin parpadeo ni recálculo intermedio por fila en grillas WinForms.</summary>
    public static void PopulateGridFast(DataGridView grid, DataGridViewRow[] rows)
    {
        grid.SuspendLayout();
        try
        {
            grid.Rows.Clear();
            if (rows.Length > 0)
            {
                grid.Rows.AddRange(rows);
            }
        }
        finally
        {
            grid.ResumeLayout(performLayout: true);
        }
    }

    public static DataGridViewRow CreateStyledRow(DataGridView grid, object? tag, params object?[] values)
    {
        DataGridViewRow row = new();
        row.CreateCells(grid);
        for (int i = 0; i < values.Length && i < row.Cells.Count; i++)
        {
            row.Cells[i].Value = values[i];
        }

        row.Tag = tag;
        return row;
    }

    public static Panel CreateCard(string? title = null)
    {
        Panel card = new()
        {
            BackColor = CardSurface,
            Padding = new Padding(12),
            BorderStyle = BorderStyle.FixedSingle
        };

        if (!string.IsNullOrWhiteSpace(title))
        {
            Label lbl = new()
            {
                Text = title,
                Font = FontSection,
                ForeColor = SidebarDark,
                Dock = DockStyle.Top,
                Height = 26,
                TextAlign = ContentAlignment.MiddleLeft
            };
            card.Controls.Add(lbl);
        }

        return card;
    }

    public static TextBox CreateTextBox(int width = 180, string placeholder = "")
    {
        TextBox tb = new()
        {
            Width = width,
            Font = FontBody,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = placeholder
        };
        return tb;
    }

    public static ComboBox CreateComboBox(int width = 180)
    {
        ComboBox cb = new()
        {
            Width = width,
            Font = FontBody,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        return cb;
    }

    /// <summary>Normaliza un nombre sugerido de archivo eliminando caracteres inválidos para Windows.</summary>
    public static string SanitizeFileName(string? raw, string fallback = "Archivo")
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        HashSet<char> invalid = [.. Path.GetInvalidFileNameChars(), '/', '\\', ':', '*', '?', '"', '<', '>', '|'];
        StringBuilder sb = new(raw.Length);
        foreach (char ch in raw.Trim())
        {
            sb.Append(invalid.Contains(ch) ? '_' : ch);
        }

        string clean = sb.ToString().Trim(' ', '.', '_');
        if (clean.Length > 72)
        {
            clean = clean[..72].TrimEnd(' ', '.', '_');
        }

        return string.IsNullOrWhiteSpace(clean) ? fallback : clean;
    }

    /// <summary>Valida que una entrada textual sea numérica (permitiendo vacío como 0) usando el parser flexible de dominio.</summary>
    public static bool TryParseDecimalInput(string? raw, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(raw)) return true;

        string clean = raw.Trim();
        if (!clean.Any(char.IsDigit)) return false;

        foreach (char ch in clean)
        {
            if (!char.IsDigit(ch) && ch is not '.' and not ',' and not '-' and not '+' and not ' ')
            {
                return false;
            }
        }

        value = Domain.Services.DomainNormalizer.ParseFlexibleDecimal(clean);
        return true;
    }

    /// <summary>Copia texto al portapapeles tolerando bloqueos temporales de otras aplicaciones.</summary>
    public static bool CopyTextToClipboard(string? text, IWin32Window? owner = null)
    {
        if (string.IsNullOrEmpty(text)) return false;
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (Exception ex)
        {
            AppLogger.Warn($"No se pudo acceder al portapapeles: {ex.Message}");
            if (owner is not null)
            {
                MessageBox.Show(owner, $"El portapapeles está ocupado por otra aplicación.\nDetalle: {ex.Message}", "Portapapeles", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            return false;
        }
    }

    /// <summary>Ejecuta una acción asíncrona desde diálogos modales con bloqueo de botones, cursor y registro AppLogger.</summary>
    public static async Task RunDialogSafeAsync(Form dialog, string contextName, Func<Task> action, params Control?[] disableControls)
    {
        if (dialog.IsDisposed) return;
        foreach (Control? c in disableControls)
        {
            if (c is not null && !c.IsDisposed && !c.Enabled) return;
        }

        List<Control> disabled = [];
        foreach (Control? c in disableControls)
        {
            if (c is not null && !c.IsDisposed && c.Enabled)
            {
                c.Enabled = false;
                disabled.Add(c);
            }
        }

        Cursor? prevCursor = dialog.Cursor;
        dialog.Cursor = Cursors.WaitCursor;
        try
        {
            await action();
        }
        catch (UnauthorizedAccessException ex)
        {
            AppLogger.Warn($"[{contextName}] Acceso restringido: {ex.Message}");
            MessageBox.Show(dialog, ex.Message, "Acceso Restringido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (ArgumentException ex)
        {
            AppLogger.Warn($"[{contextName}] Validación: {ex.Message}");
            MessageBox.Show(dialog, ex.Message, "Validación de Datos", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (InvalidOperationException ex)
        {
            AppLogger.Warn($"[{contextName}] Operación no permitida: {ex.Message}");
            MessageBox.Show(dialog, ex.Message, "Operación No Permitida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Error en {contextName}", ex);
            MessageBox.Show(dialog, $"Ocurrió un error inesperado:\n{ex.Message}", "Error del Sistema", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!dialog.IsDisposed)
            {
                dialog.Cursor = prevCursor ?? Cursors.Default;
                foreach (Control c in disabled)
                {
                    if (!c.IsDisposed) c.Enabled = true;
                }
            }
        }
    }
}
