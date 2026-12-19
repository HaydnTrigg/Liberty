namespace Liberty.Game.Server;

public class LaunchPacket() : Packet(PacketType.Launch)
{
    public ObjectId Ship;
    public ObjectId DockObject;
    public uint DockIndex;
    public Quaternion Orientation;
    public Vector Position;

    protected override void Transfer()
    {
        Transfer(ref Ship);
        Transfer(ref DockObject);
        Transfer(ref DockIndex);
        Transfer(ref Position);
        Transfer(ref Orientation);
    }
}
