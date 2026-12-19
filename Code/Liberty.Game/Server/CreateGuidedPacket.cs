namespace Liberty.Game.Server;

public class CreateGuidedPacket() : Packet(PacketType.CreateGuided)
{
    public ObjectId Id;
    public Vector Position;
    public Quaternion Orientation;
    public ObjectId TargetId;
    public ushort TargetSubObject;
    public ArchetypeId ArchetypeId;
    public ObjectId OwnerId;
    public ushort LauncherId;

    protected override void Transfer()
    {
        TransferSmall(ref ArchetypeId);
        Transfer(ref OwnerId);
        Transfer(ref LauncherId);
        Transfer(ref TargetId);
        Transfer(ref TargetSubObject);
        Transfer(ref Id);
        Transfer(ref Position);
        TransferPacked(ref Orientation);
    }
}
