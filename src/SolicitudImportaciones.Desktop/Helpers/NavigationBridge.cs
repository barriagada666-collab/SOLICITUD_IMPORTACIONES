using SolicitudImportaciones.Desktop.Controls;
using SolicitudImportaciones.Domain.Entities;

namespace SolicitudImportaciones.Desktop.Helpers;

/// <summary>Puente de navegación entre módulos para flujos cruzados (PE/TE ⇄ Moderación ⇄ Proformas ⇄ Cotización ⇄ Recepción).</summary>
public interface INavigationBridge
{
    void NavigateTo(int tabIndex);
    void NavigateToModule<T>() where T : TabControlBase;
    void SendItemsToQuote(IReadOnlyList<ItemTransferenciaPedido> items);
    void SendItemsToNewOrder(IReadOnlyList<ItemTransferenciaPedido> items, string? proveedor = null);
    void SendItemsToModifyOrder(IReadOnlyList<ItemTransferenciaPedido> items);
    void OpenOrderInEditor(string idPedido);
    void OpenReceptionForOrder(string idPedido);
}
