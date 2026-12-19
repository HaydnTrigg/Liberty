namespace Liberty.Game.Server;

public class CreateMinePacket() : Packet(PacketType.CreateMine)
{
    public ObjectId Id;
    public ArchetypeId ArchetypeId;
    public ObjectId OwnerId;
    public ushort LauncherId;
    public Vector Position;
    public Quaternion Orientation = Quaternion.Identity;
    public Vector Velocity;
    public Vector AngularVelocity;

    protected override void Transfer()
    {
        if (Type == PacketType.CreateMine)
        {
            Transfer(ref Id);
            TransferSmall(ref ArchetypeId);
            Transfer(ref OwnerId);
            Transfer(ref LauncherId);
            Transfer(ref Position);
            return;
        }
        Transfer(ref ArchetypeId);
        Transfer(ref Id);
        Transfer(ref OwnerId);
        Transfer(ref LauncherId);
        Transfer(ref Orientation);
        Transfer(ref Position);
        Transfer(ref Velocity);
        Transfer(ref AngularVelocity);
    }
}
