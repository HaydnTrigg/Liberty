namespace Liberty.Game.Network;

public class ServerCreateCountermeasurePacket : Packet
{
    public uint ArchetypeId = 0;
    public uint Id = 0;
    public uint OwnerId = 0;
    public ushort LauncherId = 0;
    public PacketQuaternion Orientation = new();
    public PacketVector Position;
    public PacketVector Velocity;
    public PacketVector AngularVelocity;

    public ServerCreateCountermeasurePacket()
    {
        LauncherId = SubObjectIds.None;
        SetType(ServerPacketType.CreateCountermeasure);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(ArchetypeId) ||
            !WriteUInt32(Id) ||
            !WriteUInt32(OwnerId) ||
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

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref ArchetypeId) ||
            !ReadUInt32(ref Id) ||
            !ReadUInt32(ref OwnerId) ||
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
