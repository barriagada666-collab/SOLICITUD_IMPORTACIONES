using SolicitudImportaciones.Domain.Entities;

namespace SolicitudImportaciones.Desktop.Helpers;

/// <summary>Puente de navegación entre módulos para flujos cruzados (PE/TE ⇄ Moderación ⇄ SAP ⇄ Cotización ⇄ Recepción).</summary>
public interface INavigationBridge
{
    void NavigateTo(int tabIndex);
    void SendItemsToQuote(IReadOnlyList<ItemConsultaStock> items);
    void SendItemsToNewOrder(IReadOnlyList<ItemConsultaStock> items, string? proveedor = null);
    void SendItemsToModifyOrder(IReadOnlyList<ItemConsultaStock> items);
    void OpenOrderInEditor(string idPedido);
    void OpenReceptionForOrder(string idPedido);
}
