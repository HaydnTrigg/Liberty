namespace Liberty.Game.Server;

public class CreateLootPacket
{
    public CreateLootPacket()
    {
        Items = null;
        Count = 0;
    }

    public uint OwnerId;
    public uint Kind;
    public CreateLootItem[]? Items;
    public byte Count;
}
