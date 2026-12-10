
namespace Liberty.Client;

public partial class ShipEquipmentModels
{
    public HardpointSummary? hardpoints;
    public int count;
    public StdVector<int> instances = new();
    public StdVector<MaterialLibEntry?> materials = new();
    public HardpointLights lights = new();
}

public partial class InfocardMapEntry
{
    public uint infocard;
    public int tradesEquipment;
    public int tradesGoods;
    public int tradesShips;
}
