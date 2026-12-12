namespace Liberty.Game.Network;

public class CommonGoTradelanePacket : Packet
{
    public uint Ship = 0;
    public uint FirstRing = 0;
    public uint SecondRing = 0;
    public bool Instant = false;

    public CommonGoTradelanePacket()
    {
        SetType(CommonPacketType.GoTradelane);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Ship) ||
            !WriteUInt32(FirstRing) ||
            !WriteUInt32(SecondRing) ||
            !WriteBool(Instant))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Ship) ||
            !ReadUInt32(ref FirstRing) ||
            !ReadUInt32(ref SecondRing) ||
            !ReadBool(ref Instant))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
