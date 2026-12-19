namespace Liberty.Game.Server;

public class SystemSwitchInPacket() : Packet(PacketType.SystemSwitchIn)
{
    public ObjectId Ship;
    public ObjectType GateType;
    public Vector Position;
    public Quaternion Orientation;

    protected override void Transfer()
    {
        Transfer(ref Ship);
        TransferEnum(ref GateType);
        Transfer(ref Position);
        Transfer(ref Orientation);
    }
}
