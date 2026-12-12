namespace Liberty.Game.Server;

public class NewShipInfo
{
    public NewShipInfo()
    {
        FlaggedClient = 0;
    }

    public ShipCreateInfo Info = new();
    public SubObjectIds.EquipmentIdMaker EquipmentIdMaker = new();
    public uint FlaggedClient;
}
