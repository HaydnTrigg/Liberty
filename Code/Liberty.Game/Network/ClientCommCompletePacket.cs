namespace Liberty.Game.Network;

public class ClientCommCompletePacket : Packet
{
    public uint Sender = 0;
    public uint Receiver = 0;
    public uint Line = 0;
    public uint Result = 0;

    public ClientCommCompletePacket()
    {
        SetType(ClientPacketType.CommComplete);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Sender) ||
            !WriteUInt32(Receiver) ||
            !WriteUInt32(Line) ||
            !WriteUInt32(Result))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Sender) ||
            !ReadUInt32(ref Receiver) ||
            !ReadUInt32(ref Line) ||
            !ReadUInt32(ref Result))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
