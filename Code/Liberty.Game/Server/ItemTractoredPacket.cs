namespace Liberty.Game.Server;

public class ItemTractoredPacket
{
    public ItemTractoredPacket()
    {
        Loot = ObjectId.None;
        Ship = ObjectId.None;
        Tractor = SubObjectIds.None;
        Count = 0;
    }

    public ObjectId Loot;
    public ObjectId Ship;
    public ushort Tractor;
    public ushort Count;
}
