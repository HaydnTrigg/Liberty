namespace Liberty.Game.Server;

public class DestroyObjectPacket() : Packet(PacketType.DestroyObject)
{
    public ObjectId Id;
    public DestroyType Destruction;

    protected override void Transfer()
    {
        Transfer(ref Id);
        TransferEnum(ref Destruction);
    }
}
