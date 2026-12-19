namespace Liberty.Game.Server.Messages;

public sealed class LootCreatedMessage : ControllerMessage
{
    public ObjectId Id;
    public ObjectId Owner;
    public GoodId Good;
    public uint Units;
}
