namespace Liberty.Game.Server;

public class SetCameraPacket() : Packet(PacketType.SetCamera)
{
    public Vector Position;
    public Quaternion Orientation;

    protected override void Transfer()
    {
        Transfer(ref Position);
        Transfer(ref Orientation);
    }
}
