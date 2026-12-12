namespace Liberty.Game.Server;

public class ItemTractoredPacket
{
    public ItemTractoredPacket()
    {
        Loot = 0;
        Ship = 0;
        Tractor = SubObjectIds.None;
        Count = 0;
    }

    public uint Loot;
    public uint Ship;
    public ushort Tractor;
    public ushort Count;
}
