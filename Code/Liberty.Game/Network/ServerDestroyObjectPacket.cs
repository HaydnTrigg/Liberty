namespace Liberty.Game.Network;

public class ServerDestroyObjectPacket : Packet
{
    public uint Object = 0;
    public byte DestroyType = 0;

    public ServerDestroyObjectPacket()
    {
        SetType(ServerPacketType.DestroyObject);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Object) ||
            !WriteByte(DestroyType))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Object) ||
            !ReadByte(ref DestroyType))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
