namespace Liberty.Game.Network;

public class ServerMarkObjectPacket : Packet
{
    public uint Object = 0;
    public byte Mark = 0;

    public ServerMarkObjectPacket()
    {
        SetType(ServerPacketType.MarkObject);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Object) ||
            !WriteByte(Mark))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Object) ||
            !ReadByte(ref Mark))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
