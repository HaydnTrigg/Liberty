namespace Liberty.Game.Server;

public class SystemSwitchOutPacket() : Packet(PacketType.SystemSwitchOut)
{
    public ObjectId Ship;
    public ObjectId Gate;

    protected override void Transfer()
    {
        Transfer(ref Ship);
        Transfer(ref Gate);
    }
}
