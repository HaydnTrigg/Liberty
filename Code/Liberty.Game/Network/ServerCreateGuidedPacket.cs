namespace Liberty.Game.Network;

public class ServerCreateGuidedPacket : Packet
{
    public ArchetypeId ArchetypeId = ArchetypeId.None;
    public ObjectId OwnerId = ObjectId.None;
    public ushort LauncherId = 0;
    public ObjectId TargetId = ObjectId.None;
    public ushort TargetSubObject = 0;
    public ObjectId Id = ObjectId.None;
    public PacketVector Position;
    public PacketQuaternion Orientation = new();

    public ServerCreateGuidedPacket()
    {
        SetType(PacketType.CreateGuided);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt16(Archetype.LargeIdToSmallId(ArchetypeId)) ||
            !WriteId(OwnerId) ||
            !WriteUInt16(LauncherId) ||
            !WriteId(TargetId) ||
            !WriteUInt16(TargetSubObject) ||
            !WriteId(Id) ||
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

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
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
        if (!ReadId(ref OwnerId) ||
            !ReadUInt16(ref LauncherId) ||
            !ReadId(ref TargetId) ||
            !ReadUInt16(ref TargetSubObject) ||
            !ReadId(ref Id) ||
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
