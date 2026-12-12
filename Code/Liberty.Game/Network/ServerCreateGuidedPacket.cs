namespace Liberty.Game.Network;

public class ServerCreateGuidedPacket : Packet
{
    public uint ArchetypeId = 0;
    public uint OwnerId = 0;
    public ushort LauncherId = 0;
    public uint TargetId = 0;
    public ushort TargetSubObject = 0;
    public uint Id = 0;
    public PacketVector Position;
    public PacketQuaternion Orientation = new();

    public ServerCreateGuidedPacket()
    {
        SetType(ServerPacketType.CreateGuided);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt16(Archetype.LargeIdToSmallId(ArchetypeId)) ||
            !WriteUInt32(OwnerId) ||
            !WriteUInt16(LauncherId) ||
            !WriteUInt32(TargetId) ||
            !WriteUInt16(TargetSubObject) ||
            !WriteUInt32(Id) ||
            !WriteVector(Position) ||
            !WriteSByte(PackUnit(Orientation.X)) ||
            !WriteSByte(PackUnit(Orientation.Y)) ||
            !WriteSByte(PackUnit(Orientation.Z)) ||
            !WriteSByte(PackUnit(Orientation.W)))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        ushort smallArchetypeId = 0;
        if (!ReadUInt16(ref smallArchetypeId))
        {
            return Cursor.Error;
        }
        ArchetypeId = Archetype.SmallIdToLargeId(smallArchetypeId);

        sbyte packedX = 0;
        sbyte packedY = 0;
        sbyte packedZ = 0;
        sbyte packedW = 0;
        if (!ReadUInt32(ref OwnerId) ||
            !ReadUInt16(ref LauncherId) ||
            !ReadUInt32(ref TargetId) ||
            !ReadUInt16(ref TargetSubObject) ||
            !ReadUInt32(ref Id) ||
            !ReadVector(ref Position) ||
            !ReadSByte(ref packedX) ||
            !ReadSByte(ref packedY) ||
            !ReadSByte(ref packedZ) ||
            !ReadSByte(ref packedW))
        {
            return Cursor.Error;
        }
        Orientation.X = UnpackUnit(packedX);
        Orientation.Y = UnpackUnit(packedY);
        Orientation.Z = UnpackUnit(packedZ);
        Orientation.W = UnpackUnit(packedW);
        return EndRead(ref read);
    }
}
