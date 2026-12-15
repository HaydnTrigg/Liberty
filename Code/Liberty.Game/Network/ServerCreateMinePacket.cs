namespace Liberty.Game.Network;

public class ServerCreateMinePacket : Packet
{
    public ObjectId Id = ObjectId.None;
    public ArchetypeId ArchetypeId = ArchetypeId.None;
    public ObjectId OwnerId = ObjectId.None;
    public ushort LauncherId = 0;
    public PacketQuaternion Orientation = new();
    public PacketVector Position;
    public PacketVector Velocity;
    public PacketVector AngularVelocity;

    public ServerCreateMinePacket()
    {
        SetType(PacketType.CreateMine);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Id) ||
            !WriteUInt16(Archetype.LargeIdToSmallId(ArchetypeId)) ||
            !WriteId(OwnerId) ||
            !WriteUInt16(LauncherId) ||
            !WriteVector(Position))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort smallArchetypeId = 0;
        if (!ReadId(ref Id) ||
            !ReadUInt16(ref smallArchetypeId))
        {
            return Cursor.Error;
        }
        ArchetypeId = Archetype.SmallIdToLargeId(smallArchetypeId);

        if (!ReadId(ref OwnerId) ||
            !ReadUInt16(ref LauncherId) ||
            !ReadVector(ref Position))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
