namespace Liberty.Game.Server;

public class CreateGuidedPacket
{
    public ObjectId Id;
    public Vector Position;
    public Quaternion Orientation;
    public ObjectId TargetId;
    public ushort TargetSubObject;
    public ArchetypeId ArchetypeId;
    public ObjectId OwnerId;
    public ushort LauncherId;
}
