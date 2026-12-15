namespace Liberty.Game.Network;

public class ValuePairPacket : Packet
{
    public uint First = 0;
    public uint Second = 0;

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(First) ||
            !WriteUInt32(Second))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref First) ||
            !ReadUInt32(ref Second))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
