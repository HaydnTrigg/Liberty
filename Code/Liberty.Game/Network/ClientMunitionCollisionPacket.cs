namespace Liberty.Game.Network;

public class ClientMunitionCollisionPacket : Packet
{
    public ArchetypeId Munition = ArchetypeId.None;
    public ObjectId Attacker = ObjectId.None;
    public ObjectId Target = ObjectId.None;
    public ushort SubObject = 0;

    public ClientMunitionCollisionPacket()
    {
        SubObject = SubObjectIds.None;
        SetType(PacketType.MunitionCollision);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Munition) ||
            !WriteId(Attacker) ||
            !WriteId(Target) ||
            !WriteUInt16(SubObject))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadId(ref Munition) ||
            !ReadId(ref Attacker) ||
            !ReadId(ref Target) ||
            !ReadUInt16(ref SubObject))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
