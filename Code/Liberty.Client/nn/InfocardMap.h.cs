
namespace Liberty.Client;

public partial class ShipEquipmentModels
{
    public HardpointSummary? hardpoints;
    public int count;
    public StdVector<int> instances = new();
    public StdVector<uint> equipment = new();
    public StdVector<MaterialLibEntry?> materials = new();
    public HardpointLights lights = new();
}

public partial class InfocardMapEntry
{
    public uint infocard;
    public int flag1;
    public int flag2;
    public int flag3;
}
