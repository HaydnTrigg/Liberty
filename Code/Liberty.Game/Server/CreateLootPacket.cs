using Liberty.Game.Server.Space;

namespace Liberty.Game.Server;

public class CreateLootPacket
{
    public CreateLootPacket()
    {
        Count = 0;
    }

    public ObjectId OwnerId;
    public LootKind Kind;
    public CreateLootItem[] Items = [];
    public byte Count;
}
