namespace Liberty.Game.Network;

public class ClientObjectCollisionPacket : Packet
{
    public uint Target = 0;
    public ushort SubObject = 0;
    public uint Attacker = 0;
    public float Damage = 0.0f;

    public ClientObjectCollisionPacket()
    {
        SetType(ClientPacketType.ObjectCollision);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Target) ||
            !WriteUInt16(SubObject) ||
            !WriteUInt32(Attacker) ||
            !WriteSingle(Damage))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Target) ||
            !ReadUInt16(ref SubObject) ||
            !ReadUInt32(ref Attacker) ||
            !ReadSingle(ref Damage))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
