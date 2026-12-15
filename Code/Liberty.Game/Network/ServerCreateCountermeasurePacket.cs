namespace Liberty.Game.Network;

public class ServerCreateCountermeasurePacket : Packet
{
    public ArchetypeId ArchetypeId = ArchetypeId.None;
    public ObjectId Id = ObjectId.None;
    public ObjectId OwnerId = ObjectId.None;
    public ushort LauncherId = 0;
    public PacketQuaternion Orientation = new();
    public PacketVector Position;
    public PacketVector Velocity;
    public PacketVector AngularVelocity;

    public ServerCreateCountermeasurePacket()
    {
        LauncherId = SubObjectIds.None;
        SetType(PacketType.CreateCountermeasure);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(ArchetypeId) ||
            !WriteId(Id) ||
            !WriteId(OwnerId) ||
            !WriteUInt16(LauncherId) ||
            !WriteQuaternion(Orientation) ||
            !WriteVector(Position) ||
            !WriteVector(Velocity) ||
            !WriteVector(AngularVelocity))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref ArchetypeId) ||
            !ReadId(ref Id) ||
            !ReadId(ref OwnerId) ||
            !ReadUInt16(ref LauncherId) ||
            !ReadQuaternion(ref Orientation) ||
            !ReadVector(ref Position) ||
            !ReadVector(ref Velocity) ||
            !ReadVector(ref AngularVelocity))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
