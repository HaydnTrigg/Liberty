namespace Liberty.Game.Server;

public class LaunchPacket
{
    public ObjectId Ship;
    public ObjectId DockObject;
    public uint DockIndex;
    public Quaternion Orientation;
    public Vector Position;
}
