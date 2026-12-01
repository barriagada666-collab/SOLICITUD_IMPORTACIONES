namespace SolicitudImportaciones.Desktop.Controls;

/// <summary>Grilla con doble búfer hardware para scroll fluido sin parpadeos.</summary>
public sealed class DoubleBufferedDataGridView : DataGridView
{
    public DoubleBufferedDataGridView()
    {
        DoubleBuffered = true;
    }
}

/// <summary>Panel con doble búfer para tarjetas y layouts responsivos.</summary>
public sealed class DoubleBufferedPanel : Panel
{
    public DoubleBufferedPanel()
    {
        DoubleBuffered = true;
    }
}
