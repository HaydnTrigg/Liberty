
namespace Liberty.Client;

public partial class InventoryItems
{
    public ShipViewControl? view;
    public TextControl? name;
    public WinControl? hull;
    public WinControl? frame;
    public WinControl? toggle;
    public WinControl? info;
    public uint archID;
    public EquipDescList equipment = new();
    public bool damaged;
}
