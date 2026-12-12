namespace Liberty.Game.Server;

public class CreateGuidedPacket
{
    public uint Id;
    public Vector Position;
    public Quaternion Orientation;
    public uint TargetId;
    public ushort TargetSubObject;
    public uint ArchetypeId;
    public uint OwnerId;
    public ushort LauncherId;
}
