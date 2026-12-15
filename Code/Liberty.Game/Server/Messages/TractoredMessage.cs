namespace Liberty.Game.Server.Messages;

public sealed class TractoredMessage : ControllerMessage
{
    public ObjectId Loot;
    public ObjectId Ship;
    public ushort CargoId;
    public GoodId Good;
    public uint Count;
}
