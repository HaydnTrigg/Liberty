namespace Liberty.Game.Network;

public class ServerCreateMinePacket : Packet
{
    public uint Id = 0;
    public uint ArchetypeId = 0;
    public uint OwnerId = 0;
    public ushort LauncherId = 0;
    public PacketQuaternion Orientation = new();
    public PacketVector Position;
    public PacketVector Velocity;
    public PacketVector AngularVelocity;

    public ServerCreateMinePacket()
    {
        SetType(ServerPacketType.CreateMine);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Id) ||
            !WriteUInt16(Archetype.LargeIdToSmallId(ArchetypeId)) ||
            !WriteUInt32(OwnerId) ||
            !WriteUInt16(LauncherId) ||
            !WriteVector(Position))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort smallArchetypeId = 0;
        if (!ReadUInt32(ref Id) ||
            !ReadUInt16(ref smallArchetypeId))
        {
            return Cursor.Error;
        }
        ArchetypeId = Archetype.SmallIdToLargeId(smallArchetypeId);

        if (!ReadUInt32(ref OwnerId) ||
            !ReadUInt16(ref LauncherId) ||
            !ReadVector(ref Position))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
