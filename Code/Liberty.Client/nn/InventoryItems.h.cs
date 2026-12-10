
namespace Liberty.Client;

public partial class InventoryItems
{
    public ShipViewControl? view;
    public WinControl? info;
    public uint archID;
    public EquipDescList equipment = new();
}
