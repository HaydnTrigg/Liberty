using Liberty.Game.Server.Space;

namespace Liberty.Game.Server;

public class CreateLootPacket
{
    public ObjectId OwnerId;
    public LootKind Kind;
    public CreateLootItem[] Items = [];
    public byte Count;
}
