namespace Liberty.Game.Server;

public class SystemSwitchInPacket
{
    public ObjectId Ship;
    public ObjectType GateType;
    public Vector Position;
    public Quaternion Orientation;
}
