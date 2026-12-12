namespace Liberty.Game.Network;

public class ClientMunitionCollisionPacket : Packet
{
    public uint Munition = 0;
    public uint Attacker = 0;
    public uint Target = 0;
    public ushort SubObject = 0;

    public ClientMunitionCollisionPacket()
    {
        SubObject = SubObjectIds.None;
        SetType(ClientPacketType.MunitionCollision);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Munition) ||
            !WriteUInt32(Attacker) ||
            !WriteUInt32(Target) ||
            !WriteUInt16(SubObject))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Munition) ||
            !ReadUInt32(ref Attacker) ||
            !ReadUInt32(ref Target) ||
            !ReadUInt16(ref SubObject))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
