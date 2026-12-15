namespace Liberty.Game.Server;

public class DestroyObjectPacket
{
    public DestroyObjectPacket()
    {
        Id = ObjectId.None;
        Type = DestroyType.Vanish;
    }

    public ObjectId Id;
    public DestroyType Type;
}
