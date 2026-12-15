namespace Liberty.Game.Network;

public class FloatPacket : Packet
{
    public float Value = 0.0f;

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteSingle(Value))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadSingle(ref Value))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
