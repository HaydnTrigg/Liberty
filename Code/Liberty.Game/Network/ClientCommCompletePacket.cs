using Liberty.Game.Server;

namespace Liberty.Game.Network;

public class ClientCommCompletePacket : Packet
{
    public ObjectId Sender = ObjectId.None;
    public ObjectId Receiver = ObjectId.None;
    public uint Line = 0;
    public CommResult Result = CommResult.Said;

    public ClientCommCompletePacket()
    {
        SetType(PacketType.CommComplete);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Sender) ||
            !WriteId(Receiver) ||
            !WriteUInt32(Line) ||
            !WriteUInt32((uint)Result))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint result = 0;
        if (!ReadId(ref Sender) ||
            !ReadId(ref Receiver) ||
            !ReadUInt32(ref Line) ||
            !ReadUInt32(ref result))
        {
            return Cursor.Error;
        }
        Result = (CommResult)result;
        return EndRead(ref read);
    }
}
