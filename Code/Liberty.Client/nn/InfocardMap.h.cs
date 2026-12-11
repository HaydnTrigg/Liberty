
using System.Collections.Generic;
namespace Liberty.Client;

public partial class ShipEquipmentModels
{
    public HardpointSummary? hardpoints;
    public int count;
    public int[] instances = [];
    public List<MaterialLibEntry?> materials = [];
    public HardpointLights lights = new();
}

public partial class InfocardMapEntry
{
    public uint infocard;
    public int tradesEquipment;
    public int tradesGoods;
    public int tradesShips;
}
