namespace Liberty.Game.Server;

public class NewShipInfo
{
    public NewShipInfo()
    {
        FlaggedClient = ClientId.None;
    }

    public ShipCreateInfo Info = new();
    public SubObjectIds.EquipmentIdMaker EquipmentIdMaker = new();
    public ClientId FlaggedClient;
}
