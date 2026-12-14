using System.Drawing.Printing;
using System.Globalization;
using System.Text;
using SolicitudImportaciones.Desktop.Forms;
using SolicitudImportaciones.Desktop.Printing;
using SolicitudImportaciones.Desktop.Theme;

namespace SolicitudImportaciones.Desktop.Helpers;

/// <summary>Descriptor declarativo para ítems de menú contextual con icono y control RBAC dinámico.</summary>
public sealed record ContextMenuEntry(
    string Text,
    IconKind Icon,
    Action Execute,
    Func<bool>? CanExecute = null,
    bool SeparatorBefore = false);

/// <summary>
/// Constructor unificado de menús contextuales (clic derecho) para todos los grillas y formularios:
/// Visualizar ficha, Previsualizar impresión, Imprimir directo, CRUD completo y utilidades de portapapeles.
/// </summary>
public static class ContextMenuHelper
{
    public static ContextMenuStrip AttachGridMenu(
        DataGridView grid,
        Control owner,
        Func<string> docTitle,
        Func<string> docSubtitle,
        Action<DataGridViewRow>? onVisualizar = null,
        Func<PrintDocument>? customDocFactory = null,
        Action? onRefresh = null,
        params ContextMenuEntry[] crudAndExtraActions)
    {
        ContextMenuStrip menu = new() { ShowImageMargin = true, Font = AppTheme.FontSmall };
        List<(ToolStripMenuItem Item, Func<bool>? CanExecute)> dynamicItems = [];

        ToolStripMenuItem miVis = CreateItem("Visualizar Ficha / Detalle...", IconKind.Info, () =>
        {
            if (grid.CurrentRow is null || grid.CurrentRow.IsNewRow) return;
            if (onVisualizar is not null)
            {
                onVisualizar(grid.CurrentRow);
            }
            else
            {
                EntityPreviewDialog.ShowRowPreview(owner, grid.CurrentRow, docTitle(), docSubtitle(), customDocFactory);
            }
        });
        ToolStripMenuItem miPrevFicha = CreateItem("Previsualizar Ficha...", IconKind.Report, () =>
        {
            if (grid.CurrentRow is null || grid.CurrentRow.IsNewRow) return;
            IReadOnlyList<(string Campo, string Valor)> fields = EntityPreviewDialog.ExtractFieldsFromRow(grid.CurrentRow);
            DirectPrintService.ShowPrintPreviewFicha(owner, docTitle(), docSubtitle(), fields, grid);
        });
        ToolStripMenuItem miPrintFicha = CreateItem("Imprimir Ficha Directo...", IconKind.Print, () =>
        {
            if (grid.CurrentRow is null || grid.CurrentRow.IsNewRow) return;
            IReadOnlyList<(string Campo, string Valor)> fields = EntityPreviewDialog.ExtractFieldsFromRow(grid.CurrentRow);
            DirectPrintService.PrintFichaDirect(owner, docTitle(), docSubtitle(), fields, grid);
        });
        ToolStripMenuItem miPrevGrid = CreateItem("Previsualizar Tabla / Grilla...", IconKind.Report, () =>
            DirectPrintService.ShowPrintPreviewGrid(owner, grid, docTitle(), docSubtitle()));
        ToolStripMenuItem miPrintGrid = CreateItem("Imprimir Tabla / Grilla Directo...", IconKind.Print, () =>
            DirectPrintService.PrintGridDirect(owner, grid, docTitle(), docSubtitle()));

        menu.Items.Add(miVis);
        menu.Items.Add(miPrevFicha);
        menu.Items.Add(miPrintFicha);
        dynamicItems.Add((miVis, () => grid.CurrentRow is not null && !grid.CurrentRow.IsNewRow));
        dynamicItems.Add((miPrevFicha, () => grid.CurrentRow is not null && !grid.CurrentRow.IsNewRow));
        dynamicItems.Add((miPrintFicha, () => grid.CurrentRow is not null && !grid.CurrentRow.IsNewRow));

        if (customDocFactory is not null)
        {
            ToolStripMenuItem miPrevDoc = CreateItem("Previsualizar Documento Oficial...", IconKind.Order, () =>
            {
                using PrintDocument doc = customDocFactory();
                DirectPrintService.ShowPreviewDialog(owner, doc, $"Vista Previa — {docTitle()}");
            });
            ToolStripMenuItem miPrintDoc = CreateItem("Imprimir Documento Oficial Directo...", IconKind.Print, () =>
            {
                using PrintDocument doc = customDocFactory();
                DirectPrintService.PrintWithDialog(owner, doc);
            });
            menu.Items.Add(miPrevDoc);
            menu.Items.Add(miPrintDoc);
        }

        menu.Items.Add(miPrevGrid);
        menu.Items.Add(miPrintGrid);

        if (crudAndExtraActions.Length > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
            foreach (ContextMenuEntry act in crudAndExtraActions)
            {
                if (act.SeparatorBefore)
                {
                    menu.Items.Add(new ToolStripSeparator());
                }

                ToolStripMenuItem item = CreateItem(act.Text, act.Icon, act.Execute);
                menu.Items.Add(item);
                if (act.CanExecute is not null)
                {
                    dynamicItems.Add((item, act.CanExecute));
                }
            }
        }

        menu.Items.Add(new ToolStripSeparator());
        ToolStripMenuItem miCopyCell = CreateItem("Copiar Valor de Celda", IconKind.Copy, () => CopyCurrentCell(grid, owner));
        ToolStripMenuItem miCopyRow = CreateItem("Copiar Fila Completa", IconKind.Copy, () => CopyCurrentRow(grid, owner));
        menu.Items.Add(miCopyCell);
        menu.Items.Add(miCopyRow);
        dynamicItems.Add((miCopyCell, () => grid.CurrentCell?.Value is not null));
        dynamicItems.Add((miCopyRow, () => grid.CurrentRow is not null && !grid.CurrentRow.IsNewRow));

        if (onRefresh is not null)
        {
            ToolStripMenuItem miRef = CreateItem("Actualizar Lista", IconKind.Refresh, onRefresh);
            menu.Items.Add(miRef);
        }

        menu.Opening += (_, _) =>
        {
            foreach ((ToolStripMenuItem item, Func<bool>? canExec) in dynamicItems)
            {
                item.Enabled = canExec is null || canExec();
            }
        };

        // Seleccionar automáticamente la fila bajo el puntero antes de abrir el menú contextual
        grid.CellMouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count) return;
            DataGridViewRow clickedRow = grid.Rows[e.RowIndex];
            if (!clickedRow.Selected)
            {
                grid.ClearSelection();
                clickedRow.Selected = true;
            }

            int colIdx = e.ColumnIndex >= 0 && e.ColumnIndex < grid.Columns.Count && grid.Columns[e.ColumnIndex].Visible
                ? e.ColumnIndex
                : FirstVisibleColumnIndex(grid);
            if (colIdx >= 0)
            {
                grid.CurrentCell = clickedRow.Cells[colIdx];
            }
        };

        grid.ContextMenuStrip = menu;
        grid.Disposed += (_, _) => menu.Dispose();
        return menu;
    }

    public static ContextMenuStrip AttachContainerMenu(
        Control surface,
        Control owner,
        string title,
        Func<string> subtitle,
        Func<IReadOnlyList<(string Campo, string Valor)>> fieldsProvider,
        Func<PrintDocument>? customDocFactory = null,
        params ContextMenuEntry[] crudAndExtraActions)
    {
        ContextMenuStrip menu = new() { ShowImageMargin = true, Font = AppTheme.FontSmall };
        List<(ToolStripMenuItem Item, Func<bool>? CanExecute)> dynamicItems = [];

        ToolStripMenuItem miVis = CreateItem("Visualizar Ficha del Formulario...", IconKind.Info, () =>
        {
            IReadOnlyList<(string Campo, string Valor)> fields = fieldsProvider();
            using EntityPreviewDialog dlg = new(title, subtitle(), fields, null, customDocFactory);
            dlg.ShowDialog(owner);
        });
        ToolStripMenuItem miPrevFicha = CreateItem("Previsualizar Ficha...", IconKind.Report, () =>
            DirectPrintService.ShowPrintPreviewFicha(owner, title, subtitle(), fieldsProvider()));
        ToolStripMenuItem miPrintFicha = CreateItem("Imprimir Ficha Directo...", IconKind.Print, () =>
            DirectPrintService.PrintFichaDirect(owner, title, subtitle(), fieldsProvider()));

        menu.Items.AddRange([miVis, miPrevFicha, miPrintFicha]);
        if (customDocFactory is not null)
        {
            ToolStripMenuItem miPrevDoc = CreateItem("Previsualizar Documento Oficial...", IconKind.Order, () =>
            {
                using PrintDocument doc = customDocFactory();
                DirectPrintService.ShowPreviewDialog(owner, doc, $"Vista Previa — {title}");
            });
            ToolStripMenuItem miPrintDoc = CreateItem("Imprimir Documento Oficial Directo...", IconKind.Print, () =>
            {
                using PrintDocument doc = customDocFactory();
                DirectPrintService.PrintWithDialog(owner, doc);
            });
            menu.Items.AddRange([miPrevDoc, miPrintDoc]);
        }

        if (crudAndExtraActions.Length > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
            foreach (ContextMenuEntry act in crudAndExtraActions)
            {
                if (act.SeparatorBefore) menu.Items.Add(new ToolStripSeparator());
                ToolStripMenuItem item = CreateItem(act.Text, act.Icon, act.Execute);
                menu.Items.Add(item);
                if (act.CanExecute is not null) dynamicItems.Add((item, act.CanExecute));
            }
        }

        menu.Opening += (_, _) =>
        {
            foreach ((ToolStripMenuItem item, Func<bool>? canExec) in dynamicItems)
            {
                item.Enabled = canExec is null || canExec();
            }
        };

        AssignRecursiveSurfaceMenu(surface, menu);
        surface.Disposed += (_, _) => menu.Dispose();
        return menu;
    }

    private static void AssignRecursiveSurfaceMenu(Control control, ContextMenuStrip menu)
    {
        if (control is DataGridView or TextBoxBase or ComboBox or NumericUpDown or DateTimePicker or CheckedListBox)
        {
            return;
        }

        if (control.ContextMenuStrip is null)
        {
            control.ContextMenuStrip = menu;
        }

        foreach (Control child in control.Controls)
        {
            AssignRecursiveSurfaceMenu(child, menu);
        }
    }

    private static ToolStripMenuItem CreateItem(string text, IconKind icon, Action execute)
    {
        ToolStripMenuItem item = new(text, IconFactory.GetIcon(icon, AppTheme.SidebarDark, 16));
        item.Click += (_, _) => execute();
        return item;
    }

    private static int FirstVisibleColumnIndex(DataGridView grid)
    {
        for (int i = 0; i < grid.Columns.Count; i++)
        {
            if (grid.Columns[i].Visible) return i;
        }

        return -1;
    }

    private static void CopyCurrentCell(DataGridView grid, Control owner)
    {
        if (grid.CurrentCell is null) return;
        object? v = grid.CurrentCell.FormattedValue ?? grid.CurrentCell.Value;
        string s = Convert.ToString(v, CultureInfo.CurrentCulture) ?? string.Empty;
        AppTheme.CopyTextToClipboard(s, owner);
    }

    private static void CopyCurrentRow(DataGridView grid, Control owner)
    {
        if (grid.CurrentRow is null || grid.CurrentRow.IsNewRow) return;
        StringBuilder sb = new();
        for (int i = 0; i < grid.Columns.Count; i++)
        {
            if (!grid.Columns[i].Visible) continue;
            if (sb.Length > 0) sb.Append('\t');
            object? v = grid.CurrentRow.Cells[i].FormattedValue ?? grid.CurrentRow.Cells[i].Value;
            sb.Append(Convert.ToString(v, CultureInfo.CurrentCulture));
        }

        AppTheme.CopyTextToClipboard(sb.ToString(), owner);
    }
}
