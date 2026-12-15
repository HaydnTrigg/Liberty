namespace Liberty.Game.Server;

public class CreateMinePacket
{
    public CreateMinePacket()
    {
        Id = ObjectId.None;
        ArchetypeId = ArchetypeId.None;
        OwnerId = ObjectId.None;
        LauncherId = SubObjectIds.None;
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Velocity = new Vector(0.0f, 0.0f, 0.0f);
        AngularVelocity = new Vector(0.0f, 0.0f, 0.0f);
    }

    public ObjectId Id;
    public ArchetypeId ArchetypeId;
    public ObjectId OwnerId;
    public ushort LauncherId;
    public Vector Position;
    public Quaternion Orientation;
    public Vector Velocity;
    public Vector AngularVelocity;
}
