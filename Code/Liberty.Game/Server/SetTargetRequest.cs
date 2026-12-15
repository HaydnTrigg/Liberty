namespace Liberty.Game.Server;

public class SetTargetRequest
{
    public ObjectId Ship;
    public ushort Slot;
    public ObjectId Target;
    public ushort SubObjectId;
}
