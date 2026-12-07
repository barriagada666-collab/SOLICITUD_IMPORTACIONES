namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Grilla con doble búfer hardware para scroll fluido sin parpadeos.</summary>
public sealed class DoubleBufferedDataGridView : DataGridView
{
    public DoubleBufferedDataGridView()
    {
        DoubleBuffered = true;
    }
}
