namespace Liberty.Game.Server;

public class CreateMinePacket
{
    public CreateMinePacket()
    {
        Id = 0;
        ArchetypeId = 0;
        OwnerId = 0;
        LauncherId = SubObjectIds.None;
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Velocity = new Vector(0.0f, 0.0f, 0.0f);
        AngularVelocity = new Vector(0.0f, 0.0f, 0.0f);
    }

    public uint Id;
    public uint ArchetypeId;
    public uint OwnerId;
    public ushort LauncherId;
    public Vector Position;
    public Quaternion Orientation;
    public Vector Velocity;
    public Vector AngularVelocity;
}
